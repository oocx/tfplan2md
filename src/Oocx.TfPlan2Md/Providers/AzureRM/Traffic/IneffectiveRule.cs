using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// Finds out whether a rule never takes effect, because earlier rules cover all its traffic.
/// </summary>
/// <remarks>
/// Like the matrix, this is about IPv4 unless a rule names IPv6 addresses.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, review notes).
/// </remarks>
internal static class IneffectiveRule
{
    /// <summary>
    /// Explains why a rule never takes effect.
    /// </summary>
    /// <param name="traffic">The direction of the rule.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The text of the note, or <c>null</c> if some traffic may reach the rule.</returns>
    internal static IReadOnlyList<DisplayPart>? Explain(TrafficDirection traffic, RuleState rule)
    {
        var earlier = Covering(traffic, rule, out var isIpv4);
        return earlier.Count == 0 ? null : Write(rule, earlier, isIpv4);
    }

    /// <summary>
    /// Finds the earlier rules that apply to all traffic of a rule.
    /// </summary>
    /// <param name="traffic">The direction of the rule.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="isIpv4">
    /// Whether that is certain only for IPv4. A service tag or <c>*</c> has IPv6 addresses too, but a range of IPv4 addresses has
    /// none, and the documentation does not say whether <c>0.0.0.0/0</c> has.
    /// </param>
    /// <returns>The earlier rules, or none if some traffic may reach the rule.</returns>
    private static CompactList<EarlierRule> Covering(TrafficDirection traffic, RuleState rule, out bool isIpv4)
    {
        isIpv4 = false;
        var kinds = traffic.Kinds.FindAll(kind => rule.Of(kind) != Fit.None);
        var rules = traffic.After!.FindAll(other => other.IsPlaced && other.Priority < rule.Priority && kinds.Exists(kind => other.Of(kind) != Fit.None));
        var coverage = new Coverage(traffic, rule, kinds, rules);
        if (coverage.FindWhole())
        {
            return coverage.Used;
        }

        // Most rules have traffic of their own, which the first addresses already show.
        var owns = Parts(traffic.Own, own: true);
        var others = Parts(traffic.Other, own: false);
        if (rules.Count == 0 || owns.Count == 0 || others.Count == 0 || coverage.IsReached([[owns[0]]], [[others[0]]], null))
        {
            return [];
        }

        CompactList<RuleState> all = [.. rules, rule];
        var targets = traffic.Join(owns, own: true, all);
        var sources = traffic.Join(others, own: false, all);
        var isTooLarge = (long)targets.Count * sources.Count * kinds.Count * rules.Count > TrafficNotes.MostWork;
        traffic.IsTooLarge |= isTooLarge;
        if (isTooLarge || coverage.IsReached(targets, sources, null))
        {
            return [];
        }

        CompactList<EarlierRule> forIpv4 = [.. coverage.Used];
        isIpv4 = !traffic.HasIpv6 && coverage.IsReached(Named(owns, own: true), Named(others, own: false), IpFamily.V6);
        return isIpv4 ? forIpv4 : coverage.Used;

        // A part with addresses of both kinds fits at least as well as with one kind.
        CompactList<Slice> Parts(CompactList<Slice> slices, bool own) => slices.FindAll(slice => slice.Of(rule.End(traffic.IsInbound, own), slice.Family) != Fit.None);

        // Without a rule that names IPv6 addresses, all parts but the ranges stand for these too. The ones that are alike for IPv4
        // may differ for IPv6, so they are not joined.
        CompactList<CompactList<Slice>> Named(CompactList<Slice> slices, bool own)
        {
            var parts = traffic.Join(slices.FindAll(slice => slice.Family == IpFamily.Any), own, all);
            slices.FindAll(slice => slice.Family != IpFamily.Any && slice.Kind != SliceKind.Range).ForEach(slice => parts.Add([slice]));
            return parts;
        }
    }

    /// <summary>
    /// Writes the note about a rule that never takes effect.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="earlier">The earlier rules that apply to all its traffic.</param>
    /// <param name="isIpv4">Whether that is certain only for IPv4.</param>
    /// <returns>The text.</returns>
    private static IReadOnlyList<DisplayPart> Write(RuleState rule, CompactList<EarlierRule> earlier, bool isIpv4)
    {
        var note = new NoteText().Text($"Rule {rule.Number} ").Code(rule.Name).Text(rule.IsInbound == true ? " (inbound)" : " (outbound)")
            .Text(isIpv4 ? " never takes effect for IPv4" : " never takes effect")
            .Text(earlier.Count == 1 ? ", because an earlier rule covers all its traffic: " : ", because earlier rules together cover all its traffic: ");
        earlier.ForEach(other => Opening.AddRule(note, other.Rule));
        return note.End(isIpv4 ? ". The plan does not show whether it takes effect for IPv6." : ".")!;
    }

    /// <summary>
    /// Finds out which traffic of a rule the rules before it cover.
    /// </summary>
    /// <param name="traffic">The direction of the rule.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="kinds">Its protocols and ports.</param>
    /// <param name="rules">The rules before it.</param>
    private sealed class Coverage(TrafficDirection traffic, RuleState rule, CompactList<TrafficKind> kinds, CompactList<RuleState> rules)
    {
        /// <summary>The rules before it.</summary>
        private readonly CompactList<EarlierRule> _earlier = [];

        /// <summary>Gets the rules that cover the traffic that was checked.</summary>
        internal CompactList<EarlierRule> Used { get; } = [];

        /// <summary>
        /// Prepares the rules and looks for a single one that certainly applies to all traffic, also for IPv6.
        /// </summary>
        /// <returns><c>true</c> if there is one.</returns>
        internal bool FindWhole()
        {
            rules.ForEach(other => _earlier.Add(new EarlierRule(other, rule, traffic)));
            if (_earlier.Find(other => other.HasAll) is not { } whole)
            {
                return false;
            }

            Used.Add(whole);
            return true;
        }

        /// <summary>
        /// Tells whether some traffic may reach the rule.
        /// </summary>
        /// <param name="owns">The addresses behind the group, in parts that are alike.</param>
        /// <param name="others">The addresses at the other end, in parts that are alike.</param>
        /// <param name="family">The kind of the addresses, or <c>null</c> for the one that the matrix is about.</param>
        /// <returns><c>true</c> if some traffic may.</returns>
        internal bool IsReached(CompactList<CompactList<Slice>> owns, CompactList<CompactList<Slice>> others, IpFamily? family)
            => owns.Exists(own => others.Exists(other => (family ?? traffic.FamilyOf(own[0], other[0])) is { } packets && kinds.Exists(kind => IsReached(own[0], other[0], kind, packets))));

        /// <summary>
        /// Tells whether some traffic of one cell of the matrix may reach the rule.
        /// </summary>
        /// <param name="own">The addresses behind the group.</param>
        /// <param name="other">The addresses at the other end.</param>
        /// <param name="kind">The protocol and the ports.</param>
        /// <param name="packets">The kind of the addresses.</param>
        /// <returns><c>true</c> if some traffic may.</returns>
        private bool IsReached(Slice own, Slice other, TrafficKind kind, IpFamily packets)
        {
            // The fewer rules explain it the better, so the ones that were found are tried first.
            if (traffic.Of(rule, own, other, kind, packets) == Fit.None || Covers(Used) is not null)
            {
                return false;
            }

            if (Covers(_earlier) is not { } cover)
            {
                return true;
            }

            Used.Add(cover);
            return false;

            EarlierRule? Covers(CompactList<EarlierRule> candidates) => candidates.Find(candidate => candidate.Covers(own, other, kind, packets));
        }
    }

    /// <summary>
    /// A rule that comes before another one, with what it certainly has in common with it.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="later">The other rule.</param>
    /// <param name="traffic">The direction of both.</param>
    private sealed class EarlierRule(RuleState rule, RuleState later, TrafficDirection traffic)
    {
        /// <summary>Whether it has all ports of the other rule.</summary>
        private readonly bool _hasPorts = rule.IncludesPorts(later);

        /// <summary>Whether it has all addresses of the other rule behind the security group.</summary>
        private readonly bool _hasOwn = rule.IncludesEnd(later, traffic.IsInbound, own: true);

        /// <summary>Whether it has all addresses of the other rule at the other end.</summary>
        private readonly bool _hasOther = rule.IncludesEnd(later, traffic.IsInbound, own: false);

        /// <summary>Gets the rule.</summary>
        internal RuleState Rule { get; } = rule;

        /// <summary>Gets a value indicating whether it applies to all traffic of the other rule, also for IPv6.</summary>
        internal bool HasAll => _hasPorts && _hasOwn && _hasOther;

        /// <summary>
        /// Tells whether it applies to the traffic of the other rule in one cell of the matrix.
        /// </summary>
        /// <param name="own">The addresses behind the group.</param>
        /// <param name="other">The addresses at the other end.</param>
        /// <param name="kind">The protocol and the ports.</param>
        /// <param name="packets">The kind of the addresses.</param>
        /// <returns><c>true</c> if that is certain.</returns>
        internal bool Covers(Slice own, Slice other, TrafficKind kind, IpFamily packets)
            => (_hasPorts || Rule.Of(kind) == Fit.Full)
                && (_hasOwn || own.Of(Rule.End(traffic.IsInbound, own: true), packets) == Fit.Full)
                && (_hasOther || other.Of(Rule.End(traffic.IsInbound, own: false), packets) == Fit.Full);
    }
}
