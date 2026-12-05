namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// A value formatter that can also return a short display value (icon and resolved name, without the raw identifier).
/// </summary>
/// <remarks>
/// When an attribute is large only because of a long identifier, the attribute table shows this display value and the
/// <c>Large values</c> section shows the full formatted value (display value and identifier).
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
/// </remarks>
internal interface IDisplayValueFormatter : IValueFormatter
{
    /// <summary>
    /// Attempts to return the plain-text display value (no markdown) for the given resolution context.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>The display value when the value resolves; otherwise <c>null</c>.</returns>
    string? TryFormatDisplayValue(ServiceResolutionContext context);
}
