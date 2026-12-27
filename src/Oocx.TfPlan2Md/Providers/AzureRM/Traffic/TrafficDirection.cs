using System.Text;
using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The rules of a security group for one direction, and the parts of the traffic that they tell apart.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the rules with the addresses and ports they name (docs/features/171-html-output/).")]
internal sealed class TrafficDirection
{
    /// <summary>All kinds of addresses.</summary>
    private static readonly IpFamily[] Families = [IpFamily.Any, IpFamily.V4, IpFamily.V6];

    /// <summary>
    /// Initializes a new instance of the <see cref="TrafficDirection"/> class.
    /// </summary>
    /// <param name="group">The security group.</param>
    /// <param name="inbound">The direction.</param>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    internal TrafficDirection(SecurityGroup group, bool inbound, List<AddressRange> networks)
    {
        IsInbound = inbound;
        var before = Rules(rule => rule.Before);
        var after = Rules(rule => rule.After);
        Named.AddRange(before);
        Named.AddRange(after);
        Before = group.Before is null ? null : Ordered(before);
        After = group.After is null ? null : Ordered(after);
        HasIpv6 = Names(range => range.IsIpv6);
        Own = Slices.Own(Ends(own: true));
        Other = Slices.Other(Ends(own: false), networks, inbound, HasIpv6);
        Kinds = TrafficKind.Split(Named);

        CompactList<RuleState> Rules(Func<SecurityRule, RuleState?> side)
        {
            var rules = new CompactList<RuleState>();
            foreach (var rule in group.Rules)
            {
                if (side(rule) is { } state && (state.IsInbound is null || state.IsInbound == inbound))
                {
                    rules.Add(state);
                }
            }

            return rules;
        }

        CompactList<RuleState> Ordered(CompactList<RuleState> rules)
        {
            var ordered = new CompactList<RuleState>();
            rules.ForEach(rule => ordered.Insert(rule, (left, right) => left.Order - right.Order));
            ordered.AddRange(RuleState.Defaults(inbound));
            return ordered;
        }

        CompactList<Peer> Ends(bool own)
        {
            var ends = new CompactList<Peer>();
            Named.ForEach(rule => ends.AddRange(rule.End(inbound, own)));
            return ends;
        }
    }

    /// <summary>Gets a value indicating whether it is the inbound traffic.</summary>
    internal bool IsInbound { get; }

    /// <summary>Gets the rules before the change in the order of priority, or <c>null</c> for a new group.</summary>
    internal CompactList<RuleState>? Before { get; }

    /// <summary>Gets the rules after the change in the order of priority, or <c>null</c> for a destroyed group.</summary>
    internal CompactList<RuleState>? After { get; }

    /// <summary>Gets the rules on both sides without the default rules.</summary>
    internal CompactList<RuleState> Named { get; } = [];

    /// <summary>Gets the parts of the addresses behind the group.</summary>
    internal CompactList<Slice> Own { get; }

    /// <summary>Gets the parts of the addresses at the other end.</summary>
    internal CompactList<Slice> Other { get; }

    /// <summary>Gets the parts of the protocols and ports.</summary>
    internal CompactList<TrafficKind> Kinds { get; }

    /// <summary>Gets or sets a value indicating whether there are too many rules for looking for review notes.</summary>
    internal bool IsTooLarge { get; set; }

    /// <summary>Gets a value indicating whether a rule names IPv6 addresses. Otherwise, the results are about IPv4.</summary>
    internal bool HasIpv6 { get; }

    /// <summary>
    /// Tells whether a rule names a range that meets a condition.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns><c>true</c> if one does.</returns>
    internal bool Names(Func<AddressRange, bool> condition)
    {
        return Named.Exists(rule => rule.Sources.Exists(IsMatch) || rule.Destinations.Exists(IsMatch));

        bool IsMatch(Peer peer) => peer.Range is { } range && condition(range);
    }

    /// <summary>
    /// Returns the kind of addresses that the results are about. The service tags and the application security groups can have
    /// both kinds, but without a rule that names IPv6 addresses, all results and notes are about IPv4.
    /// </summary>
    /// <param name="own">The addresses behind the group.</param>
    /// <param name="other">The addresses at the other end.</param>
    /// <returns>The kind, or <c>null</c> if there is no such traffic.</returns>
    internal IpFamily? FamilyOf(Slice own, Slice other)
        => Slice.FamilyOf(own, other) is var family && family == IpFamily.Any && !HasIpv6 ? IpFamily.V4 : family;

    /// <summary>
    /// Tells how a rule fits to some traffic.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="own">The addresses behind the group.</param>
    /// <param name="other">The addresses at the other end.</param>
    /// <param name="kind">The protocol and the ports.</param>
    /// <param name="packets">The kind of the addresses of the traffic.</param>
    /// <returns>How it fits.</returns>
    internal Fit Of(RuleState rule, Slice own, Slice other, TrafficKind kind, IpFamily packets)
    {
        var fit = rule.Of(kind);
        fit = fit == Fit.None ? fit : RuleState.Least(fit, own.Of(rule.End(IsInbound, own: true), packets));
        return fit == Fit.None ? fit : RuleState.Least(fit, other.Of(rule.End(IsInbound, own: false), packets));
    }

    /// <summary>
    /// Finds what the rules of one side do with some traffic.
    /// </summary>
    /// <param name="rules">The rules.</param>
    /// <param name="own">The addresses behind the group.</param>
    /// <param name="other">The addresses at the other end.</param>
    /// <param name="kind">The protocol and the ports.</param>
    /// <returns>The result, or <c>null</c> if there is no such traffic.</returns>
    internal Verdict? Decide(CompactList<RuleState> rules, Slice own, Slice other, TrafficKind kind)
    {
        if (FamilyOf(own, other) is not { } packets)
        {
            return null;
        }

        var verdict = Verdict.Of(rules, rule => Of(rule, own, other, kind, packets));

        // The documentation of security groups does not say what they do with ICMPv6.
        return kind.Protocol == "ICMP" && packets == IpFamily.V6 ? new Verdict(null, verdict.Rule, verdict.Maybe) : verdict;
    }

    /// <summary>
    /// Joins the parts of the addresses that all given rules treat alike.
    /// </summary>
    /// <param name="slices">The parts.</param>
    /// <param name="own">Whether they are behind the group.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="most">How many joined parts the caller can use.</param>
    /// <returns>The joined parts, or some of them if there are more than the caller can use.</returns>
    internal CompactList<CompactList<Slice>> Join(CompactList<Slice> slices, bool own, CompactList<RuleState> rules, int most = int.MaxValue)
        => Join(slices, (slice, key) =>
        {
            key.Append((char)('0' + (int)slice.Family));
            foreach (var family in Families)
            {
                if (slice.Family is IpFamily.Any || slice.Family == family)
                {
                    rules.ForEach(rule => key.Append((char)('0' + (int)slice.Of(rule.End(IsInbound, own), family))));
                }
            }
        }, most);

    /// <summary>
    /// Joins parts with the same key.
    /// </summary>
    /// <typeparam name="T">The type of the parts.</typeparam>
    /// <param name="parts">The parts.</param>
    /// <param name="writeKey">Writes the key of a part.</param>
    /// <param name="most">After how many joined parts it ends, plus one.</param>
    /// <returns>The joined parts in the order of the first one of each.</returns>
    internal static CompactList<CompactList<T>> Join<T>(CompactList<T> parts, Action<T, StringBuilder> writeKey, int most)
        where T : class
    {
        var joined = new CompactList<CompactList<T>>();
        var byKey = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var part in parts)
        {
            var key = new StringBuilder();
            writeKey(part, key);
            var text = key.ToString();
            if (!byKey.TryGetValue(text, out var known))
            {
                if (joined.Count > most)
                {
                    break;
                }

                var added = new CompactList<T>();
                joined.Add(added);
                byKey.Add(text, added);
                known = added;
            }

            ((CompactList<T>)known).Add(part);
        }

        return joined;
    }
}
