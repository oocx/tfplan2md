using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Formats values for the HTML report with the formatters of the markdown report: semantic icons, readable Azure
/// resource IDs and resolved names, with the same rules and the same identifier legend.
/// </summary>
/// <remarks>
/// A bridge while the formatters return markdown: it runs a formatter and reads its output back into parts. Each
/// formatter can later return parts itself (171 architecture §3.4, "migrated formatter by formatter").
/// Related feature: docs/features/171-html-output/specification.md (§2.4).
/// </remarks>
/// <param name="values">The value formatters of the run.</param>
/// <param name="icons">The icon providers of the run.</param>
/// <param name="renderers">The resource renderers, for summary lines that a renderer builds while it renders.</param>
internal sealed class MarkdownValueDisplayFormatter(
    ValueFormatterRegistry values,
    IconProviderRegistry? icons,
    ResourceRendererRegistry? renderers = null) : IValueDisplayFormatter
{
    /// <summary>The innermost resource being formatted; each one knows the resource around it.</summary>
    private ResourceDisplayScope? _resource;

    /// <summary>Gets the identity markers, or <c>null</c> when names are not resolved.</summary>
    private IdentityMarkerTable? Markers => values.Identity is { Enabled: true } identity ? identity.Markers : null;

    /// <inheritdoc/>
    public IDisposable BeginResource(ResourceChangeModel change, IReadOnlyList<KeyValuePair<string, string>> shownValues)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(shownValues);
        var resource = new ResourceDisplayScope(this, change, Markers, values.Identity?.BeginResource(change.Type, change.Address), _resource);
        _resource = resource;
        resource.DecideCollisions(shownValues);
        return resource;
    }

    /// <inheritdoc/>
    public DisplayValue? Format(ResourceChangeModel change, string attributePath, string value)
    {
        ArgumentNullException.ThrowIfNull(change);
        var resource = _resource;
        var markup = resource is null ? FormatMarkup(change, attributePath, value) : resource.Markup(attributePath, value);
        if (markup is null)
        {
            return null;
        }

        var display = resource is null ? ResourceDisplayScope.ReadOutside(markup, Markers) : resource.Read(markup);

        // A value that only gained a code span is shown as it is.
        return display is { Parts: [{ Kind: DisplayPartKind.Code } only], Identities.Count: 0 } && string.Equals(only.Text, value, StringComparison.Ordinal)
            ? null
            : display;
    }

    /// <inheritdoc/>
    public DisplayValue? SummaryDetails(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (SummaryDetailsBuilder.Build(renderers, change, values, icons) is not { } details)
        {
            return null;
        }

        return _resource is { } resource ? resource.Read(details) : ResourceDisplayScope.ReadOutside(details, Markers);
    }

    /// <summary>
    /// Formats a value with the markdown formatters.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="attributePath">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <returns>The markup with identity markers, or <c>null</c> when the value is shown as it is.</returns>
    internal string? FormatMarkup(ResourceChangeModel change, string attributePath, string value)
    {
        // A value with markup characters is shown as it is: its formatted text could not be read back exactly.
        return string.IsNullOrWhiteSpace(value) || !MarkupDisplayParser.CanReadBack(value)
            ? null
            : MarkdownHelpers.FormatAttributeValueTableWithRegistryResource(attributePath, value, change.ProviderName, null, values, icons);
    }

    /// <summary>
    /// Ends a resource.
    /// </summary>
    /// <param name="resource">The resource, the innermost one.</param>
    internal void End(ResourceDisplayScope resource)
    {
        if (ReferenceEquals(_resource, resource))
        {
            _resource = resource.Outer;
        }
    }
}
