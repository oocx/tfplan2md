using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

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
    /// <returns>The name with its identity, or <c>null</c> when the cell does not show a resolved name or resolution is off.</returns>
    internal static DisplayPart? Resolve(ResourceChangeModel model, string attributePath, string? value)
        => ResourceValueFormatters.Get(model)?.TryResolveName(CreateContext(model, attributePath, value));

    /// <summary>
    /// Returns the name that the table cell of an attribute shows as the value for a summary line.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="attributePath">The attribute path of the cell.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The value, or <c>null</c> when the cell does not show a resolved name or resolution is off.</returns>
    internal static DisplayValue? TryFormat(ResourceChangeModel model, string attributePath, string? value)
        => Resolve(model, attributePath, value) is { } name ? new DisplayValue([name]) : null;

    /// <summary>
    /// Returns the candidates of an ambiguous ID for the legend. The caller keeps the raw ID on the line and adds the
    /// reference to it, like the table cell.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="attributePath">The attribute path of the cell.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The reference, or <c>null</c> when the ID is not ambiguous or resolution is off.</returns>
    internal static DisplayIdentityReference? Ambiguity(ResourceChangeModel model, string attributePath, string? value)
        => ResourceValueFormatters.Get(model)?.AmbiguousIdentity(CreateContext(model, attributePath, value));

    /// <summary>
    /// Creates the resolution context of the attribute's table cell.
    /// </summary>
    private static ServiceResolutionContext CreateContext(ResourceChangeModel model, string attributePath, string? value)
        => new(model.ProviderName, null, attributePath, value) { OwnerResourceType = model.Type };
}
