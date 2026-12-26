using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Providers.MsGraph;

/// <summary>
/// One msgraph object kind: icon, label for summary lines and identity category for the plan index.
/// </summary>
/// <param name="Icon">The icon.</param>
/// <param name="Label">The summary label, for example <c>CA policy</c>.</param>
/// <param name="Category">The identity category of the object's ID.</param>
internal sealed record MsGraphObjectKind(string Icon, string Label, IdentityCategory Category)
{
    /// <summary>Gets the summary text, icon and label separated by a non-breaking space.</summary>
    internal string Text => $"{Icon} {Label}";
}

/// <summary>
/// Maps an msgraph <c>url</c> to one of seven object kinds.
/// </summary>
/// <remarks>
/// Case-insensitive; a leading <c>/</c> and an API version prefix (<c>v1.0</c>, <c>beta</c>) are ignored, and one
/// trailing segment is dropped when the remaining prefix matches. Other URLs give no kind.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision S3).
/// </remarks>
internal static class MsGraphObjectKinds
{
    /// <summary>Gets the kind of a Conditional Access policy.</summary>
    internal static MsGraphObjectKind ConditionalAccessPolicy { get; } = new("🔐", "CA policy", IdentityCategory.None);

    /// <summary>API version prefixes ignored in URLs.</summary>
    private static readonly string[] ApiVersions = ["v1.0/", "beta/"];

    /// <summary>The kinds by normalized URL.</summary>
    private static readonly Dictionary<string, MsGraphObjectKind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["identity/conditionalAccess/policies"] = ConditionalAccessPolicy,
        ["identity/conditionalAccess/namedLocations"] = new("📍", "Named location", IdentityCategory.NamedLocations),
        ["policies/crossTenantAccessPolicy/partners"] = new("🤝", "Cross-tenant partner", IdentityCategory.None),
        ["groups"] = new("👥", "Group", IdentityCategory.Groups),
        ["applications"] = new("💻", "Application", IdentityCategory.Applications),
        ["servicePrincipals"] = new("💻", "Service principal", IdentityCategory.None),
        ["roleManagement/directory/roleAssignments"] = new("🛡️", "Directory role assignment", IdentityCategory.None),
    };

    /// <summary>
    /// Resolves the kind of a URL.
    /// </summary>
    /// <param name="url">The msgraph <c>url</c>.</param>
    /// <returns>The kind, or <c>null</c>.</returns>
    internal static MsGraphObjectKind? Resolve(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var path = url.Trim().Trim('/');
        var version = Array.Find(ApiVersions, prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (version is not null)
        {
            path = path[version.Length..];
        }

        if (Kinds.TryGetValue(path, out var kind))
        {
            return kind;
        }

        var lastSlash = path.AsSpan().LastIndexOf('/');
        return lastSlash > 0 && Kinds.TryGetValue(path[..lastSlash], out kind) ? kind : null;
    }

    /// <summary>
    /// Resolves the kind of a resource state's <c>url</c> attribute.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The kind, or <c>null</c>.</returns>
    internal static MsGraphObjectKind? Resolve(JsonElement? state)
        => state is { ValueKind: JsonValueKind.Object } element
            && element.TryGetProperty("url", out var url)
            && url.ValueKind == JsonValueKind.String
            ? Resolve(url.GetString())
            : null;
}

/// <summary>
/// Identity kinds of msgraph resources for the plan index, from their <c>url</c>.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md.
/// </summary>
internal sealed class MsGraphIdentityKindProvider : IIdentityKindProvider
{
    /// <inheritdoc/>
    public IdentityKind? GetKind(string resourceType, JsonElement? state)
        => resourceType is "msgraph_resource" or "msgraph_update_resource" && MsGraphObjectKinds.Resolve(state) is { } kind
            ? new IdentityKind(kind.Icon, kind.Category)
            : null;
}
