using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static Oocx.TfPlan2Md.Tests.HtmlGeneration.PacketCheck;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Checks the review notes of a security group with single packets, like <see cref="PacketCheck"/> does for its matrices.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, review notes).
/// </summary>
internal static class PacketNoteCheck
{
    private static readonly int[] ManagementPorts = [22, 3389, 5985, 5986];
    private static readonly int[] SourcePorts = [1000, 50000];
    private static readonly string[] PortProtocols = ["TCP", "UDP"];
    private static readonly string[] Protocols = ["TCP", "UDP", "ICMP", "ESP", "AH"];
    private static readonly string[] PortAttributes = ["destination_port_range", "destination_port_ranges"];

    /// <summary>Compares the notes of a card with what single packets find.</summary>
    internal static List<string> Errors(List<string> notes, JsonObject[] before, JsonObject[] after)
        => [.. Opened(notes, before, after), .. Covered(notes, after)];

    /// <summary>A port is noted if it was blocked before in every case and is allowed after in every case, and only if it is allowed after.</summary>
    private static IEnumerable<string> Opened(List<string> notes, JsonObject[] before, JsonObject[] after)
    {
        var rules = before.Concat(after).Where(rule => IsDirection(rule, inbound: true)).ToArray();
        var worldsBefore = Worlds(before.Where(rule => IsDirection(rule, inbound: true)).ToArray()).ToList();
        var worldsAfter = Worlds(after.Where(rule => IsDirection(rule, inbound: true)).ToArray()).ToList();
        var (owns, others) = Ends(rules, inbound: true);
        foreach (var port in ManagementPorts)
        {
            var open = notes.Where(note => Regex.IsMatch(note, $@"\bports? [^.]*\b{port} \(", RegexOptions.None, TimeSpan.FromSeconds(1))).ToList();
            var opens = false;
            var isReachable = false;
            foreach (var address in others.Where(IsPublic).GroupBy(other => other.Address))
            {
                // A service tag such as Storage names services of Azure, so a rule for it does not open a port to the Internet. The
                // plan does not show whether an address has a tag, so a rule for a tag must not matter.
                var untagged = address.Single(other => other.Tags.Length == 0);

                // The addresses of an application security group are not known either, and a member can be in another one too, so
                // all members must be alike.
                var hasGroups = owns.Exists(own => own.Groups.Length > 0);
                string Alone(Host own) => hasGroups ? string.Empty : own.Address;
                string[] Keys(Host own) => own.Groups.Length > 0 ? own.Groups : [Alone(own)];
                foreach (var target in owns.Where(own => own.IsIpv6 == untagged.IsIpv6).SelectMany(own => Keys(own), (own, key) => (own, key)).GroupBy(pair => pair.key, pair => pair.own))
                {
                    isReachable |= target.Any(own => PortProtocols.Any(protocol => Always(worldsAfter, protocol, own, untagged, allows: true)));
                    opens |= PortProtocols.Any(protocol => target.All(own => address.All(other => Always(worldsAfter, protocol, own, other, allows: true))))
                        && target.All(own => PortProtocols.All(protocol => Always(worldsBefore, protocol, own, untagged, allows: false)));
                }
            }

            if (opens && open.Count == 0)
            {
                yield return $"port {port} is opened without a note: {string.Join(" / ", notes)}";
            }

            if (!isReachable && open.Count > 0)
            {
                yield return $"port {port} is not open: {open[0]}";
            }

            bool Always(List<(Rule[] Rules, bool IsBroad)> worlds, string protocol, Host own, Host other, bool allows)
                => worlds.TrueForAll(world => Send(new Packet(protocol, port, 50000, own, other), world.Rules, true, world.IsBroad) == allows && Send(new Packet(protocol, port, 1000, own, other), world.Rules, true, world.IsBroad) == allows);
        }
    }

    /// <summary>A rule that a note calls ineffective decides about no packet, whatever the plan does not show.</summary>
    private static IEnumerable<string> Covered(List<string> notes, JsonObject[] after)
    {
        foreach (var note in notes.Where(note => note.Contains(" never takes effect", StringComparison.Ordinal)))
        {
            var match = Regex.Match(note, @"Rule (\d+) (\S+) \((\w+)\)", RegexOptions.None, TimeSpan.FromSeconds(1));
            var inbound = match.Groups[3].Value == "inbound";
            var directed = after.Where(rule => IsDirection(rule, inbound)).ToArray();
            var (owns, others) = Ends(directed, inbound);
            foreach (var (rules, isBroad) in Worlds(directed))
            {
                var wins = Packets(owns, others, directed).FirstOrDefault(packet => Array.Find(rules, candidate => Applies(candidate, packet, inbound, isBroad)) is { } first && first.Name == match.Groups[2].Value);
                if (wins is not null)
                {
                    yield return $"takes effect for {wins}: {note}";
                    break;
                }
            }
        }
    }

    private static IEnumerable<Packet> Packets(List<Host> owns, List<Host> others, JsonObject[] rules)
    {
        var ports = rules.SelectMany(rule => PortAttributes.SelectMany(name => rule[name] is JsonArray list ? list.Select(item => item!.GetValue<string>()) : [rule[name]?.GetValue<string>() ?? "*"]))
            .SelectMany(range => range.Split('-')).Where(port => port != "*").Select(port => int.Parse(port, System.Globalization.CultureInfo.InvariantCulture))
            .SelectMany(port => new[] { port - 1, port, port + 1 }).Append(60000).Where(port => port is >= 1 and <= 65535).Distinct().ToList();
        return from own in owns
               from other in others
               where own.IsIpv6 == other.IsIpv6
               from protocol in Protocols
               from port in protocol is "TCP" or "UDP" ? ports : [0]
               from sourcePort in SourcePorts
               select new Packet(protocol, port, sourcePort, own, other);
    }

    private static (List<Host> Own, List<Host> Other) Ends(JsonObject[] rules, bool inbound)
    {
        var (ownNames, otherNames) = (Named(rules, inbound ? "destination" : "source"), Named(rules, inbound ? "source" : "destination"));
        var hasIpv6 = ownNames.Concat(otherNames).Any(name => name.Contains("::", StringComparison.Ordinal));
        return (Find(ownNames, true), Find(otherNames, false));

        List<Host> Find(List<string> names, bool isOwn) => Hosts("all addresses", names, isOwn).Where(host => hasIpv6 || !host.IsIpv6).ToList();
    }
}
