using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps;

/// <summary>
/// Shared static helper for Azure DevOps entity ID formatters.
/// </summary>
/// <remarks>
/// Encapsulates the common body shared by all four AzDO formatter classes:
/// guard empty value, call the <c>getName</c> delegate, guard raw == display, and format
/// with an icon plus <see cref="MarkdownHelpers.FormatCodeTable"/>.
/// Each formatter delegates here, passing only its mapper and icon.
/// Related feature: docs/features/111-code-simplification/specification.md (Finding 1.3).
/// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
/// </remarks>
internal static class AzdoFormatterHelper
{
    /// <summary>
    /// Attempts to format an Azure DevOps entity identifier into a mapped display name.
    /// </summary>
    /// <param name="rawValue">The raw identifier value from the Terraform attribute.</param>
    /// <param name="getName">A delegate that resolves the identifier to a display name.</param>
    /// <param name="icon">The emoji icon to prepend to the formatted value.</param>
    /// <param name="identity">The run's identity services; when active, the cell shows the name only (feature 147).</param>
    /// <param name="section">The mapping file section, for the legend source.</param>
    /// <returns>
    /// A markdown-safe code-table formatted string combining the icon, display name, and raw
    /// identifier when a mapping is found; otherwise <c>null</c>.
    /// </returns>
    internal static DisplayValue? TryFormat(string? rawValue, Func<string, string?> getName, string icon, MarkdownGeneration.Identity.IdentityServices? identity = null, string? section = null)
    {
        ArgumentNullException.ThrowIfNull(getName);

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var displayName = getName(rawValue);
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Equals(rawValue, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Name only with a legend row when identity resolution is on (feature 147, decision R3).
        if (section is not null
            && identity?.NameDisplay(icon, displayName, rawValue.Trim(), MarkdownGeneration.Identity.IdentitySourceLabels.Mapping(section)) is { } resolved)
        {
            return resolved;
        }

        var enriched = $"{icon}\u00A0{displayName} ({rawValue})";
        return DisplayValue.Code(enriched);
    }

    /// <summary>
    /// Attempts to resolve an Azure DevOps entity identifier into its plain-text display value (icon and display name,
    /// without the identifier).
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    /// <param name="rawValue">The raw identifier value from the Terraform attribute.</param>
    /// <param name="getName">A delegate that resolves the identifier to a display name.</param>
    /// <param name="icon">The emoji icon to prepend to the display name.</param>
    /// <param name="identity">The run's identity services; when active, a legend marker follows the name (feature 147).</param>
    /// <param name="section">The mapping file section, for the legend source.</param>
    /// <returns>The display value when a mapping is found; otherwise <c>null</c>.</returns>
    internal static string? TryFormatDisplayValue(string? rawValue, Func<string, string?> getName, string icon, MarkdownGeneration.Identity.IdentityServices? identity = null, string? section = null)
    {
        ArgumentNullException.ThrowIfNull(getName);

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var displayName = getName(rawValue);
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Equals(rawValue, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var marker = section is null ? null : identity?.NameMarker(rawValue.Trim(), displayName, MarkdownGeneration.Identity.IdentitySourceLabels.Mapping(section));
        return $"{icon}\u00A0{displayName}{marker}";
    }
}
