using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Categories an attribute path can hint at and a source entry can belong to. A path hint narrows non-random IDs and
/// keywords to one category, and selects one mapping section when a GUID appears in several.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Activation).
/// </summary>
[System.Flags]
internal enum IdentityCategory
{
    /// <summary>No category: matches no path hint.</summary>
    None = 0,

    /// <summary>Users (<c>includeUsers</c>, <c>excluded_users</c>, ...).</summary>
    Users = 1,

    /// <summary>Groups.</summary>
    Groups = 2,

    /// <summary>Microsoft Entra directory roles.</summary>
    DirectoryRoles = 4,

    /// <summary>Applications keyed by application (client) ID.</summary>
    Applications = 8,

    /// <summary>Conditional Access named locations.</summary>
    NamedLocations = 16,

    /// <summary>Tenants.</summary>
    Tenants = 32,

    /// <summary>Authentication strengths.</summary>
    AuthenticationStrengths = 64,
}

/// <summary>
/// The icons resolved identities show, by object kind.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Rendering).
/// </summary>
internal static class IdentityIcons
{
    /// <summary>User.</summary>
    internal const string User = "👤";

    /// <summary>Group.</summary>
    internal const string Group = "👥";

    /// <summary>Application or service principal.</summary>
    internal const string Application = "💻";

    /// <summary>Directory role, Azure RBAC role or Graph application permission.</summary>
    internal const string Role = "🛡️";

    /// <summary>Authentication strength.</summary>
    internal const string AuthenticationStrength = "🔑";

    /// <summary>Named location.</summary>
    internal const string NamedLocation = "📍";

    /// <summary>Tenant.</summary>
    internal const string Tenant = "🏢";

    /// <summary>Subscription.</summary>
    internal const string Subscription = "🔑";

    /// <summary>Management group.</summary>
    internal const string ManagementGroup = "🗂️";
}

/// <summary>
/// Source labels shown in the identifier legend.
/// </summary>
internal static class IdentitySourceLabels
{
    /// <summary>A built-in catalog entry with a randomly generated ID.</summary>
    internal const string BuiltIn = "built-in";

    /// <summary>A built-in catalog entry with a non-random ID, resolved through a path hint.</summary>
    internal const string BuiltInPathHint = "built-in (path hint)";

    /// <summary>A Conditional Access keyword.</summary>
    internal const string BuiltInKeyword = "built-in keyword";

    /// <summary>Suffix of an ambiguous candidate's source.</summary>
    internal const string AmbiguousSuffix = " (ambiguous)";

    /// <summary>
    /// Builds the source label of a mapping file section.
    /// </summary>
    /// <param name="section">The section name as written in the mapping file.</param>
    /// <returns>The label, for example <c>mapping: users</c>.</returns>
    internal static string Mapping(string section) => $"mapping: {section}";

    /// <summary>
    /// Builds the source label of a plan resource.
    /// </summary>
    /// <param name="address">The full resource address.</param>
    /// <returns>The label, for example <c>plan: azuread_group.admins</c>.</returns>
    internal static string Plan(string address) => $"plan: {address}";
}

/// <summary>
/// One row of an identifier legend.
/// </summary>
/// <param name="Name">The resolved name.</param>
/// <param name="Id">The identifier as written in the plan (GUID, keyword or descriptor).</param>
/// <param name="Source">Where the name came from.</param>
internal sealed record IdentityLegendRow(string Name, string Id, string Source);

/// <summary>
/// A name one source knows for an identifier.
/// </summary>
/// <param name="Name">The display name.</param>
/// <param name="Icon">The object kind icon, or <c>null</c> for keywords and kinds without an icon.</param>
/// <param name="Source">The legend source label.</param>
/// <param name="Category">The categories the entry belongs to, for path hints.</param>
internal sealed record IdentityCandidate(string Name, string? Icon, string Source, IdentityCategory Category);

/// <summary>
/// The outcome of resolving one value.
/// </summary>
internal enum IdentityResolutionStatus
{
    /// <summary>The value is not a standalone GUID or keyword this feature considers.</summary>
    NotEligible,

    /// <summary>The value was considered, but no source names it.</summary>
    Unresolved,

    /// <summary>The value resolved to one name.</summary>
    Resolved,

    /// <summary>Several sources or plan resources disagree; the value stays raw.</summary>
    Ambiguous,
}

/// <summary>
/// The result of resolving one value.
/// </summary>
/// <param name="Status">The outcome.</param>
/// <param name="Id">The value as written (trimmed).</param>
/// <param name="Identity">The resolved candidate when <see cref="Status"/> is <see cref="IdentityResolutionStatus.Resolved"/>.</param>
/// <param name="Candidates">The ambiguous candidates, with their <c>(ambiguous)</c> sources.</param>
internal sealed record IdentityResolution(
    IdentityResolutionStatus Status,
    string Id,
    IdentityCandidate? Identity,
    IReadOnlyList<IdentityCandidate> Candidates)
{
    /// <summary>Gets a result for values that are not considered.</summary>
    internal static IdentityResolution NotEligible { get; } = new(IdentityResolutionStatus.NotEligible, string.Empty, null, []);
}

/// <summary>
/// A value to resolve, with the context its path hint and self-exclusion need.
/// </summary>
/// <param name="Value">The raw value.</param>
/// <param name="AttributePath">The attribute path the value appears under, or <c>null</c>.</param>
/// <param name="ResourceType">The type of the resource that shows the value, or <c>null</c>.</param>
internal sealed record IdentityQuery(string? Value, string? AttributePath, string? ResourceType);

/// <summary>
/// A source of names for identifiers: the user's mapping file or a built-in catalog.
/// </summary>
internal interface IIdentitySource
{
    /// <summary>
    /// Finds every entry for <paramref name="value"/> (case-insensitive).
    /// </summary>
    /// <param name="value">A GUID or keyword.</param>
    /// <returns>The entries; empty when none matches.</returns>
    IReadOnlyList<IdentityCandidate> Find(string value);
}

/// <summary>
/// Maps attribute paths to the category they hint at.
/// </summary>
internal interface IIdentityPathHintProvider
{
    /// <summary>
    /// Returns the category the path hints at.
    /// </summary>
    /// <param name="attributePath">The attribute path, or <c>null</c>.</param>
    /// <returns>The hinted category, or <see cref="IdentityCategory.None"/>.</returns>
    IdentityCategory GetCategory(string? attributePath);
}
