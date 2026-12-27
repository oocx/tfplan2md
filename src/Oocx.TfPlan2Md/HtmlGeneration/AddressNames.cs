using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Adds the names of networks and addresses to the values of the HTML report.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§5).
/// </summary>
/// <param name="names">The names.</param>
internal sealed class AddressNames(NetworkNames names)
{
    private const string Icon = "🌐\u00A0";
    private ResourceChangeModel? _change;
    private IReadOnlySet<string>? _card;

    /// <summary>
    /// Names the addresses of a value.
    /// </summary>
    /// <param name="display">The value.</param>
    /// <param name="change">The resource that has the value, or <c>null</c>. Its own name is left out.</param>
    /// <returns>The value with names.</returns>
    internal DisplayValue? AddTo(DisplayValue? display, ResourceChangeModel? change)
        => display is null || names.IsEmpty || !display.Parts.Any(part => AddressOf(part) is not null)
            ? display
            : new DisplayValue(display.Parts.Select(part => AddTo(part, change)).ToList());

    /// <summary>
    /// Names the address of a part.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="change">The resource that has the value, or <c>null</c>.</param>
    /// <returns>The part, with a name if it is an address that has one.</returns>
    internal DisplayPart AddTo(DisplayPart part, ResourceChangeModel? change)
        => AddressOf(part) is { } address && Find(address, change) is { } name ? part with { Address = address, AddressName = name } : part;

    /// <summary>
    /// Finds the text for an address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="change">The resource that shows it, or <c>null</c>.</param>
    /// <returns>The text, or <c>null</c>.</returns>
    internal string? Find(string address, ResourceChangeModel? change)
    {
        if (!ReferenceEquals(_change, change))
        {
            _change = change;
            _card = change is null ? null : NetworkNames.OwnersIn(change);
        }

        return names.Find(address, _card)?.Text;
    }

    private static string? AddressOf(DisplayPart part)
        => part.Address ?? (part.Kind == DisplayPartKind.Code && part.Text.StartsWith(Icon, StringComparison.Ordinal) ? part.Text[Icon.Length..] : null);
}
