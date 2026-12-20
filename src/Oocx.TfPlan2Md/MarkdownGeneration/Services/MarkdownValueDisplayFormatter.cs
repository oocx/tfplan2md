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
    /// <summary>Gets the identity markers, or <c>null</c> when names are not resolved.</summary>
    private IdentityMarkerTable? Markers => values.Identity is { Enabled: true } identity ? identity.Markers : null;

    /// <inheritdoc/>
    public IDisposable BeginResource(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return values.Identity?.BeginResource(change.Type, change.Address) ?? EmptyScope.Instance;
    }

    /// <inheritdoc/>
    public DisplayValue? Format(ResourceChangeModel change, string attributePath, string value)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (string.IsNullOrWhiteSpace(value) || !MarkupDisplayParser.CanReadBack(value))
        {
            // A value with markup characters is shown as it is: its formatted text could not be read back exactly.
            return null;
        }

        var markup = MarkdownHelpers.FormatAttributeValueTableWithRegistryResource(attributePath, value, change.ProviderName, null, values, icons);
        var display = MarkupDisplayParser.Parse(markup, Markers);

        // A value that only gained a code span is shown as it is.
        return display is { Parts: [{ Kind: DisplayPartKind.Code } only], Identities.Count: 0 } && string.Equals(only.Text, value, StringComparison.Ordinal)
            ? null
            : display;
    }

    /// <inheritdoc/>
    public DisplayValue? SummaryDetails(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return SummaryDetailsBuilder.Build(renderers, change, values, icons) is { } details ? MarkupDisplayParser.Parse(details, Markers) : null;
    }

    /// <summary>
    /// A scope that does nothing, for runs without name resolution.
    /// </summary>
    private sealed class EmptyScope : IDisposable
    {
        /// <summary>The shared instance.</summary>
        internal static readonly EmptyScope Instance = new();

        /// <inheritdoc/>
        public void Dispose()
        {
            // Nothing to end.
        }
    }
}
