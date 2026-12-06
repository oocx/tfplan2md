using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// One user-defined drift ignore rule of the form <c>&lt;resource type&gt;.&lt;attribute path&gt;</c>. A rule selects by
/// resource type (never by address), matches its path and everything below it, and is case-sensitive.
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
/// </summary>
internal sealed class DriftIgnoreRule
{
    /// <summary>
    /// The expected rule form, shared by every error message that rejects a rule.
    /// </summary>
    internal const string ExpectedForm = "expected <resource type>.<attribute path>, for example azuredevops_git_repository.size";

    /// <summary>
    /// The resource type that matches every type.
    /// </summary>
    private const string AnyType = "*";

    /// <summary>
    /// The parsed attribute path segments of the rule.
    /// </summary>
    private readonly IReadOnlyList<DriftPathSegment> _segments;

    /// <summary>
    /// Initializes a new instance of the <see cref="DriftIgnoreRule"/> class.
    /// </summary>
    private DriftIgnoreRule(string text, string resourceType, IReadOnlyList<DriftPathSegment> segments)
    {
        Text = text;
        ResourceType = resourceType;
        _segments = segments;
    }

    /// <summary>
    /// Gets the rule as written; it is the dedupe key and the label in the ignored-drift note.
    /// </summary>
    internal string Text { get; }

    /// <summary>
    /// Gets the resource type of the rule, or <c>*</c> for every type.
    /// </summary>
    internal string ResourceType { get; }

    /// <summary>
    /// Parses a rule. Terraform resource types contain no '.', so the type is the text before the first '.'.
    /// </summary>
    /// <param name="text">The rule text.</param>
    /// <param name="rule">The parsed rule, or <c>null</c> when the text is invalid.</param>
    /// <returns><c>true</c> when the rule is valid.</returns>
    internal static bool TryParse(string text, [NotNullWhen(true)] out DriftIgnoreRule? rule)
    {
        rule = null;
        var separator = text.IndexOf('.', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return false;
        }

        var resourceType = text[..separator];
        if (!IsValidResourceType(resourceType) || !DriftPathTokenizer.TryTokenize(text[(separator + 1)..], allowWildcard: true, out var segments))
        {
            return false;
        }

        rule = new DriftIgnoreRule(text, resourceType, segments);
        return true;
    }

    /// <summary>
    /// Determines whether a rule's resource type is <c>*</c> or a Terraform type name (letters, digits, '_' and '-'),
    /// so blank types and stray brackets or quotes are rejected.
    /// </summary>
    private static bool IsValidResourceType(string resourceType)
        => resourceType == AnyType || resourceType.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');

    /// <summary>
    /// Determines whether the rule matches one drift row.
    /// </summary>
    /// <param name="resourceType">The drifted resource type.</param>
    /// <param name="attributePath">The row path as drift entries display it.</param>
    /// <returns><c>true</c> when the type matches and the rule path is a prefix of the row path.</returns>
    internal bool Matches(string resourceType, string attributePath)
    {
        if (ResourceType != AnyType && !string.Equals(ResourceType, resourceType, StringComparison.Ordinal))
        {
            return false;
        }

        if (!DriftPathTokenizer.TryTokenize(attributePath, allowWildcard: false, out var rowSegments) || rowSegments.Count < _segments.Count)
        {
            return false;
        }

        for (var index = 0; index < _segments.Count; index++)
        {
            if (!SegmentMatches(_segments[index], rowSegments[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Compares one rule segment with one row segment; <c>[*]</c> stands for any index or key, never a bare name.
    /// </summary>
    private static bool SegmentMatches(DriftPathSegment ruleSegment, DriftPathSegment rowSegment)
        => ruleSegment.Kind == DriftPathSegmentKind.Wildcard
            ? rowSegment.Kind is DriftPathSegmentKind.Index or DriftPathSegmentKind.Key
            : ruleSegment == rowSegment;
}
