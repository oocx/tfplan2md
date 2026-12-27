using System.Net;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting.Networks;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the calculation with address ranges against a simple one that compares single addresses.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </summary>
public class AddressRangeTests
{
    [Test]
    [Arguments("10.0.0.0/8", 8)]
    [Arguments("10.0.0.5/32", 32)]
    [Arguments("0.0.0.0/0", 0)]
    [Arguments("::/0", 0)]
    [Arguments("fd00:20::/48", 48)]
    [Arguments("2001:db8:1:2:3:4:5:6/128", 128)]
    public void Ranges_AreRead(string text, int length)
    {
        var range = AddressRange.TryParse(text);

        range.Should().NotBeNull();
        range!.Length.Should().Be(length);
        range.Text.Should().Be(text);
    }

    [Test]
    [Arguments("")]
    [Arguments("10.0.0.0")]
    [Arguments("10.0.0.0/33")]
    [Arguments("10.0.0.0/")]
    [Arguments("10.0.0/8")]
    [Arguments("10.0.0.256/8")]
    [Arguments("010.0.0.0/8")]
    [Arguments("10.0.0.0/08")]
    [Arguments("10.0.0.0/8 ")]
    [Arguments("10.0.0.-1/8")]
    [Arguments("::1::/64")]
    [Arguments(":/64")]
    [Arguments(":::/64")]
    [Arguments("1:2:3:4:5:6:7/64")]
    [Arguments("1:2:3:4:5:6:7:8::/64")]
    [Arguments("1:2:3:4:5:6:7:8:9/64")]
    [Arguments("fd00::12345/64")]
    [Arguments("fd00::g/64")]
    [Arguments("::ffff:10.0.0.0/104")]
    [Arguments("fd00::/129")]
    public void OtherTexts_AreNoRange(string text) => AddressRange.TryParse(text).Should().BeNull();

    [Test]
    [Arguments("::")]
    [Arguments("::1")]
    [Arguments("1::")]
    [Arguments("fe80::1:2")]
    [Arguments("1:2:3:4:5:6:7::")]
    [Arguments("::2:3:4:5:6:7:8")]
    [Arguments("ABCD:ef01::9")]
    public void Ipv6Address_EqualsTheOneOfTheFramework(string text)
        => AddressRange.TryParse(text + "/128")!.First.Should().Be(new UInt128(High(text, 0), High(text, 8)));

    /// <summary>
    /// The ranges are inside a small block, so that every address can be compared.
    /// </summary>
    [Test]
    public void SharedRanges_EqualThoseOfSingleAddresses()
    {
        var random = new Random(171);
        for (var round = 0; round < 3000; round++)
        {
            var (left, leftSet) = Next(random);
            var (right, rightSet) = Next(random);
            var both = leftSet.Intersect(rightSet).ToHashSet();
            var shared = left.Shared(right);

            (shared is not null).Should().Be(both.Count > 0, because: $"{left.Text} and {right.Text}");
            (shared?.Count ?? 0).Should().Be(both.Count);
            left.Contains(right).Should().Be(rightSet.IsSubsetOf(leftSet));
            if (left.Contains(right))
            {
                var (from, to) = left.Place(right);
                (from * leftSet.Count).Should().Be(rightSet.Min() - leftSet.Min());
                ((to - from) * leftSet.Count).Should().BeApproximately(rightSet.Count, 1e-6);
            }
        }
    }

    [Test]
    public void Cover_EqualsTheResultOfSingleAddresses()
    {
        var random = new Random(5);
        for (var round = 0; round < 2000; round++)
        {
            var space = Enumerable.Range(0, random.Next(1, 6)).Select(_ => Next(random)).ToList();
            var (range, set) = Next(random);
            var ranges = new AddressRanges([], space.ConvertAll(item => item.Range), Oocx.TfPlan2Md.Reporting.States.StateGap.None);

            ranges.Cover(range).Should().Be(set.IsSubsetOf(space.SelectMany(item => item.Addresses)), because: $"{range.Text} in {string.Join(", ", space.Select(item => item.Range.Text))}");
        }
    }

    [Test]
    public void BothFamilies_ShareNothing() => AddressRange.TryParse("::/0")!.Shared(AddressRange.TryParse("0.0.0.0/0")!).Should().BeNull();

    /// <summary>
    /// Creates a range within 10.9.8.0/24 with a random host part, and lists its addresses.
    /// </summary>
    private static (AddressRange Range, HashSet<int> Addresses) Next(Random random)
    {
        var length = random.Next(24, 33);
        var address = random.Next(256);
        var mask = 0xFF & (0xFF << (32 - length));
        var addresses = Enumerable.Range(0, 256).Where(candidate => (candidate & mask) == (address & mask)).ToHashSet();
        return (AddressRange.TryParse($"10.9.8.{address}/{length}")!, addresses);
    }

    /// <summary>
    /// Reads eight bytes of an IPv6 address.
    /// </summary>
    private static ulong High(string text, int start) => System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(IPAddress.Parse(text).GetAddressBytes().AsSpan(start));
}
