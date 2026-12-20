using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// The formatted values and same-name collisions of one resource in the HTML report's value bridge.
/// </summary>
/// <remarks>
/// Same-name collisions depend on every value of the resource, so they are decided before the first one is written,
/// as the markdown report decides them on the resource's finished text (feature 147, ADR-014).
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, identities).
/// </remarks>
/// <param name="owner">The formatter.</param>
/// <param name="change">The resource.</param>
/// <param name="markers">The identity markers of the run, or <c>null</c> when names are not resolved.</param>
/// <param name="identityScope">The identity resolver's scope for the resource, or <c>null</c>.</param>
/// <param name="outer">The resource around this one, or <c>null</c>.</param>
internal sealed class ResourceDisplayScope(
    MarkdownValueDisplayFormatter owner,
    ResourceChangeModel change,
    IdentityMarkerTable? markers,
    IDisposable? identityScope,
    ResourceDisplayScope? outer) : IDisposable
{
    /// <summary>The markup of each formatted value, by attribute path and value.</summary>
    private readonly Dictionary<(string Path, string Value), string?> _markup = [];

    /// <summary>The names that more than one ID of the resource resolves to.</summary>
    private readonly HashSet<string> _colliding = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the resource around this one, or <c>null</c>.</summary>
    internal ResourceDisplayScope? Outer => outer;

    /// <summary>
    /// Reads markup outside any resource back into parts; no name collides.
    /// </summary>
    /// <param name="markup">The markup.</param>
    /// <param name="markers">The identity markers of the run, or <c>null</c>.</param>
    /// <returns>The display value, or <c>null</c> when the markup cannot be read back.</returns>
    internal static DisplayValue? ReadOutside(string markup, IdentityMarkerTable? markers) => IdentityMarkerReader.Read(markup, markers, []);

    /// <summary>
    /// Decides the same-name collisions of the resource from the values the report shows.
    /// </summary>
    /// <param name="shownValues">The attribute paths and values, never a masked one.</param>
    internal void DecideCollisions(IReadOnlyList<KeyValuePair<string, string>> shownValues)
    {
        if (markers is null)
        {
            return;
        }

        var entries = shownValues
            .Select(shown => Markup(shown.Key, shown.Value))
            .OfType<string>()
            .SelectMany(markup => IdentityCollisions.Entries(markup, markers));
        _colliding.UnionWith(IdentityCollisions.CollidingNames(entries));
    }

    /// <summary>
    /// Returns the markup of a value, formatting it once per resource.
    /// </summary>
    /// <param name="attributePath">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <returns>The markup, or <c>null</c> when the value is shown as it is.</returns>
    internal string? Markup(string attributePath, string value)
    {
        if (!_markup.TryGetValue((attributePath, value), out var markup))
        {
            markup = owner.FormatMarkup(change, attributePath, value);
            _markup[(attributePath, value)] = markup;
        }

        return markup;
    }

    /// <summary>
    /// Reads markup of this resource back into parts.
    /// </summary>
    /// <param name="markup">The markup.</param>
    /// <returns>The display value, or <c>null</c> when the markup cannot be read back.</returns>
    internal DisplayValue? Read(string markup) => IdentityMarkerReader.Read(markup, markers, _colliding);

    /// <inheritdoc/>
    public void Dispose()
    {
        identityScope?.Dispose();
        owner.End(this);
    }
}
