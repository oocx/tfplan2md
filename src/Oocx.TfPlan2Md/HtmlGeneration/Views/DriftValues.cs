using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// The values of one drift entry: identifiers read as names, with the entry's own identifier legend and popovers.
/// </summary>
/// <remarks>
/// Names collide within an entry, as in the markdown report, so the entry names all of its values up front. Masked
/// values must be left out; <see cref="HtmlValues.FormatDrift"/> skips tokens as a second line of defence (R7).
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Drift),
/// docs/features/171-html-output/specification.md (§2.4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Connects the value formatter, legend and popovers for one drift entry.")]
internal sealed class DriftValues
{
    private readonly HtmlReportContext _context;
    private readonly string _resourceType;
    private readonly HashSet<string> _colliding;
    private readonly List<DisplayIdentity> _legend = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="DriftValues"/> class and decides which names collide.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="resourceType">The type of the drifted resource.</param>
    /// <param name="shown">Every value the entry shows, by attribute path.</param>
    internal DriftValues(HtmlReportContext context, string resourceType, IEnumerable<(string Path, string? Value)> shown)
    {
        _context = context;
        _resourceType = resourceType;
        _colliding = DisplayIdentityReference.CollidingNames(shown
            .SelectMany(value => context.Values.FormatDrift(resourceType, value.Path, value.Value)?.Parts ?? [])
            .Select(part => part.Identity)
            .OfType<DisplayIdentityReference>());
        context.Popovers.Begin("drift " + resourceType);
    }

    /// <summary>
    /// Resolves a value and lists its identifier in the legend.
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <returns>The name, or <c>null</c> when the value is shown as it is.</returns>
    internal DisplayValue? Format(string path, string? value)
    {
        var display = _context.Values.FormatDrift(_resourceType, path, value)?.Resolve(_colliding);
        _legend.AddRange(display?.Identities.Where(identity => !_legend.Exists(known => DisplayIdentity.SameRow(known, identity))) ?? []);
        return display;
    }

    /// <summary>
    /// Writes a value; a missing value reads "no value".
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <param name="inSummary">Whether the value stands in the entry's summary line, where a button would fight with the
    /// line's own click; the legend still lists the identifier.</param>
    internal void Write(string path, string? value, bool inSummary = false)
    {
        var html = _context.Writer;
        if (value is null)
        {
            html.Text("no value");
        }
        else if (Format(path, value) is { } display)
        {
            ValueView.WriteValue(html, display, value, isSensitive: false, popovers: inSummary ? null : _context.Popovers);
        }
        else
        {
            html.Code(value);
        }
    }

    /// <summary>
    /// Writes the display name of the drifted resource after its address, when it has one.
    /// </summary>
    /// <param name="address">The resource address.</param>
    internal void WriteResourceName(string address)
    {
        if (_context.Values.DriftedResourceName(address) is { } name)
        {
            _context.Writer.Text(" — ");
            ValueView.WriteParts(_context.Writer, name);
        }
    }

    /// <summary>
    /// Writes the entry's identifier legend and popovers.
    /// </summary>
    internal void End() => IdentityLegendView.Write(_context, _legend);
}
