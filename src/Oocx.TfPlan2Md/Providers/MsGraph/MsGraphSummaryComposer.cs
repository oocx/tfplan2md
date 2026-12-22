using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.MsGraph;

/// <summary>
/// The summary line additions of an msgraph resource: details placed before and after the display name.
/// </summary>
/// <param name="Lead">The object kind (and, for a cross-tenant partner, its tenant), or <c>null</c>.</param>
/// <param name="Trail">The Conditional Access state, or <c>null</c>.</param>
/// <param name="TenantId">The partner tenant ID that <paramref name="Lead"/> shows, or <c>null</c>.</param>
internal sealed record MsGraphSummaryParts(DisplayValue? Lead, DisplayValue? Trail, string? TenantId = null);

/// <summary>
/// Composes what an msgraph summary line says about the object: its kind from the <c>url</c>, a Conditional Access
/// policy's state (with a transition on an update), and a cross-tenant partner's tenant.
/// </summary>
/// <remarks>
/// Kind and state ignore <c>--no-resolve-guids</c>; the tenant shows its resolved name only while identity resolution
/// is active, and its full ID otherwise. Masked or unknown values are omitted.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision S3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Builds the line additions from the object kind, state and tenant as display parts (docs/features/171-html-output/).")]
internal static class MsGraphSummaryComposer
{
    private const string StatePath = "body.state";

    /// <summary>The attribute path of a cross-tenant partner's tenant.</summary>
    internal const string TenantPath = "body.tenantId";

    /// <summary>The state labels by Graph value.</summary>
    private static readonly Dictionary<string, string> StateLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enabled"] = $"🟢{MarkdownHelpers.NonBreakingSpace}On",
        ["enabledForReportingButNotEnforced"] = $"🧪{MarkdownHelpers.NonBreakingSpace}Report-only",
        ["disabled"] = $"⚪{MarkdownHelpers.NonBreakingSpace}Off",
    };

    /// <summary>
    /// Composes the summary additions.
    /// </summary>
    /// <param name="resourceType">The resource type.</param>
    /// <param name="action">The change action.</param>
    /// <param name="before">The flattened masked before state.</param>
    /// <param name="after">The flattened masked after state.</param>
    /// <param name="identity">The identity services, or <c>null</c>.</param>
    /// <returns>The additions.</returns>
    internal static MsGraphSummaryParts Compose(
        string resourceType,
        string action,
        IReadOnlyDictionary<string, string?> before,
        IReadOnlyDictionary<string, string?> after,
        IdentityServices? identity)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        // A delete and a forget (removed block with destroy = false) have no after state.
        var usesPriorState = string.Equals(action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);
        var current = usesPriorState ? before : after;
        var kind = MsGraphObjectKinds.Resolve(Known(current, "url") ?? Known(before, "url"));
        if (kind is null)
        {
            return new MsGraphSummaryParts(null, null);
        }

        var lead = DisplayValue.Code(kind.Text);
        DisplayValue? trail = null;
        string? shownTenantId = null;
        if (string.Equals(kind.Label, "CA policy", StringComparison.Ordinal))
        {
            trail = FormatState(usesPriorState, before, current);
        }
        else if (string.Equals(kind.Label, "Cross-tenant partner", StringComparison.Ordinal)
            && Known(current, TenantPath) is { } tenantId)
        {
            lead = DisplayValue.Join(" ", lead, FormatTenant(resourceType, tenantId, identity));
            shownTenantId = tenantId;
        }

        return new MsGraphSummaryParts(lead, trail, shownTenantId);
    }

    /// <summary>
    /// Formats the Conditional Access state, with a transition when an update changes it.
    /// </summary>
    private static DisplayValue? FormatState(bool usesPriorState, IReadOnlyDictionary<string, string?> before, IReadOnlyDictionary<string, string?> current)
    {
        var state = Known(current, StatePath);
        if (state is null)
        {
            return null;
        }

        var previous = usesPriorState ? null : Known(before, StatePath);
        var text = previous is not null && !string.Equals(previous, state, StringComparison.Ordinal)
            ? $"{Label(previous)} → {Label(state)}"
            : Label(state);
        return DisplayValue.Code(text);
    }

    /// <summary>
    /// Formats the partner tenant: its resolved name with its identity, or the full ID.
    /// </summary>
    private static DisplayValue FormatTenant(string resourceType, string tenantId, IdentityServices? identity)
    {
        if (identity is { IsActive: true }
            && identity.Resolver.Resolve(new IdentityQuery(tenantId, TenantPath, resourceType)) is
            {
                Status: IdentityResolutionStatus.Resolved,
                Identity: { } resolved,
            } resolution)
        {
            return identity.NameDisplay(IdentityIcons.Tenant, resolved.Name, resolution.Id, resolved.Source)!;
        }

        return DisplayValue.Code(IdentityServices.Label(IdentityIcons.Tenant, tenantId));
    }

    /// <summary>Returns the label of a state value; other values as written.</summary>
    private static string Label(string state) => StateLabels.TryGetValue(state, out var label) ? label : state;

    /// <summary>Returns a value that is present, not empty and not masked.</summary>
    private static string? Known(IReadOnlyDictionary<string, string?> state, string key)
        => state.TryGetValue(key, out var value)
            && !string.IsNullOrWhiteSpace(value)
            && !SensitiveValueTokens.IsToken(value)
            && !string.Equals(value, SensitiveValueTokens.Placeholder, StringComparison.Ordinal)
                ? value
                : null;
}
