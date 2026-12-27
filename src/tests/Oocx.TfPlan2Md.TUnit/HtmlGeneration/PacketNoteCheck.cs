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
    private static readonly (int Port, string Name)[] ManagementPorts = [(22, "SSH"), (3389, "RDP"), (5985, "WinRM"), (5986, "WinRM")];
    private static readonly int[] SourcePorts = [1000, 50000];
    private static readonly string[] Protocols = ["TCP", "UDP", "ICMP", "ESP", "AH"];
    private static readonly string[] PortProtocols = ["TCP", "UDP"];
    private static readonly string[] PortAttributes = ["destination_port_range", "destination_port_ranges", "source_port_range", "source_port_ranges"];
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    /// <summary>What is true for a port, a protocol, an address and what is behind the group, whatever the plan does not show.</summary>
    [Flags]
    private enum Facts
    {
        None = 0,
        ClosedBefore = 1,
        OpenBefore = 2,
        ReachableAfter = 4,
        OpenAfter = 8,
    }

    /// <summary>Compares the notes of a card with what single packets find.</summary>
    internal static List<string> Errors(List<string> notes, JsonObject[] before, JsonObject[] after)
        => [.. Opened(notes, before, after), .. Covered(notes, before, after)];

    /// <summary>
    /// Compares each port and each address of the notes with the packets. A port that is opened for TCP always has a note, and
    /// one that is opened only for UDP has one unless TCP can use it anyway.
    /// </summary>
    private static IEnumerable<string> Opened(List<string> notes, JsonObject[] before, JsonObject[] after)
    {
        var rules = before.Concat(after).Where(rule => IsDirection(rule, inbound: true)).ToArray();
        var worldsBefore = Worlds(before.Where(rule => IsDirection(rule, inbound: true)).ToArray()).ToList();
        var worldsAfter = Worlds(after.Where(rule => IsDirection(rule, inbound: true)).ToArray()).ToList();
        var (owns, others) = Ends(rules, inbound: true, onlyNamedFamilies: true);

        // A note is right if the port is opened to one host. The members of an application security group are not known, and a
        // member can be in another one too, so a port must have a note only if all of them are alike.
        var hasGroups = owns.Exists(own => own.Groups.Length > 0);
        string Alone(Host own) => hasGroups ? string.Empty : own.Address;
        string[] Keys(Host own) => own.Groups.Length > 0 ? own.Groups : [Alone(own)];
        var targets = owns.SelectMany(own => Keys(own).Select(key => (own, key))).GroupBy(pair => (pair.key, pair.own.IsIpv6), pair => pair.own).Select(target => target.ToList()).ToList();
        var groupCount = targets.Count;
        var hasRelatedTags = before.Any(rule => rule.ToJsonString().Contains("Storage.WestUS", StringComparison.Ordinal));
        targets.AddRange(owns.Select(own => new List<Host> { own }));
        var addresses = others.Where(IsPublic).GroupBy(other => other.Address).ToList();
        var known = new Dictionary<(int Port, string Protocol, string Address, int Target), Facts>();
        var texts = notes.Where(note => note.Contains("This plan opens port", StringComparison.Ordinal) || note.Contains("After this plan, it is possible to reach port", StringComparison.Ordinal)).Select(Read).ToList();
        foreach (var note in texts)
        {
            foreach (var (port, protocol) in note.Ports)
            {
                foreach (var source in note.Sources.Where(source => !Matching(source).Any(address => Fitting(address, groupCount, owns.Count).Any(target => IsRight(note.IsSure, port, protocol, address, target)))))
                {
                    yield return $"{protocol} port {port} is not opened to {source}: {note.Text}";
                }
            }
        }

        foreach (var (port, _) in ManagementPorts)
        {
            foreach (var address in addresses)
            {
                foreach (var protocol in PortProtocols.Where(protocol => Fitting(address, 0, groupCount).Any(target => MustHaveNote(port, protocol, address, target))))
                {
                    if (!texts.Exists(note => note.Ports.Contains((port, protocol)) && (note.IsShort || note.Sources.Exists(source => source == "Internet" || (source == "Internet (IPv6)" && address.First().IsIpv6) || Matching(source).Contains(address)))))
                    {
                        yield return $"{protocol} port {port} is opened to {address.Key} without a note: {string.Join(" / ", notes)}";
                    }
                }
            }
        }

        IEnumerable<int> Fitting(IGrouping<string, Host> address, int first, int count) => Enumerable.Range(first, count).Where(target => targets[target][0].IsIpv6 == address.First().IsIpv6);

        IEnumerable<IGrouping<string, Host>> Matching(string source)
        {
            var names = Named(rules, "source");
            var hosts = Hosts(source, names, false).Select(host => host.Address).ToHashSet(StringComparer.Ordinal);
            return addresses.Where(address => hosts.Contains(address.Key));
        }

        // The matrix looks at each rule alone, so it does not see that a rule for Storage makes a later one for Storage.WestUS useless.
        // Then it says that the result is not certain, although it is.
        bool IsRight(bool isSure, int port, string protocol, IGrouping<string, Host> address, int target)
        {
            var facts = Of(port, protocol, address, target);
            return facts.HasFlag(Facts.ReachableAfter) && (isSure ? facts.HasFlag(Facts.ClosedBefore) : hasRelatedTags || !facts.HasFlag(Facts.OpenBefore)) && !IsUsedByTcp(port, protocol, address, target);
        }

        bool MustHaveNote(int port, string protocol, IGrouping<string, Host> address, int target)
        {
            var facts = Of(port, protocol, address, target);
            return facts.HasFlag(Facts.OpenAfter | Facts.ClosedBefore) && (protocol == "TCP" || Of(port, "TCP", address, target).HasFlag(Facts.ClosedBefore)) && !IsReachableByTcp(port, protocol, address, target);
        }

        bool IsUsedByTcp(int port, string protocol, IGrouping<string, Host> address, int target)
            => protocol == "UDP" && (Of(port, "TCP", address, target) & (Facts.OpenBefore | Facts.OpenAfter)) != Facts.None;

        bool IsReachableByTcp(int port, string protocol, IGrouping<string, Host> address, int target)
            => protocol == "UDP" && Of(port, "TCP", address, target).HasFlag(Facts.ReachableAfter);

        Facts Of(int port, string protocol, IGrouping<string, Host> address, int target)
        {
            if (known.TryGetValue((port, protocol, address.Key, target), out var facts))
            {
                return facts;
            }

            // A service tag such as Storage names services of Azure, so a rule for it does not open a port to the Internet. The
            // plan does not show whether an address has a tag, so a rule for a tag must not matter.
            var untagged = address.Single(other => other.Tags.Length == 0);
            facts |= targets[target].TrueForAll(own => Always(worldsBefore, own, untagged, false)) ? Facts.ClosedBefore : Facts.None;
            facts |= targets[target].TrueForAll(own => address.All(other => Always(worldsBefore, own, other, true))) ? Facts.OpenBefore : Facts.None;
            facts |= targets[target].Exists(own => Always(worldsAfter, own, untagged, true)) ? Facts.ReachableAfter : Facts.None;
            facts |= targets[target].TrueForAll(own => address.All(other => Always(worldsAfter, own, other, true))) ? Facts.OpenAfter : Facts.None;
            known.Add((port, protocol, address.Key, target), facts);
            return facts;

            bool Always(List<(Rule[] Rules, bool IsBroad)> worlds, Host own, Host other, bool allows)
                => worlds.TrueForAll(world => Array.TrueForAll(SourcePorts, source => Send(new Packet(protocol, port, source, own, other), world.Rules, true, world.IsBroad) == allows));
        }
    }

    /// <summary>Reads a note about open ports. A name that is not that of the service is the protocol.</summary>
    private static (string Text, bool IsSure, List<(int Port, string Protocol)> Ports, List<string> Sources, bool IsShort) Read(string note)
    {
        var match = Regex.Match(note, @"ports? (.*?\)) (?:to|from) (?:the (Internet(?: \(IPv6\))?)|public addresses: (.*?))\. (?:Allowed|Whether)", RegexOptions.None, Limit);
        var ports = Regex.Matches(match.Groups[1].Value, @"(\d+) \((\w+)\)", RegexOptions.None, Limit)
            .Select(port => (Number: int.Parse(port.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), Name: port.Groups[2].Value))
            .Select(port => (port.Number, ManagementPorts.Contains((port.Number, port.Name)) ? "TCP" : port.Name)).ToList();
        var sources = match.Groups[2].Success ? [match.Groups[2].Value] : Regex.Replace(match.Groups[3].Value, @",? and \d+ more$", string.Empty, RegexOptions.None, Limit).Split(", ").ToList();
        return (note, note.Contains("This plan opens", StringComparison.Ordinal), ports, sources, sources[0].Length != match.Groups[3].Length && match.Groups[3].Value.EndsWith(" more", StringComparison.Ordinal));
    }

    /// <summary>
    /// A rule that a note calls ineffective decides about no packet, whatever the plan does not show, and every such rule that is
    /// new or changed has a note. Without an IPv6 address in the rules, a note may be only about IPv4, but only if that matters.
    /// </summary>
    private static IEnumerable<string> Covered(List<string> notes, JsonObject[] before, JsonObject[] after)
    {
        foreach (var rule in after.Where(rule => rule["unknown"] is null))
        {
            var name = rule["name"]!.GetValue<string>();
            var note = notes.Find(note => note.Contains($" {name} (", StringComparison.Ordinal) && note.Contains(" never takes effect", StringComparison.Ordinal));
            var inbound = IsDirection(rule, inbound: true);
            var directed = after.Where(other => IsDirection(other, inbound)).ToArray();
            var worlds = Worlds(directed).ToList();
            var all = before.Concat(after).Where(other => IsDirection(other, inbound)).ToArray();
            var packets = Packets(Ends(all, inbound, onlyNamedFamilies: true), directed);
            var wins = Winner(packets);
            if (note is not null && wins is not null)
            {
                yield return $"takes effect for {wins}: {note}";
            }
            else if (note is null && wins is null && !HasUnclearPorts(rule) && !Array.Exists(before, old => JsonNode.DeepEquals(old, rule)) && packets.Exists(packet => worlds.Exists(world => Applies(Of(world.Rules), packet, inbound, world.IsBroad))))
            {
                yield return $"{name} never takes effect, without a note";
            }
            else if (note is not null && !HasUnclearPorts(rule))
            {
                var ipv6 = Winner(Packets(Ends(all, inbound, onlyNamedFamilies: false), directed));
                if (note.Contains("IPv6", StringComparison.Ordinal) != (ipv6 is not null))
                {
                    yield return $"IPv6 packet {ipv6}: {note}";
                }
            }

            Rule Of(Rule[] rules) => Array.Find(rules, candidate => candidate.Name == name)!;

            Packet? Winner(List<Packet> packets) => packets.Find(packet => worlds.Exists(world => Array.Find(world.Rules, candidate => Applies(candidate, packet, inbound, world.IsBroad)) is { } first && first.Name == name));
        }
    }

    /// <summary>The documentation does not say what a rule means that names ports for a protocol without ports.</summary>
    private static bool HasUnclearPorts(JsonObject rule)
        => !PortProtocols.Contains(rule["protocol"]!.GetValue<string>().ToUpperInvariant()) && PortAttributes.Any(name => rule[name] is not null && rule[name]!.ToJsonString() != "\"*\"");

    private static List<Packet> Packets((List<Host> Own, List<Host> Other) ends, JsonObject[] rules)
    {
        var ports = rules.SelectMany(rule => PortAttributes.SelectMany(name => rule[name] is JsonArray list ? list.Select(item => item!.GetValue<string>()) : [rule[name]?.GetValue<string>() ?? "*"]))
            .SelectMany(range => range.Split('-')).Where(port => port != "*").Select(port => int.Parse(port, System.Globalization.CultureInfo.InvariantCulture))
            .SelectMany(port => new[] { port - 1, port, port + 1 }).Append(60000).Where(port => port is >= 1 and <= 65535).Distinct().ToList();
        return (from own in ends.Own
                from other in ends.Other
                where own.IsIpv6 == other.IsIpv6
                from protocol in Protocols
                from port in protocol is "TCP" or "UDP" ? ports : [0]
                from sourcePort in SourcePorts
                select new Packet(protocol, port, sourcePort, own, other)).ToList();
    }

    private static (List<Host> Own, List<Host> Other) Ends(JsonObject[] rules, bool inbound, bool onlyNamedFamilies)
    {
        var (ownNames, otherNames) = (Named(rules, inbound ? "destination" : "source"), Named(rules, inbound ? "source" : "destination"));
        var hasIpv6 = !onlyNamedFamilies || ownNames.Concat(otherNames).Any(name => name.Contains("::", StringComparison.Ordinal));
        return (Find(ownNames, true), Find(otherNames, false));

        List<Host> Find(List<string> names, bool isOwn) => Hosts("all addresses", names, isOwn).Where(host => hasIpv6 || !host.IsIpv6).ToList();
    }
}
