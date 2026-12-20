using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// The icon, name and legend marker that a table cell shows for a resolved ID.
/// </summary>
/// <param name="Icon">The icon, or <c>null</c>.</param>
/// <param name="Name">The resolved name.</param>
/// <param name="Marker">The legend marker.</param>
internal sealed record IdentityName(string? Icon, string Name, string Marker)
{
    /// <summary>
    /// Formats the name for a summary line, which is HTML.
    /// </summary>
    /// <returns>The HTML code element.</returns>
    internal string ToSummaryHtml() => MarkdownHelpers.FormatCodeSummary(Text);

    /// <summary>
    /// Formats the name for a table cell.
    /// </summary>
    /// <returns>The code-formatted cell text.</returns>
    internal string ToTableCell() => MarkdownHelpers.FormatNameCodeTable(Text);

    /// <summary>Gets the icon, name and marker without code formatting.</summary>
    private string Text => IdentityServices.Label(Icon, Name) + Marker;
}

/// <summary>
/// Names the IDs on resource summary lines. It asks the formatter that writes the attribute's table cell, so a line and
/// its cell always agree.
/// </summary>
/// <remarks>
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Summary lines of existing resource types).
/// </remarks>
internal static class SummaryLineIdentity
{
    /// <summary>
    /// Returns the name that the table cell of an attribute shows in place of its ID.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="attributePath">The attribute path of the cell.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The name, or <c>null</c> when the cell does not show a resolved name or resolution is off.</returns>
    internal static IdentityName? Resolve(ResourceChangeModel model, string attributePath, string? value)
        => ResourceValueFormatters.Get(model)?.TryResolveName(CreateContext(model, attributePath, value));

    /// <summary>
    /// Formats an ID as the name its table cell shows.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="attributePath">The attribute path of the cell.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The HTML code element, or <c>null</c> when the cell does not show a resolved name or resolution is off.</returns>
    internal static string? TryFormat(ResourceChangeModel model, string attributePath, string? value)
        => Resolve(model, attributePath, value)?.ToSummaryHtml();

    /// <summary>
    /// Returns the marker that lists the candidates of an ambiguous ID in the legend. The caller keeps the raw ID on the
    /// line and puts the marker after it, like the table cell.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="attributePath">The attribute path of the cell.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The marker, or <c>null</c> when the ID is not ambiguous or resolution is off.</returns>
    internal static string? AmbiguityMarker(ResourceChangeModel model, string attributePath, string? value)
        => ResourceValueFormatters.Get(model)?.TryGetIdentityMarker(CreateContext(model, attributePath, value));

    /// <summary>
    /// Creates the resolution context of the attribute's table cell.
    /// </summary>
    private static ServiceResolutionContext CreateContext(ResourceChangeModel model, string attributePath, string? value)
        => new(model.ProviderName, null, attributePath, value) { OwnerResourceType = model.Type };
}
