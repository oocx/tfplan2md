using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Formats drift values and resource identities with identity resolution: a resolved value renders as
/// <c>&lt;code&gt;👤 Sam Patel&lt;/code&gt;</c> plus a legend marker; everything else renders as before.
/// </summary>
/// <remarks>
/// Without identity services, or with <c>--no-resolve-guids</c>, every method returns the legacy drift text.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Drift).
/// </remarks>
/// <param name="identity">The identity services, or <c>null</c>.</param>
internal sealed class DriftIdentityFormatter(IdentityServices? identity)
{
    /// <summary>Gets a formatter that never resolves.</summary>
    internal static DriftIdentityFormatter None { get; } = new(null);

    /// <summary>
    /// Formats one drift value as HTML code.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="path">The attribute path the value appears under, or <c>null</c>.</param>
    /// <param name="resourceType">The type of the drifted resource.</param>
    /// <returns>The HTML.</returns>
    internal string Value(string? value, string? path, string? resourceType)
        => Resolve(value, path, resourceType) is { } display ? Write(display) : DriftSectionRenderer.FormatDriftCode(value);

    /// <summary>
    /// Returns <c> — &lt;code&gt;icon name&lt;/code&gt;</c> for a drifted resource with a display identity, or an
    /// empty string.
    /// </summary>
    /// <param name="address">The resource address.</param>
    /// <returns>The suffix for the entry's summary line.</returns>
    internal string DisplayIdentity(string address)
        => ResourceName(address) is { } name ? " — " + Write(name) : string.Empty;

    /// <summary>
    /// Resolves one drift value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="path">The attribute path the value appears under, or <c>null</c>.</param>
    /// <param name="resourceType">The type of the drifted resource.</param>
    /// <returns>The name, or the value with its candidates when it is ambiguous; <c>null</c> when nothing resolves it or
    /// it is masked.</returns>
    internal DisplayValue? Resolve(string? value, string? path, string? resourceType)
    {
        if (identity is not { IsActive: true } active
            || string.IsNullOrWhiteSpace(value)
            || SensitiveValueTokens.IsToken(value))
        {
            return null;
        }

        var resolution = active.Resolver.Resolve(new IdentityQuery(value, path, resourceType));
        return active.NameDisplay(resolution) ?? (active.AmbiguityReference(resolution) is { } candidates ? DisplayValue.Code(value).WithIdentity(candidates) : null);
    }

    /// <summary>
    /// Returns the display identity of a drifted resource.
    /// </summary>
    /// <param name="address">The resource address.</param>
    /// <returns>The icon and name, or <c>null</c>.</returns>
    internal DisplayValue? ResourceName(string address)
        => identity is { IsActive: true } active && active.Resolver.PlanIndex.TryGetDisplayIdentity(address, out var display)
            ? DisplayValue.Code(IdentityServices.Label(display.Icon, display.Name))
            : null;

    /// <summary>
    /// Writes a resolved value on one line of the entry.
    /// </summary>
    /// <param name="display">The value.</param>
    /// <returns>The HTML.</returns>
    private string Write(DisplayValue display) => DriftSectionRenderer.KeepOnOneLine(DisplayValueMarkdown.Summary(display, identity?.Markers));
}
