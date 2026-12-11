using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// The one identity resolver every displayed value passes through: decides eligibility, randomness, path hints,
/// source precedence (mapping file, plan resources, built-in catalogs), ambiguity and self-exclusion.
/// </summary>
/// <remarks>
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Resolution rules), ADR-014.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "The resolver applies all resolution rules in one place by design (ADR-014).")]
internal sealed partial class GenericIdentityResolver
{
    /// <summary>The attributes under which plan resources are indexed; never resolved against the resource itself.</summary>
    private static readonly string[] IndexedAttributes = ["id", "object_id", "client_id"];

    /// <summary>Mapping file sources, asked first.</summary>
    private readonly IReadOnlyList<IIdentitySource> _mappingSources;

    /// <summary>Built-in catalogs, asked last.</summary>
    private readonly IReadOnlyList<IIdentitySource> _builtInSources;

    /// <summary>Path hint table.</summary>
    private readonly IIdentityPathHintProvider _pathHints;

    /// <summary>Results per (value, hint, resource type, top-level attribute); cleared when a plan is loaded.</summary>
    private readonly Dictionary<(string Value, IdentityCategory Hint, string? ResourceType, string? TopAttribute), IdentityResolution> _cache = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="GenericIdentityResolver"/> class.
    /// </summary>
    /// <param name="mappingSources">The user's mapping file sections.</param>
    /// <param name="builtInSources">The built-in catalogs.</param>
    /// <param name="pathHints">The path hint table.</param>
    internal GenericIdentityResolver(
        IReadOnlyList<IIdentitySource> mappingSources,
        IReadOnlyList<IIdentitySource> builtInSources,
        IIdentityPathHintProvider pathHints)
    {
        _mappingSources = mappingSources;
        _builtInSources = builtInSources;
        _pathHints = pathHints;
    }

    /// <summary>
    /// Gets the plan resources indexed by their <c>id</c>, <c>object_id</c> and <c>client_id</c>.
    /// </summary>
    internal PlanIdentityIndex PlanIndex { get; private set; } = PlanIdentityIndex.Empty;

    /// <summary>
    /// Replaces the plan index and forgets cached results, so a second plan never sees the first one's resources.
    /// </summary>
    /// <param name="index">The new index.</param>
    internal void UsePlanIndex(PlanIdentityIndex index)
    {
        PlanIndex = index;
        _cache.Clear();
    }

    /// <summary>
    /// Checks whether a value is a hyphenated 8-4-4-4-12 GUID (case-insensitive).
    /// </summary>
    /// <param name="value">The trimmed value.</param>
    /// <returns><c>true</c> for a standalone GUID.</returns>
    internal static bool IsGuid(string? value) => value is { Length: 36 } && GuidRegex().IsMatch(value);

    /// <summary>
    /// Checks whether a GUID is randomly generated: RFC 4122 version 4 (version digit 4, variant digit 8, 9, a or b).
    /// Such GUIDs resolve anywhere; every other GUID is a well-known ID that needs a path hint (open question 9).
    /// </summary>
    /// <param name="guid">A GUID.</param>
    /// <returns><c>true</c> for a version 4 GUID.</returns>
    internal static bool IsRandomGuid(string guid)
        => IsGuid(guid) && guid[14] == '4' && "89abAB".Contains(guid[19], System.StringComparison.Ordinal);

    /// <summary>
    /// Resolves one value.
    /// </summary>
    /// <param name="query">The value with its path and resource type.</param>
    /// <returns>The resolution; <see cref="IdentityResolution.NotEligible"/> for values this feature ignores.</returns>
    internal IdentityResolution Resolve(IdentityQuery query)
    {
        var value = query.Value?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return IdentityResolution.NotEligible;
        }

        var hint = _pathHints.GetCategory(query.AttributePath);
        var topAttribute = GetTopAttribute(query.AttributePath);
        var key = (value.ToLowerInvariant(), hint, query.ResourceType, topAttribute);
        if (!_cache.TryGetValue(key, out var cached))
        {
            cached = ResolveUncached(value, hint, query.ResourceType, topAttribute);
            _cache[key] = cached;
        }

        return cached.Status == IdentityResolutionStatus.NotEligible ? cached : cached with { Id = value };
    }

    /// <summary>
    /// Applies the resolution rules to one trimmed value.
    /// </summary>
    private IdentityResolution ResolveUncached(string value, IdentityCategory hint, string? resourceType, string? topAttribute)
    {
        if (!IsGuid(value))
        {
            return ResolveKeyword(value, hint);
        }

        var random = IsRandomGuid(value);
        if (!random && hint == IdentityCategory.None)
        {
            return IdentityResolution.NotEligible;
        }

        bool Accept(IdentityCandidate candidate) => random || Matches(candidate.Category, hint);

        var mapping = _mappingSources.SelectMany(source => source.Find(value)).Where(Accept).ToList();
        if (mapping.Count == 1)
        {
            return Resolved(value, mapping[0]);
        }

        if (mapping.Count > 1)
        {
            var hinted = mapping.Where(candidate => Matches(candidate.Category, hint)).ToList();
            return hinted.Count == 1 ? Resolved(value, hinted[0]) : Ambiguous(value, mapping);
        }

        var planEntries = PlanIndex.Find(value);
        var self = planEntries
            .Where(entry => IsSelf(entry, resourceType, topAttribute))
            .Select(entry => entry.Address)
            .ToHashSet(System.StringComparer.Ordinal);
        var plan = planEntries
            .Where(entry => !self.Contains(entry.Address))
            .DistinctBy(entry => entry.Address, System.StringComparer.Ordinal)
            .Select(entry => entry.ToCandidate())
            .Where(Accept)
            .ToList();
        if (plan.Count > 0)
        {
            var names = plan.Select(candidate => candidate.Name).Distinct(System.StringComparer.Ordinal).Count();
            return names == 1 ? Resolved(value, plan[0]) : Ambiguous(value, plan);
        }

        var builtIn = _builtInSources.SelectMany(source => source.Find(value)).Where(Accept).ToList();
        var hintedBuiltIn = builtIn.Find(candidate => Matches(candidate.Category, hint));
        var chosen = hintedBuiltIn ?? builtIn.FirstOrDefault();
        return chosen is null
            ? new IdentityResolution(IdentityResolutionStatus.Unresolved, value, null, [])
            : Resolved(value, chosen);
    }

    /// <summary>
    /// Resolves a non-GUID value: only a Conditional Access keyword of the hinted category is eligible.
    /// </summary>
    private IdentityResolution ResolveKeyword(string value, IdentityCategory hint)
    {
        if (hint == IdentityCategory.None)
        {
            return IdentityResolution.NotEligible;
        }

        var keyword = _builtInSources
            .SelectMany(source => source.Find(value))
            .FirstOrDefault(candidate => candidate.Source == IdentitySourceLabels.BuiltInKeyword && Matches(candidate.Category, hint));
        return keyword is null ? IdentityResolution.NotEligible : Resolved(value, keyword);
    }

    /// <summary>
    /// Checks whether a plan entry is the resource whose own <c>id</c>, <c>object_id</c> or <c>client_id</c> is shown.
    /// </summary>
    private static bool IsSelf(PlanIdentityEntry entry, string? resourceType, string? topAttribute)
        => resourceType is not null
            && topAttribute is not null
            && string.Equals(entry.ResourceType, resourceType, System.StringComparison.Ordinal)
            && string.Equals(entry.Attribute, topAttribute, System.StringComparison.Ordinal);

    /// <summary>
    /// Returns the top-level attribute of a path when it is one of the indexed attributes.
    /// </summary>
    private static string? GetTopAttribute(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var end = path.IndexOfAny(['.', '[']);
        var top = end < 0 ? path : path[..end];
        return IndexedAttributes.Contains(top, System.StringComparer.Ordinal) ? top : null;
    }

    /// <summary>
    /// Checks whether a candidate belongs to the hinted category.
    /// </summary>
    /// <param name="category">The candidate's categories.</param>
    /// <param name="hint">The hinted category.</param>
    /// <returns><c>true</c> when they overlap.</returns>
    internal static bool Matches(IdentityCategory category, IdentityCategory hint) => (category & hint) != IdentityCategory.None;

    /// <summary>Creates a resolved result.</summary>
    private static IdentityResolution Resolved(string value, IdentityCandidate candidate)
        => new(IdentityResolutionStatus.Resolved, value, candidate, []);

    /// <summary>Creates an ambiguous result whose candidates carry the <c>(ambiguous)</c> source suffix.</summary>
    private static IdentityResolution Ambiguous(string value, IReadOnlyList<IdentityCandidate> candidates)
        => new(
            IdentityResolutionStatus.Ambiguous,
            value,
            null,
            candidates.Select(candidate => candidate with { Source = candidate.Source + IdentitySourceLabels.AmbiguousSuffix }).ToList());

    /// <summary>Matches a hyphenated GUID.</summary>
    [GeneratedRegex("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex GuidRegex();
}
