using System.Globalization;

namespace Oocx.TfPlan2Md.HtmlGeneration.Explanations;

/// <summary>
/// Explains an IPv4 range in CIDR notation: the first and last address and the number of addresses.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal sealed class Ipv4RangeExplainer : IValueExplainer
{
    /// <summary>The words that name addresses.</summary>
    private static readonly string[] AddressWords =
        ["address", "addresses", "cidr", "cidrs", "ip", "ips", "network", "networks", "prefix", "prefixes", "range", "ranges", "space", "spaces", "subnet", "subnets"];

    /// <inheritdoc/>
    public ValueDescription? Describe(string resourceType, string path, string value)
        => AttributeNameWords.Contains(path, AddressWords) && Ipv4Range.TryParse(value) is { } range ? new ValueDescription(Text(range)) : null;

    /// <inheritdoc/>
    public string? Compare(string before, string after)
    {
        var difference = Ipv4Range.TryParse(after)!.Count - Ipv4Range.TryParse(before)!.Count;
        var direction = difference > 0 ? "more" : "fewer";
        var noun = Math.Abs(difference) == 1 ? "address" : "addresses";
        return difference == 0 ? "The number of addresses stays the same." : $"{Number(Math.Abs(difference))} {direction} {noun}.";
    }

    /// <summary>
    /// Describes a range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns>The addresses and their number.</returns>
    private static string Text(Ipv4Range range)
        => range.Count == 1
            ? "1 address"
            : $"{Ipv4Range.Format(range.First)} – {Ipv4Range.Format(range.First + range.Count - 1)}, {Number(range.Count)} addresses";

    /// <summary>
    /// Formats a number with thousands separators.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    internal static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}

/// <summary>
/// An IPv4 range.
/// </summary>
/// <param name="First">The first address as a number.</param>
/// <param name="Count">The number of addresses.</param>
internal sealed record Ipv4Range(long First, long Count)
{
    /// <summary>
    /// Parses a range in CIDR notation. Only the plain form is accepted, such as <c>10.0.1.0/24</c>: a version number or
    /// another text that only looks similar is no range.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The range that contains the address, or <c>null</c>.</returns>
    internal static Ipv4Range? TryParse(string text)
    {
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0 || Part(text[(slash + 1)..], 32) is not { } length || text[..slash].Split('.') is not { Length: 4 } octets)
        {
            return null;
        }

        var address = 0L;
        foreach (var octet in octets)
        {
            if (Part(octet, 255) is not { } number)
            {
                return null;
            }

            address = (address * 256) + number;
        }

        var count = 1L << (32 - length);
        return new Ipv4Range(address / count * count, count);
    }

    /// <summary>
    /// Formats an address.
    /// </summary>
    /// <param name="address">The address as a number.</param>
    /// <returns>The dotted form.</returns>
    internal static string Format(long address)
        => string.Create(CultureInfo.InvariantCulture, $"{address >> 24}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}");

    /// <summary>
    /// Parses a decimal number without a sign or leading zeros.
    /// </summary>
    /// <param name="text">The digits.</param>
    /// <param name="maximum">The largest valid number.</param>
    /// <returns>The number, or <c>null</c>.</returns>
    private static int? Part(string text, int maximum)
        => text.Length is > 0 and <= 3 && text.All(char.IsAsciiDigit) && (text.Length == 1 || text[0] != '0')
            && int.Parse(text, CultureInfo.InvariantCulture) is var number && number <= maximum ? number : null;
}
