using System.Globalization;

namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// An address range in CIDR form, IPv4 or IPv6.
/// </summary>
/// <remarks>
/// Two such ranges are either separate, or one contains the other. The parser is strict: a text that is not clearly a
/// range is not one, so nothing is calculated from it.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
/// <param name="isIpv6">Whether the range has IPv6 addresses.</param>
/// <param name="first">The first address.</param>
/// <param name="length">The length of the prefix.</param>
/// <param name="text">The range as the plan writes it.</param>
internal sealed class AddressRange(bool isIpv6, UInt128 first, int length, string text)
{
    /// <summary>Gets a value indicating whether the range has IPv6 addresses.</summary>
    internal bool IsIpv6 { get; } = isIpv6;

    /// <summary>Gets the first address.</summary>
    internal UInt128 First { get; } = first;

    /// <summary>Gets the length of the prefix.</summary>
    internal int Length { get; } = length;

    /// <summary>Gets the range as the plan writes it.</summary>
    internal string Text { get; } = text;

    /// <summary>Gets the number of bits after the prefix.</summary>
    private int HostBits => (IsIpv6 ? 128 : 32) - Length;

    /// <summary>Gets the number of addresses. It is exact for IPv4.</summary>
    internal double Count => Math.Pow(2, HostBits);

    /// <summary>Gets a text that sorts ranges by family, first address and size.</summary>
    internal string SortKey => string.Create(CultureInfo.InvariantCulture, $"{(IsIpv6 ? 6 : 4)}{(ulong)(First >> 64):x16}{(ulong)First:x16}{Length:d3}");

    /// <summary>Gets a value indicating whether the range is a single address.</summary>
    internal bool IsSingle => HostBits == 0;

    /// <summary>Gets the range without the bits after the prefix. A single address has no prefix.</summary>
    internal string Shown
    {
        get
        {
            if (IsIpv6)
            {
                return IsSingle ? Text.Split('/')[0] : Text;
            }

            return Address(0) + (IsSingle ? string.Empty : "/" + Length.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Reads a range or a single address.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The range, or <c>null</c> if the text is none.</returns>
    internal static AddressRange? TryParseAny(string text)
    {
        if (text.Contains('/', StringComparison.Ordinal))
        {
            return TryParse(text);
        }

        var suffix = text.Contains(':', StringComparison.Ordinal) ? "/128" : "/32";
        var address = TryParse(text + suffix);
        return address is null ? null : new AddressRange(address.IsIpv6, address.First, address.Length, text);
    }

    /// <summary>
    /// Returns the range with a shorter prefix that contains this one.
    /// </summary>
    /// <param name="length">The length of the prefix, at most the one of this range.</param>
    /// <returns>The first address of that range.</returns>
    internal UInt128 FirstWith(int length) => FirstOf(First, (IsIpv6 ? 128 : 32) - length);

    /// <summary>
    /// Reads a range.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The range, or <c>null</c> if the text is none.</returns>
    internal static AddressRange? TryParse(string text)
    {
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        var hasColon = text.Contains(':', StringComparison.Ordinal);
        var bits = hasColon ? 128 : 32;
        var prefix = slash < 0 ? -1 : Number(text[(slash + 1)..], bits);
        if (prefix < 0)
        {
            return null;
        }

        var parts = hasColon ? Groups(text[..slash]) : text[..slash].Split('.');
        if (parts.Length != (hasColon ? 8 : 4))
        {
            return null;
        }

        var address = UInt128.Zero;
        foreach (var part in parts)
        {
            var number = hasColon ? HexNumber(part) : Number(part, 255);
            if (number < 0)
            {
                return null;
            }

            address = (address << (hasColon ? 16 : 8)) + (uint)number;
        }

        return new AddressRange(hasColon, FirstOf(address, bits - prefix), prefix, text);
    }

    /// <summary>
    /// Tells whether this range contains another one, or is the same.
    /// </summary>
    /// <param name="other">The other range.</param>
    /// <returns><c>true</c> if every address of the other range is in this one.</returns>
    internal bool Contains(AddressRange other)
        => IsIpv6 == other.IsIpv6 && Length <= other.Length && FirstOf(other.First, HostBits) == First;

    /// <summary>
    /// Returns the addresses that two ranges share.
    /// </summary>
    /// <param name="other">The other range.</param>
    /// <returns>The smaller range, or <c>null</c> if they share none.</returns>
    internal AddressRange? Shared(AddressRange other)
    {
        if (Contains(other))
        {
            return other;
        }

        return other.Contains(this) ? this : null;
    }

    /// <summary>
    /// Adds the addresses that this range shares with others, each range once.
    /// </summary>
    /// <param name="others">The other ranges.</param>
    /// <param name="shared">The list to add to.</param>
    internal void AddShared(IReadOnlyList<AddressRange> others, List<AddressRange> shared)
    {
        foreach (var other in others)
        {
            if (Shared(other) is { } both && !shared.Exists(known => known.SortKey == both.SortKey))
            {
                shared.Add(both);
            }
        }
    }

    /// <summary>
    /// Returns where another range starts or ends within this one.
    /// </summary>
    /// <param name="other">The other range, which this one contains.</param>
    /// <returns>The start and the end, from 0 to 1.</returns>
    internal (double From, double To) Place(AddressRange other)
    {
        var from = (double)(other.First - First) / Count;
        return (from, from + (other.Count / Count));
    }

    /// <summary>
    /// Formats an IPv4 address of this range.
    /// </summary>
    /// <param name="offset">The number of addresses before it.</param>
    /// <returns>The address.</returns>
    internal string Address(uint offset)
    {
        var address = (uint)First + offset;
        return string.Create(CultureInfo.InvariantCulture, $"{address >> 24}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}");
    }

    /// <summary>
    /// Sets the last bits of an address to zero.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="hostBits">The number of bits.</param>
    /// <returns>The first address of the range.</returns>
    private static UInt128 FirstOf(UInt128 address, int hostBits)
        => hostBits == 128 ? UInt128.Zero : (address >> hostBits) << hostBits;

    /// <summary>
    /// Splits an IPv6 address into its groups. The mixed form with an IPv4 address at the end is not supported.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The groups; not eight of them if the text is no address.</returns>
    private static string[] Groups(string text)
    {
        var gap = text.IndexOf("::", StringComparison.Ordinal);
        if (gap < 0)
        {
            return text.Split(':');
        }

        var start = gap == 0 ? [] : text[..gap].Split(':');
        var end = gap + 2 == text.Length ? [] : text[(gap + 2)..].Split(':');
        var missing = 8 - start.Length - end.Length;
        return missing < 1 ? [] : [.. start, .. Enumerable.Repeat("0", missing), .. end];
    }

    /// <summary>
    /// Reads a decimal number without leading zeros, which some tools read as octal.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="maximum">The largest value.</param>
    /// <returns>The number, or -1.</returns>
    private static int Number(string text, int maximum)
        => text.Length is > 0 and <= 3 && text.All(char.IsAsciiDigit) && (text.Length == 1 || text[0] != '0')
            && int.Parse(text, CultureInfo.InvariantCulture) is var number && number <= maximum ? number : -1;

    /// <summary>
    /// Reads a group of an IPv6 address.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number, or -1.</returns>
    private static int HexNumber(string text)
        => text.Length is > 0 and <= 4 && text.All(char.IsAsciiHexDigit) ? Convert.ToInt32(text, 16) : -1;
}
