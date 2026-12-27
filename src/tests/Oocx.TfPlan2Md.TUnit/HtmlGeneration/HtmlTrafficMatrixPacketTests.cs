using System.Text.Json.Nodes;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Compares the traffic matrices of random security groups with <see cref="PacketCheck"/>.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, success criteria).
/// </summary>
public class HtmlTrafficMatrixPacketTests
{
    /// <summary>The number of groups in a plan, and of plans.</summary>
    private const int Groups = 100;

    private static readonly string[] Prefixes =
    [
        "*", "*", "0.0.0.0/0", "Internet", "internet", "VirtualNetwork", "AzureLoadBalancer", "203.0.113.0/24", "203.0.113.5", "198.51.100.10/32", "150.0.0.0/8", "10.0.0.0/8", "10.0.1.0/24", "10.0.1.7",
        "192.168.0.0/16", "Storage", "Storage.WestUS", "Sql",
    ];

    private static readonly string[] Ipv6Prefixes = ["*", "Internet", "Storage", "::/0", "2001:db8:1::/48", "2600::/16", "fd00:1::/64"];
    private static readonly string[] Ipv6OwnPrefixes = ["*", "VirtualNetwork", "fd00:1::/64"];
    private static readonly string[] OwnPrefixes = ["*", "*", "*", "VirtualNetwork", "10.0.0.0/8", "10.0.1.0/24", "10.0.1.7", "172.16.0.0/12"];
    private static readonly string[] Ports = ["*", "*", "22", "80", "443", "20-100", "80-443", "3389", "1024-65535", "0-65535", "1-1023"];
    private static readonly string[] Protocols = ["Tcp", "Tcp", "tcp", "Udp", "*", "*", "Icmp", "Esp", "Ah"];
    private static readonly string[] UnknownAttributes = ["priority", "access", "protocol", "destination_port_range", "source_port_range", "source_address_prefix", "destination_address_prefix"];

    /// <summary>
    /// 1,200 random groups with rules before and after the change: every result and every note equals that of single packets.
    /// </summary>
    /// <param name="seed">The start value of the random numbers.</param>
    /// <returns>The task.</returns>
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(5)]
    [Arguments(6)]
    [Arguments(7)]
    [Arguments(8)]
    [Arguments(9)]
    [Arguments(10)]
    [Arguments(11)]
    [Arguments(12)]
    public async Task Matrix_RandomRules_EqualsTheCheckOfSinglePackets(int seed)
    {
        var random = new Random(seed);
        var groups = Enumerable.Range(0, Groups).Select(_ => Rules(random)).Select(before => (Before: before, After: random.Next(3) == 0 ? AddRule(random, before) : Rules(random))).ToList();
        var html = InsightPlans.Render(groups.Select((group, index) => Change(index, group.Before, group.After)));

        var errors = new List<string>();
        var (shown, opened, covered) = (0, 0, 0);
        for (var index = 0; index < groups.Count; index++)
        {
            var card = InsightPlans.ViewMarkup(html, $"azurerm_network_security_group.g{index}");
            shown += card.Contains("<div class=\"traffic-matrix\">", StringComparison.Ordinal) ? 1 : 0;
            var notes = InsightPlans.Notes(card);
            opened += notes.Count(note => note.Contains(" to the Internet", StringComparison.Ordinal) || note.Contains(" to public addresses", StringComparison.Ordinal));
            covered += notes.Count(note => note.Contains(" never takes effect", StringComparison.Ordinal));
            errors.AddRange(PacketCheck.Errors(card, groups[index].Before, groups[index].After).Concat(PacketNoteCheck.Errors(notes, groups[index].Before, groups[index].After)).Select(error => $"g{index}: {error}\n  before {Shown(groups[index].Before)}\n  after {Shown(groups[index].After)}"));
        }

        await Assert.That(string.Join('\n', errors.OrderBy(error => error.Contains(": certain", StringComparison.Ordinal)).Take(1))).IsEmpty();
        await Assert.That(shown).IsGreaterThan(Groups * 9 / 10);
        await Assert.That(Math.Min(opened, covered)).IsGreaterThan(0);
    }

    private static string Shown(JsonObject[] rules) => string.Join("\n    ", rules.Select(rule => rule.ToJsonString()));

    /// <summary>Keeps the rules as they are and adds one, as most plans do. It can be equal to one of them.</summary>
    private static JsonObject[] AddRule(Random random, JsonObject[] rules)
    {
        var added = (random.Next(4) == 0 ? rules[random.Next(rules.Length)] : Rules(random)[0]).DeepClone().AsObject();
        added["name"] = "added";
        added["priority"] = 90 + random.Next(250);
        return [.. rules.Select(rule => rule.DeepClone().AsObject()), added];
    }

    private static JsonObject[] Rules(Random random)
    {
        var hasIpv6 = random.Next(6) == 0;
        var unknown = random.Next(4) == 0 ? random.Next(5) : -1;
        return Enumerable.Range(0, random.Next(1, 6)).Select(index =>
        {
            var rule = new JsonObject
            {
                ["name"] = "r" + index,
                ["priority"] = random.Next(10) == 0 ? 200 : 100 + (random.Next(8) * 20) + index,
                ["access"] = random.Next(2) == 0 ? "Allow" : "Deny",
                ["direction"] = random.Next(4) == 0 ? "Outbound" : "Inbound",
                ["protocol"] = Pick(Protocols),
            };

            // Azure does not allow a rule with IPv4 addresses at one end and IPv6 addresses at the other.
            var isIpv6 = hasIpv6 && random.Next(3) == 0;
            var (prefixes, ownPrefixes) = isIpv6 ? (Ipv6Prefixes, Ipv6OwnPrefixes) : (Prefixes, OwnPrefixes);
            var isInbound = rule["direction"]!.GetValue<string>() == "Inbound";
            AddOne("source_port_range", random.Next(8) == 0 ? ["1024-65535", "50000"] : ["*"]);
            AddOne("destination_port_range", Ports);
            AddEnd("source", isInbound ? prefixes : ownPrefixes);
            AddEnd("destination", isInbound ? ownPrefixes : prefixes);
            if (index == unknown)
            {
                rule["unknown"] = Pick(UnknownAttributes);
            }

            return rule;

            void AddOne(string attribute, string[] values)
            {
                if (random.Next(3) == 0)
                {
                    rule[attribute + (attribute.EndsWith('x') ? "es" : "s")] = new JsonArray(Pick(values), Pick(values));
                }
                else
                {
                    rule[attribute] = Pick(values);
                }
            }

            void AddEnd(string end, string[] values)
            {
                if (random.Next(8) == 0)
                {
                    rule[end + "_application_security_group_ids"] = new JsonArray($"/subscriptions/s/resourceGroups/rg/providers/Microsoft.Network/applicationSecurityGroups/{(random.Next(2) == 0 ? "asg-a" : "asg-b")}");
                }
                else
                {
                    AddOne(end + "_address_prefix", values);
                }
            }
        }).ToArray();

        string Pick(string[] values) => values[random.Next(values.Length)];
    }

    /// <summary>Hides the unknown attribute of a rule: after the change it is unknown, before it is sensitive.</summary>
    private static JsonObject Change(int index, JsonObject[] before, JsonObject[] after)
    {
        var marks = (JsonObject[] rules) => new JsonObject { ["security_rule"] = new JsonArray([.. rules.Select(rule => rule["unknown"] is { } name ? new JsonObject { [name.GetValue<string>()] = true } : new JsonObject())]) }.ToJsonString();
        var state = (JsonObject[] rules) => new JsonObject { ["name"] = "g" + index, ["resource_group_name"] = "rg", ["security_rule"] = new JsonArray([.. rules.Select(Visible)]) }.ToJsonString();
        return InsightPlans.Change($"azurerm_network_security_group.g{index}", "update", state(before), state(after), marks(after), marks(before));
    }

    private static JsonObject Visible(JsonObject rule)
    {
        var copy = (JsonObject)rule.DeepClone();
        copy.Remove("unknown");
        return copy;
    }
}
