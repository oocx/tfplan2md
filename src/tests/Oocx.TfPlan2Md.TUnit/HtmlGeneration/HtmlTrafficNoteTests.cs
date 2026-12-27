using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.HtmlGeneration.HtmlTrafficMatrixTests;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the review notes of the traffic matrix with rules that differ in the protocol, and with rules that can also be
/// about IPv6. <see cref="PacketNoteCheck"/> compares the notes for random rules with single packets.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, review notes).
/// </summary>
public class HtmlTrafficNoteTests
{
    private const string Opens = "⚠️ This plan opens";
    private const string OnlyIpv4 = " The plan does not show whether it takes effect for IPv6.";

    /// <summary>
    /// SSH and WinRM use only TCP, and RDP begins with TCP. So opening TCP matters, whatever UDP did before, and opening UDP
    /// matters only if TCP cannot use the port.
    /// </summary>
    /// <param name="open">The protocol and the ports that are open before and after.</param>
    /// <param name="added">The protocol and the ports that the plan adds.</param>
    /// <param name="expected">The ports in the note; empty for none.</param>
    [Test]
    [Arguments("Udp 3000-4000", "Tcp 3389", "port 3389 (RDP)")]
    [Arguments("Udp *", "Tcp 22", "port 22 (SSH)")]
    [Arguments("Udp *", "* *", "ports 22 (SSH), 3389 (RDP), 5985 (WinRM), 5986 (WinRM)")]
    [Arguments("Udp 22", "Tcp 22,3389", "ports 22 (SSH), 3389 (RDP)")]
    [Arguments("Tcp 80", "Udp 3389", "port 3389 (UDP)")]
    [Arguments("Tcp 3389", "Udp 3389", "")]
    [Arguments("Tcp 3389", "* 3389", "")]
    [Arguments("* 3389", "Tcp 3389", "")]
    [Arguments("Udp 3389", "Udp 3000-4000", "")]
    public void OpenedPort_IsNotedPerProtocol(string open, string added, string expected)
    {
        var before = Allow("open", 200, open);

        var notes = Notes([before], [before.DeepClone().AsObject(), Allow("added", 300, added)]);

        string.Join('\n', notes.Where(note => !note.Contains("never takes effect", StringComparison.Ordinal)))
            .Should().Be(expected.Length == 0 ? string.Empty : $"{Opens} {expected} to the Internet. Allowed by rule 300 added.");
    }

    [Test]
    public void TcpInsteadOfUdp_IsNoted_ButNotTheOtherWay()
    {
        Notes([Allow("rdp", 200, "Udp 3389")], [Allow("rdp", 200, "Tcp 3389")]).Should().Equal($"{Opens} port 3389 (RDP) to the Internet. Allowed by rule 200 rdp.");
        Notes([Allow("rdp", 200, "Tcp 3389")], [Allow("rdp", 200, "Udp 3389")]).Should().BeEmpty(because: "the plan takes access away");
    }

    /// <summary>
    /// A port that was certainly closed has its own note, also next to one that may have been open.
    /// </summary>
    [Test]
    public void CertainAndUncertainPorts_HaveSeparateNotes()
    {
        var odd = Rule("odd", 90, "not a port", "*", access: "Deny", protocol: "Tcp");
        var ssh = Allow("ssh", 100, "Tcp 22");

        Notes([odd, ssh], [ssh.DeepClone().AsObject(), Allow("rdp", 110, "Tcp 3389")]).Should().BeEquivalentTo(
            "⚠️ After this plan, it is possible to reach port 22 (SSH) from the Internet. Whether that was so before is not certain. Allowed by rule 100 ssh.",
            $"{Opens} port 3389 (RDP) to the Internet. Allowed by rule 110 rdp.");
    }

    [Test]
    public void PortsForDifferentAddresses_AreNotMixed()
        => Notes([], [Rule("ssh", 100, "22", "203.0.113.0/24"), Rule("rdp", 110, "3389", "198.51.100.7")]).Should().BeEquivalentTo(
            $"{Opens} port 22 (SSH) to public addresses: 203.0.113.0/24. Allowed by rule 100 ssh.",
            $"{Opens} port 3389 (RDP) to public addresses: 198.51.100.7. Allowed by rule 110 rdp.");

    [Test]
    public void InternetOnlyForIpv6_IsNamedSo_NextToOtherAddresses()
        => Notes([], [Rule("ssh", 100, "22", "::/0,203.0.113.0/24")]).Should().BeEquivalentTo(
            $"{Opens} port 22 (SSH) to the Internet (IPv6). Allowed by rule 100 ssh.",
            $"{Opens} port 22 (SSH) to public addresses: 203.0.113.0/24. Allowed by rule 100 ssh.");

    /// <summary>
    /// The documentation does not say whether <c>0.0.0.0/0</c> includes IPv6 addresses. Like the matrix, a note is about IPv4
    /// unless a rule names an IPv6 address.
    /// </summary>
    [Test]
    public void OtherFormOfAllAddresses_IsNotAChange_UnlessARuleNamesIpv6()
    {
        var before = Rule("all", 800, "*", "0.0.0.0/0", protocol: "*");
        var after = Rule("all", 800, "*", "*", protocol: "*");
        var ipv6 = Rule("ipv6", 700, "443", "2001:db8::/32");

        Notes([before], [after]).Should().BeEmpty();
        Notes([after], [before]).Should().BeEmpty();
        Notes([before.DeepClone().AsObject(), ipv6], [after.DeepClone().AsObject(), ipv6.DeepClone().AsObject()])
            .Should().ContainSingle(because: "the matrix has a row for the other IPv6 addresses").Which.Should().Contain("Whether that was so before is not certain").And.Contain("(IPv6)");
    }

    [Test]
    [Arguments("0.0.0.0/0", "0.0.0.0/0", "")]
    [Arguments("*", "0.0.0.0/0", "")]
    [Arguments("0.0.0.0/0", "10.0.0.0/8", "")]
    [Arguments("*", "Internet", "")]
    [Arguments("Storage", "Storage.WestUS", "")]
    [Arguments("0.0.0.0/0", "*", " for IPv4")]
    [Arguments("0.0.0.0/0", "Internet", " for IPv4")]
    [Arguments("0.0.0.0/0", "VirtualNetwork", " for IPv4")]
    [Arguments("0.0.0.0/0,Internet", "*", " for IPv4")]
    [Arguments("0.0.0.0/0,Internet", "Storage", "")]
    public void RuleAfterAnEqualOrWiderOne_NeverTakesEffect(string first, string second, string scope)
        => Notes([], [Rule("first", 800, "80", first), Rule("second", 900, "80", second)])
            .Should().Equal($"⚠️ Rule 900 second (inbound) never takes effect{scope}, because an earlier rule covers all its traffic: rule 800 first.{(scope.Length == 0 ? string.Empty : OnlyIpv4)}");

    [Test]
    [Arguments("10.0.0.0/8", "0.0.0.0/0")]
    [Arguments("Storage.WestUS", "Storage")]
    [Arguments("Internet", "*")]
    [Arguments("Storage", "Internet")]
    public void RuleAfterANarrowerOne_IsNotNoted(string first, string second)
        => Notes([], [Rule("first", 800, "80", first), Rule("second", 900, "80", second)]).Should().BeEmpty();

    private static JsonObject Allow(string name, int priority, string traffic)
        => Rule(name, priority, traffic.Split(' ')[1], "Internet", protocol: traffic.Split(' ')[0]);

    private static List<string> Notes(JsonObject[] before, JsonObject[] after)
        => InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", before, after)]));
}
