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
    internal const int MostWork = 20_000_000;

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
            if (IneffectiveRule.Explain(rule.IsInbound == true ? group.Inbound : group.Outbound, rule) is { } text)
            {
                yield return new ReviewNote(card, text);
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
        var openings = new CompactList<Opening>();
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
                continue;
            }

            kinds.ForEach(kind => Opening.Find(openings, port, kind.Protocol, sources, source =>
            {
                var changes = new CompactList<TrafficCell>();
                targets.ForEach(target => changes.AddRange(Change(kinds, kind, checkedKind => new TrafficCell(
                    before is null ? null : traffic.Decide(before, target[0], source[0], checkedKind),
                    traffic.Decide(after, target[0], source[0], checkedKind)))));
                return changes;
            }));

            bool IsAtPort(RuleState rule) => kinds.Exists(kind => rule.Of(kind) != Fit.None);
        }

        foreach (var opening in openings)
        {
            yield return opening.Note();
        }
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
    /// Finds out whether the plan opens a port for a protocol. SSH and Windows Remote Management use only TCP, and Remote Desktop
    /// needs TCP to begin a session. So a port that is opened for TCP matters, whatever was possible with UDP. If TCP can use the
    /// port anyway, or could do so before, opening it for UDP too gives nobody new access.
    /// </summary>
    /// <param name="kinds">The port with TCP and with UDP.</param>
    /// <param name="kind">The one of them to check.</param>
    /// <param name="decide">Finds the results for a protocol.</param>
    /// <returns>The results if the port is open after the change and was not certainly open before; otherwise nothing.</returns>
    private static CompactList<TrafficCell> Change(CompactList<TrafficKind> kinds, TrafficKind kind, Func<TrafficKind, TrafficCell> decide)
    {
        var results = decide(kind);
        var isOpened = results.After?.Allowed == true && results.Before?.Allowed != true;
        return isOpened && (kind == kinds[0] || decide(kinds[0]) is not ({ Before.Allowed: true } or { After.Allowed: true })) ? [results] : [];
    }
}
