using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// Finds management ports that a plan opens to the Internet, and rules that never take effect.
/// </summary>
/// <remarks>
/// A note needs a certain result, so a value that the plan does not show never leads to one.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, review notes).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the traffic model with the notes of the report (docs/features/171-html-output/).")]
internal static class TrafficNotes
{
    /// <summary>The ports for remote access: SSH, Remote Desktop and Windows Remote Management.</summary>
    private static readonly int[] ManagementPorts = [22, 3389, 5985, 5986];

    /// <summary>The most comparisons of a rule with some traffic for one port or one rule. They take about a second.</summary>
    private const int MostWork = 20_000_000;

    /// <summary>
    /// Finds the notes of a security group.
    /// </summary>
    /// <param name="group">The security group.</param>
    /// <param name="card">The resource whose card gets the notes.</param>
    /// <returns>The notes.</returns>
    internal static IEnumerable<ReviewNote> Find(SecurityGroup group, ResourceChangeModel card)
    {
        if (group.After is null)
        {
            yield break;
        }

        foreach (var note in Opened(group.Inbound))
        {
            yield return new ReviewNote(card, note);
        }

        foreach (var changed in group.Rules.FindAll(rule => rule is { IsChanged: true, After.IsPlaced: true }))
        {
            var rule = changed.After!;
            if (Covering(rule.IsInbound == true ? group.Inbound : group.Outbound, rule) is { } earlier)
            {
                yield return new ReviewNote(card, Ineffective(rule, earlier));
            }
        }
    }

    /// <summary>
    /// Writes the notes about management ports that the plan opens.
    /// </summary>
    /// <param name="traffic">The inbound traffic.</param>
    /// <returns>The texts.</returns>
    private static IEnumerable<IReadOnlyList<DisplayPart>> Opened(TrafficDirection traffic)
    {
        var others = traffic.Other.FindAll(other => other.HasPublic);
        var toAll = new Opening();
        var toSome = new Opening();
        foreach (var port in ManagementPorts)
        {
            // The other rules do not change what happens at this port, so more addresses are alike.
            CompactList<TrafficKind> kinds = [KindOf(traffic, "TCP", port), KindOf(traffic, "UDP", port)];
            var before = traffic.Before?.FindAll(IsAtPort);
            var after = traffic.After!.FindAll(IsAtPort);
            if (!after.Exists(rule => rule is { Allows: true, Node: not null }))
            {
                continue;
            }

            CompactList<RuleState> rules = [.. before ?? [], .. after];
            var targets = traffic.Join(traffic.Own, own: true, rules);
            var sources = traffic.Join(others, own: false, rules);
            if ((long)targets.Count * sources.Count * rules.Count > MostWork)
            {
                traffic.IsTooLarge = true;
            }
            else if (!Find(sources.FindAll(source => source[0].Kind == SliceKind.Internet), toAll))
            {
                Find(sources, toSome);
            }

            bool IsAtPort(RuleState rule) => kinds.Exists(kind => rule.Of(kind) != Fit.None);

            bool Find(CompactList<CompactList<Slice>> from, Opening opening)
            {
                var found = false;
                foreach (var source in from)
                {
                    foreach (var target in targets)
                    {
                        if (Change(kind => new TrafficCell(before is null ? null : traffic.Decide(before, target[0], source[0], kind), traffic.Decide(after, target[0], source[0], kind)), kinds) is { } change)
                        {
                            found = true;
                            opening.Add(port, source, change);
                        }
                    }
                }

                return found;
            }
        }

        return new[] { toAll.Note(null), toSome.Note(toSome.Sources) }.OfType<IReadOnlyList<DisplayPart>>();
    }

    /// <summary>
    /// Finds the part of the ports that contains a port.
    /// </summary>
    /// <param name="traffic">The inbound traffic.</param>
    /// <param name="protocol">The protocol.</param>
    /// <param name="port">The port.</param>
    /// <returns>The part.</returns>
    private static TrafficKind KindOf(TrafficDirection traffic, string protocol, int port)
        => traffic.Kinds.Find(kind => kind.Protocol == protocol && kind.Low <= port && kind.High >= port) ?? traffic.Kinds.Find(kind => kind.Protocol == protocol && kind.IsRest)!;

    /// <summary>
    /// Finds out whether the plan opens a port.
    /// </summary>
    /// <param name="decide">Finds the results for a protocol.</param>
    /// <param name="kinds">The protocols with the port.</param>
    /// <returns>The results if the port is open after the change and was not certainly open before; otherwise <c>null</c>.</returns>
    private static TrafficCell? Change(Func<TrafficKind, TrafficCell> decide, CompactList<TrafficKind> kinds)
    {
        TrafficCell? opened = null;
        foreach (var kind in kinds)
        {
            var results = decide(kind);
            if (results.Before?.Allowed == true)
            {
                return null;
            }

            opened ??= results.After?.Allowed == true ? results : null;
        }

        return opened;
    }

    /// <summary>
    /// Finds the earlier rules that apply to all traffic of a rule.
    /// </summary>
    /// <param name="traffic">The direction of the rule.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The earlier rules, or <c>null</c> if some traffic may reach the rule.</returns>
    private static CompactList<RuleState>? Covering(TrafficDirection traffic, RuleState rule)
    {
        var kinds = traffic.Kinds.FindAll(kind => rule.Of(kind) != Fit.None);
        var earlier = traffic.After!.FindAll(other => other.IsPlaced && other.Priority < rule.Priority && kinds.Exists(kind => other.Of(kind) != Fit.None));
        var owns = Parts(traffic.Own, own: true);
        var others = Parts(traffic.Other, own: false);
        var used = new CompactList<RuleState>();

        // Most rules have traffic of their own, which the first addresses already show.
        if (earlier.Count == 0 || owns.Count == 0 || others.Count == 0 || !IsCovered(owns[0], others[0]))
        {
            return null;
        }

        CompactList<RuleState> all = [.. earlier, rule];
        var targets = traffic.Join(owns, own: true, all);
        var sources = traffic.Join(others, own: false, all);
        if ((long)targets.Count * sources.Count * kinds.Count * earlier.Count > MostWork)
        {
            traffic.IsTooLarge = true;
            return null;
        }

        var isReached = targets.Exists(own => sources.Exists(source => !IsCovered(own[0], source[0])));
        return isReached || used.Count == 0 ? null : used;

        // A part with addresses of both kinds fits at least as well as with one kind.
        CompactList<Slice> Parts(CompactList<Slice> slices, bool own) => slices.FindAll(slice => slice.Of(rule.End(traffic.IsInbound, own), slice.Family) != Fit.None);

        bool IsCovered(Slice own, Slice source)
        {
            var packets = Slice.FamilyOf(own, source);
            foreach (var kind in kinds.FindAll(kind => packets is not null && traffic.Of(rule, own, source, kind, packets.Value) != Fit.None))
            {
                // The fewer rules explain it the better, so the ones that were found are tried first.
                if ((Covers(used) ?? Covers(earlier)) is not { } cover)
                {
                    return false;
                }

                if (!used.Contains(cover))
                {
                    used.Add(cover);
                }

                RuleState? Covers(CompactList<RuleState> rules) => rules.Find(other => traffic.Of(other, own, source, kind, packets!.Value) == Fit.Full);
            }

            return true;
        }
    }

    /// <summary>
    /// Writes the note about a rule that never takes effect.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="earlier">The earlier rules that apply to all its traffic.</param>
    /// <returns>The text.</returns>
    private static IReadOnlyList<DisplayPart> Ineffective(RuleState rule, CompactList<RuleState> earlier)
    {
        var note = new NoteText().Text($"Rule {rule.Number} ").Code(rule.Name).Text(rule.IsInbound == true ? " (inbound)" : " (outbound)")
            .Text(earlier.Count == 1 ? " never takes effect, because an earlier rule covers all its traffic: " : " never takes effect, because earlier rules together cover all its traffic: ");
        Opening.AddRules(note, earlier);
        return note.End(".")!;
    }
}
