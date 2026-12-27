using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// A simple, separate check of a traffic matrix: it reads the matrices from the finished report, makes single packets for
/// each cell from its headers, and sends each packet through the rules one by one. It uses no code of the view.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, success criteria).
/// </summary>
/// <remarks>
/// What a plan cannot show is tried in every way: whether a private address belongs to the virtual network, which service
/// tags have an address, which application security groups a member is in, and every value of an unknown attribute.
/// </remarks>
internal static class PacketCheck
{
    private const string Probe = "168.63.129.16";
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Known = new(StringComparer.Ordinal);

    // The same few addresses and ranges are compared millions of times, so each result is kept.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Address, string Range), bool> Inside = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Public = new(StringComparer.Ordinal);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int First, int Last)> PortRanges = new(StringComparer.Ordinal);
    private static readonly string[] Protocols = ["TCP", "UDP", "ICMP", "ESP", "AH"];

    /// <summary>Addresses that stand for all others: public and private ones, inside and outside the ranges of the tests.</summary>
    private static readonly string[] Addresses =
    [
        "203.0.113.5", "203.0.113.200", "198.51.100.10", "9.9.9.9", "150.1.1.1", "10.0.0.4", "10.0.1.7", "10.0.1.200", "10.200.0.1", "172.16.5.5", "192.168.7.7", "100.64.0.9", Probe,
        "2001:db8:1::5", "2600::1", "2a00::1", "fd00:1::5", "fd99::1",
    ];

    private static readonly (string Address, int Length)[] NotPublic = [("10.0.0.0", 8), ("172.16.0.0", 12), ("192.168.0.0", 16), ("100.64.0.0", 10), (Probe, 32), ("fc00::", 7)];

    /// <summary>One packet: the protocol, the ports and what is true for both ends.</summary>
    internal sealed record Packet(string Protocol, int Port, int SourcePort, Host Own, Host Other);

    /// <summary>A rule with one value for each attribute that the plan does not show.</summary>
    internal sealed record Rule(string Name, int Order, bool Allows, string Protocol, List<string> SourcePorts, List<string> Ports, List<string> Sources, List<string> Destinations)
    {
        internal static Rule Of(JsonObject rule) => new(
            Text(rule, "name"),
            Priority(rule),
            Text(rule, "access") == "Allow",
            Text(rule, "protocol").ToUpperInvariant(),
            Values(rule, "source_port_range", "source_port_ranges"),
            Values(rule, "destination_port_range", "destination_port_ranges"),
            Ends(rule, "source"),
            Ends(rule, "destination"));
    }

    /// <summary>One end of a packet.</summary>
    internal sealed record Host(string Address, bool InNetwork, string[] Tags, string[] Groups)
    {
        internal bool IsIpv6 => Address.Contains(':', StringComparison.Ordinal);
    }

    /// <summary>The result of a cell on one side, and whether it says "Not certain".</summary>
    internal static List<string> Errors(string card, JsonObject[] before, JsonObject[] after)
    {
        var errors = new List<string>();
        foreach (var matrix in card.Split("<div class=\"traffic-matrix\">").Skip(1))
        {
            var caption = Plain(Between(matrix, "<caption>", "</caption>"));
            var inbound = caption.StartsWith("Inbound", StringComparison.Ordinal);
            var own = caption.Contains(" to ", StringComparison.Ordinal) || caption.Contains(" from ", StringComparison.Ordinal) ? Regex.Replace(caption, "^\\w+ traffic (?:to|from) ", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1.5)) : "all addresses";
            var columns = Regex.Matches(Between(matrix, "<thead>", "</thead>"), "<th scope=\"col\">(.*?)</th>", RegexOptions.None, TimeSpan.FromSeconds(1.5)).Skip(1).Select(match => Plain(match.Groups[1].Value)).ToList();
            var rules = before.Concat(after).Where(rule => IsDirection(rule, inbound)).ToArray();
            var kinds = columns.Select((_, index) => Kinds(columns, index, rules).ToList()).ToList();
            var worldsBefore = Worlds(before.Where(rule => IsDirection(rule, inbound)).ToArray()).ToList();
            var worldsAfter = Worlds(after.Where(rule => IsDirection(rule, inbound)).ToArray()).ToList();
            foreach (var row in Between(matrix, "<tbody>", "</tbody>").Split("<tr>").Skip(1))
            {
                var name = Plain(Between(row, "<th scope=\"row\">", "</th>"));
                var cells = row.Split("<td").Skip(1).SelectMany(cell => Enumerable.Repeat(Plain(cell), Columns(cell))).ToList();
                if (cells.Count != columns.Count)
                {
                    errors.Add($"{caption}: {name} has {cells.Count} cells for {columns.Count} columns");
                    continue;
                }

                var ends = Pairs(own, name, rules, inbound).ToList();
                for (var index = 0; index < columns.Count; index++)
                {
                    var packets = ends.SelectMany(end => kinds[index].Select(kind => new Packet(kind.Protocol, kind.Port, kind.SourcePort, end.Own, end.Other))).ToList();
                    var sides = Regex.Matches(cells[index], "Allowed|Blocked|Not certain", RegexOptions.None, TimeSpan.FromSeconds(1.5)).Select(match => match.Value).ToList();
                    var where = $"{caption} | {name} | {columns[index]}: {cells[index]}";
                    if (packets.Count == 0 || sides.Count is 0 or > 2)
                    {
                        errors.Add($"{where}: {packets.Count} packets, {sides.Count} results");
                        continue;
                    }

                    Check(where + " (before)", sides[0], packets, worldsBefore, inbound, errors);
                    Check(where + " (after)", sides[^1], packets, worldsAfter, inbound, errors);
                }
            }
        }

        return errors;
    }

    /// <summary>Sends packets through the rules of one side and compares the results with that of the cell.</summary>
    private static void Check(string where, string shown, List<Packet> packets, List<(Rule[] Rules, bool IsBroad)> worlds, bool inbound, List<string> errors)
    {
        var results = new HashSet<bool>();
        var isPartial = false;
        foreach (var world in worlds)
        {
            foreach (var packet in packets)
            {
                results.Add(Send(packet, world.Rules, inbound, world.IsBroad));
            }
        }

        if (shown == "Not certain")
        {
            // Allowed for the listed reasons only: some rule applies to a part of the packets, or in some worlds.
            isPartial = results.Count > 1 || packets.Exists(packet => packet is { Protocol: "ICMP", Own.IsIpv6: true }) || HasPartialRule(packets, worlds, inbound);
            if (!isPartial)
            {
                errors.Add($"{where}: certain, always {(results.Single() ? "Allowed" : "Blocked")}");
            }
        }
        else if (results.Count > 1 || results.Single() != (shown == "Allowed"))
        {
            errors.Add($"{where}: wrong, found {string.Join(" and ", results.Select(result => result ? "Allowed" : "Blocked"))}");
        }
    }

    /// <summary>Tells whether a rule before the first one for all packets applies to some of them, or only in some worlds.</summary>
    private static bool HasPartialRule(List<Packet> packets, List<(Rule[] Rules, bool IsBroad)> worlds, bool inbound)
    {
        if (worlds.Exists(world => world.Rules.Select(rule => packets.Count(packet => Applies(rule, packet, inbound, world.IsBroad))).TakeWhile(hits => hits < packets.Count).Any(hits => hits > 0)))
        {
            return true;
        }

        return worlds.Count > 1 && worlds.Select(world => string.Join(';', world.Rules.Select(rule => packets.TrueForAll(packet => Applies(rule, packet, inbound, world.IsBroad))))).Distinct(StringComparer.Ordinal).Count() > 1;
    }

    /// <summary>Finds the result for a packet: that of the first rule that applies, with the default rules of Azure at the end.</summary>
    internal static bool Send(Packet packet, Rule[] rules, bool inbound, bool isBroad)
    {
        if (Array.Find(rules, rule => Applies(rule, packet, inbound, isBroad)) is { } first)
        {
            return first.Allows;
        }

        // The own end is always in the network.
        return packet.Other.InNetwork || (inbound ? packet.Other.Address == Probe : IsPublic(packet.Other));
    }

    internal static bool Applies(Rule rule, Packet packet, bool inbound, bool isBroad)
    {
        if (rule.Protocol != "*" && rule.Protocol != packet.Protocol)
        {
            return false;
        }

        var (source, destination) = inbound ? (packet.Other, packet.Own) : (packet.Own, packet.Other);
        return HasPort(rule.Ports, rule.Protocol, packet, packet.Port, isBroad)
            && HasPort(rule.SourcePorts, packet.Port == 0 ? packet.Protocol : rule.Protocol, packet, packet.SourcePort, isBroad)
            && Has(rule.Sources, source, isBroad) && Has(rule.Destinations, destination, isBroad);
    }

    private static bool HasPort(List<string> ranges, string protocol, Packet packet, int port, bool isBroad)
    {
        if (ranges.Contains("*"))
        {
            return true;
        }

        // Only a rule for all protocols that names some ports is certainly not about traffic without ports.
        return packet.Port > 0 ? ranges.Exists(range => IsInPorts(range, port)) : isBroad && (protocol != "*" || ranges.Contains("0-65535"));
    }

    private static bool IsInPorts(string range, int port)
    {
        var (first, last) = PortRanges.GetOrAdd(range, text => (Number(text.Split('-')[0]), Number(text.Split('-')[^1])));
        return first <= port && last >= port;
    }

    private static int Number(string text) => int.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static List<string> Ends(JsonObject rule, string end)
        => [.. Values(rule, end + "_address_prefix", end + "_address_prefixes"), .. Values(rule, end + "_application_security_group_ids").Select(id => "asg:" + id.Split('/')[^1])];

    private static bool Has(List<string> values, Host host, bool isBroad) => values.Exists(value => value switch
    {
        "*" => true,
        "0.0.0.0/0" => !host.IsIpv6 || isBroad,
        "VirtualNetwork" => host.InNetwork,
        "Internet" or "internet" => IsPublic(host),
        "AzureLoadBalancer" => host.Address == Probe,
        _ when value.StartsWith("asg:", StringComparison.Ordinal) => host.Groups.Contains(value[4..]),
        _ when char.IsAsciiLetter(value[0]) && !value.Contains(':', StringComparison.Ordinal) => host.Tags.Contains(value) || host.Tags.Any(tag => tag.StartsWith(value + ".", StringComparison.Ordinal)),
        _ => IsIn(host.Address, value),
    });

    internal static bool IsPublic(Host host) => !host.InNetwork && Public.GetOrAdd(host.Address, address => !NotPublic.Any(range => IsIn(address, range.Address + "/" + range.Length)));

    /// <summary>Tells whether an address is in a range, bit by bit.</summary>
    internal static bool IsIn(string address, string range) => Inside.GetOrAdd((address, range), pair => Compare(pair.Address, pair.Range));

    private static bool Compare(string address, string range)
    {
        var parts = range.Split('/');
        var (left, right) = (Bytes(address), Bytes(parts[0]));
        var length = parts.Length == 1 ? right.Length * 8 : int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
        return left.Length == right.Length && Enumerable.Range(0, length).All(bit => ((left[bit / 8] ^ right[bit / 8]) >> (7 - (bit % 8)) & 1) == 0);
    }

    private static byte[] Bytes(string address) => Known.GetOrAdd(address, text => IPAddress.Parse(text).GetAddressBytes());

    /// <summary>Makes the two ends of the packets that a row of a matrix is about.</summary>
    private static IEnumerable<(Host Own, Host Other)> Pairs(string own, string row, JsonObject[] rules, bool inbound)
    {
        // Hosts that the same values name are alike. Without an IPv6 address in the rules, the matrix is about IPv4.
        var (ownNames, otherNames) = (Named(rules, inbound ? "destination" : "source"), Named(rules, inbound ? "source" : "destination"));
        var hasIpv6 = ownNames.Concat(otherNames).Any(name => name.Contains("::", StringComparison.Ordinal));
        var owns = Different(Hosts(own, ownNames, isOwn: true), ownNames, hasIpv6);
        return Different(Hosts(row, otherNames, isOwn: false), otherNames, hasIpv6).SelectMany(other => owns.Where(host => host.IsIpv6 == other.IsIpv6).Select(host => (host, other)));
    }

    private static List<Host> Different(IEnumerable<Host> hosts, List<string> names, bool hasIpv6)
        => hosts.Where(host => hasIpv6 || !host.IsIpv6)
            .DistinctBy(host => string.Concat(names.Select(name => Has([name], host, false) ? '1' : '0')) + host.InNetwork + host.IsIpv6 + IsPublic(host) + (host.Address == Probe), StringComparer.Ordinal).ToList();

    internal static List<string> Named(JsonObject[] rules, string end)
        => rules.SelectMany(rule => Ends(rule, end)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Makes the hosts that a header names.</summary>
    internal static IEnumerable<Host> Hosts(string header, List<string> named, bool isOwn)
    {
        var ranges = named.Where(name => name is not "*" and not "0.0.0.0/0" and not "::/0" && (char.IsAsciiDigit(name[0]) || name.Contains("::", StringComparison.Ordinal))).ToList();
        var tags = isOwn ? [] : named.Where(name => char.IsAsciiLetter(name[0]) && !name.Contains(':', StringComparison.Ordinal) && name.ToUpperInvariant() is not ("INTERNET" or "VIRTUALNETWORK" or "AZURELOADBALANCER")).ToList();
        var groups = named.Where(name => name.StartsWith("asg:", StringComparison.OrdinalIgnoreCase)).Select(name => name[4..]).ToList();

        // Two addresses that the same ranges contain are alike, so one of them is enough.
        var candidates = Addresses.DistinctBy(address => string.Join(',', ranges.Select(range => IsIn(address, range))) + IsPublic(new Host(address, false, [], [])) + address.Contains(':', StringComparison.Ordinal) + (address == Probe), StringComparer.Ordinal)
            .SelectMany(address => All(address, tags, groups, isOwn)).ToList();
        foreach (var item in header.Split(", "))
        {
            var name = item.Split(" (")[0];
            var family = item.Contains("(IPv6)", StringComparison.Ordinal);
            foreach (var host in candidates.Where(IsMatch))
            {
                yield return host;
            }

            bool IsMatch(Host host)
            {
                var isNamed = ranges.Exists(range => IsIn(host.Address, range));
                return name switch
                {
                    "all addresses" => true,
                    "all other addresses" => !isNamed && host.Groups.Length == 0,
                    "Internet" => IsPublic(host) && host.IsIpv6 == family && !isNamed && host.Tags.Length == 0,
                    "VirtualNetwork" => host.InNetwork && host.IsIpv6 == family && !isNamed && host.Groups.Length == 0 && host.Address != Probe,
                    "AzureLoadBalancer" => host.Address == Probe,
                    _ when char.IsAsciiDigit(name[0]) || name.Contains("::", StringComparison.Ordinal) => IsIn(host.Address, name) && !ranges.Exists(range => Length(range) > Length(name) && IsIn(host.Address, range)) && !(host.Address == Probe && name != Probe),
                    _ => (host.Tags.Contains(name, StringComparer.OrdinalIgnoreCase) && !host.Tags.Any(tag => tag.StartsWith(name + ".", StringComparison.OrdinalIgnoreCase)) && host.Address != Probe) || host.Groups.Contains(name, StringComparer.OrdinalIgnoreCase),
                };
            }
        }
    }

    private static int Length(string range)
    {
        var whole = range.Contains(':', StringComparison.Ordinal) ? "128" : "32";
        return int.Parse(range.Contains('/', StringComparison.Ordinal) ? range.Split('/')[1] : whole, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Makes every host with an address that the plan does not rule out.</summary>
    private static IEnumerable<Host> All(string address, List<string> tags, List<string> groups, bool isOwn)
    {
        var isPublic = IsPublic(new Host(address, false, [], []));
        if (isOwn)
        {
            // Behind the group, any address is one of the network. The address of the probes belongs to the host.
            return address == Probe ? [] : Subsets(groups).Select(members => new Host(address, true, [], members));
        }

        if (isPublic)
        {
            return Subsets(tags).Select(having => new Host(address, false, having, []));
        }

        var outside = new Host(address, false, [], []);
        return address == Probe ? Subsets(tags).SelectMany(having => new[] { outside with { Tags = having }, outside with { Tags = having, InNetwork = true } }) : Subsets(groups).Select(members => new Host(address, true, [], members)).Append(outside);
    }

    private static IEnumerable<string[]> Subsets(List<string> items)
        => Enumerable.Range(0, 1 << items.Count).Select(mask => items.Where((_, index) => (mask >> index & 1) == 1).ToArray());

    /// <summary>Makes the protocols and ports that a column names.</summary>
    private static IEnumerable<(string Protocol, int Port, int SourcePort)> Kinds(List<string> columns, int index, JsonObject[] rules)
    {
        var edges = rules.SelectMany(rule => Values(rule, "destination_port_range", "destination_port_ranges")).Where(range => range != "*")
            .SelectMany(range => new[] { Number(range.Split('-')[0]) - 1, Number(range.Split('-')[0]), Number(range.Split('-')[^1]), Number(range.Split('-')[^1]) + 1 })
            .Append(60000).Where(port => port is >= 1 and <= 65535).Distinct().ToList();

        // Two ports that the same ranges contain are alike too.
        edges = edges.DistinctBy(port => string.Join(',', rules.SelectMany(rule => Values(rule, "destination_port_range", "destination_port_ranges")).Select(range => range != "*" && IsInPorts(range, port))), StringComparer.Ordinal).ToList();
        var hasSourcePorts = rules.Any(rule => rule["unknown"] is not null || Values(rule, "source_port_range", "source_port_ranges").Exists(range => range != "*"));
        foreach (var protocol in Protocols)
        {
            foreach (var port in protocol is "TCP" or "UDP" ? edges : [0])
            {
                var isNamed = columns.FindIndex(column => Names(column, protocol, port));
                if (isNamed == index || (isNamed < 0 && IsRest(columns[index], protocol)))
                {
                    yield return (protocol, port, 50000);
                    if (hasSourcePorts)
                    {
                        yield return (protocol, port, 1000);
                    }
                }
            }
        }
    }

    private static bool IsRest(string column, string protocol)
        => column is "All traffic" or "All other traffic" || Items(column).Any(item => item.Protocol == protocol && item.Ports is "all ports" or "all other ports" && item.Protocol == protocol);

    private static bool Names(string column, string protocol, int port)
        => column is not ("All traffic" or "All other traffic") && Items(column).Any(item => item.Protocol == protocol && (item.Ports.Length == 0
            || (!item.Ports.StartsWith("all ", StringComparison.Ordinal) && item.Ports.Split(", ").Any(range => IsInPorts(range.Replace('–', '-'), port)))));

    /// <summary>Reads a column header: "22 (TCP, SSH)", "53 (TCP, UDP, DNS)" or "TCP 22, 80; UDP all other ports; ICMP".</summary>
    private static IEnumerable<(string Protocol, string Ports)> Items(string column)
    {
        var small = Regex.Match(column, "^(.*) \\((.*)\\)$", RegexOptions.None, TimeSpan.FromSeconds(1.5));
        return small.Success && small.Groups[2].Value.Split(", ").Any(word => word is "TCP" or "UDP")
            ? small.Groups[2].Value.Split(", ").Where(word => word is "TCP" or "UDP").Select(protocol => (protocol, small.Groups[1].Value))
            : column.Split("; ").Select(item => (item.Split(' ')[0], item.Contains(' ', StringComparison.Ordinal) ? item[(item.IndexOf(' ', StringComparison.Ordinal) + 1)..] : string.Empty));
    }

    /// <summary>
    /// Makes every way to fill in what the plan does not show: the values of unknown attributes, the order of rules with the
    /// same priority, and what the documentation leaves open: whether <c>0.0.0.0/0</c> has IPv6 addresses, and whether a rule
    /// that names ports applies to a protocol without ports.
    /// </summary>
    internal static IEnumerable<(Rule[] Rules, bool IsBroad)> Worlds(JsonObject[] rules)
    {
        List<JsonObject[]> worlds = [rules];
        for (var index = 0; index < rules.Length; index++)
        {
            if (rules[index]["unknown"]?.GetValue<string>() is not { } attribute)
            {
                continue;
            }

            JsonNode[] values = attribute switch
            {
                "priority" => [1, 64000],
                "access" => ["Allow", "Deny"],
                "protocol" => ["*", "Tcp", "Udp", "Icmp", "Esp", "Ah"],
                "destination_port_range" or "source_port_range" => ["*", "2"],
                _ => ["*", "192.0.2.77"],
            };
            var position = index;
            worlds = worlds.SelectMany(world => values.Select(value =>
            {
                var copy = world.ToArray();
                copy[position] = (JsonObject)copy[position].DeepClone();
                copy[position][attribute] = value.DeepClone();
                return copy;
            })).ToList();
        }

        var hasSame = rules.GroupBy(Priority).Any(group => group.Count() > 1);
        return worlds.SelectMany(world => hasSame ? Orders(world) : [world])
            .Select(world => world.OrderBy(Priority).Select(Rule.Of).ToArray()).SelectMany(world => new[] { (world, false), (world, true) });
    }

    /// <summary>Orders rules with the same priority in different ways, so that each one is the first once.</summary>
    private static IEnumerable<JsonObject[]> Orders(JsonObject[] rules)
        => Enumerable.Range(0, rules.Length).Select(first => rules.Skip(first).Concat(rules.Take(first)).ToArray()).SelectMany(order => new[] { order, order.Reverse().ToArray() });

    internal static bool IsDirection(JsonObject rule, bool inbound) => Text(rule, "direction") == (inbound ? "Inbound" : "Outbound");

    private static int Priority(JsonObject rule) => rule["priority"]!.GetValue<int>();

    private static string Text(JsonObject rule, string attribute) => rule[attribute]?.GetValue<string>() ?? string.Empty;

    private static List<string> Values(JsonObject rule, params string[] attributes)
        => attributes.SelectMany(attribute => rule[attribute] switch
        {
            JsonArray list => list.Select(item => item!.GetValue<string>()),
            JsonValue value => [value.GetValue<string>()],
            _ => [],
        }).Where(value => value.Length > 0).ToList();

    private static string Between(string text, string start, string end)
    {
        var from = text.IndexOf(start, StringComparison.Ordinal) + start.Length;
        return text[from..text.IndexOf(end, from, StringComparison.Ordinal)];
    }

    /// <summary>Returns the number of columns that a cell stands for.</summary>
    private static int Columns(string cell)
        => cell.StartsWith(" colspan=\"", StringComparison.Ordinal) ? int.Parse(cell.Split('"')[1], System.Globalization.CultureInfo.InvariantCulture) : 1;

    private static string Plain(string markup)
    {
        var text = Regex.Replace(markup, "<small>(.*?)</small>", " ($1)", RegexOptions.None, TimeSpan.FromSeconds(1.5));
        return WebUtility.HtmlDecode(Regex.Replace(text, "^[^<>]*>|<[^>]*>", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1.5))).Trim();
    }
}
