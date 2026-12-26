using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Traffic;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The popovers of a traffic matrix: the rule that decides before and after the change, and why a result is not certain.
/// Results with the same text share a popover.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="context">The report context.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Explains the traffic model with the shared popovers (docs/features/171-html-output/).")]
internal sealed class TrafficPopovers(HtmlReportContext context)
{
    /// <summary>The most values or rules that a sentence names.</summary>
    private const int Named = 5;

    /// <summary>
    /// Returns the ID of the popover for a result.
    /// </summary>
    /// <param name="traffic">The direction.</param>
    /// <param name="cell">The result.</param>
    /// <param name="own">The addresses behind the group.</param>
    /// <param name="other">The addresses at the other end.</param>
    /// <param name="kind">The protocol and the ports.</param>
    /// <returns>The ID.</returns>
    internal string IdOf(TrafficDirection traffic, TrafficCell cell, Slice own, Slice other, TrafficKind kind)
    {
        var before = cell.Before is null ? [] : Explain(cell.Before);
        var after = cell.After is null ? [] : Explain(cell.After);
        var isSame = TextPopovers.Text(before) == TextPopovers.Text(after);
        var lines = new CompactList<NoteText>();
        if (before.Count > 0 && !isSame)
        {
            lines.Add(new NoteText().Text("Before:"));
            lines.AddRange(before);
        }

        if (after.Count > 0)
        {
            if (lines.Count > 0)
            {
                lines.Add(new NoteText().Text("After:"));
            }

            lines.AddRange(after);
        }

        return context.TextPopovers.IdOf("tm", "Deciding rule", lines);

        CompactList<NoteText> Explain(Verdict verdict) => ExplainSide(verdict, kind.Protocol == "ICMP" && Slice.FamilyOf(own, other) != IpFamily.V4 && traffic.HasIpv6, rule => WriteReasons(rule, verdict, traffic, own, other, kind));
    }

    /// <summary>
    /// Explains the result on one side of the change.
    /// </summary>
    /// <param name="verdict">The result.</param>
    /// <param name="isIcmpv6">Whether the traffic can be ICMPv6.</param>
    /// <param name="reasons">Returns why a rule may or may not apply.</param>
    /// <returns>The lines.</returns>
    private static CompactList<NoteText> ExplainSide(Verdict verdict, bool isIcmpv6, Func<RuleState, string> reasons)
    {
        var lines = new CompactList<NoteText>();
        foreach (var rule in verdict.Maybe)
        {
            if (lines.Count == Named)
            {
                lines.Add(new NoteText().Text($"{HtmlWriterExtensions.Number(verdict.Maybe.Count - Named)} more rules may apply."));
                break;
            }

            var line = new NoteText();
            WriteRule(line, rule);
            lines.Add(line.Text($". This rule may apply{(verdict.Allowed is null ? string.Empty : ", with the same result")}: {reasons(rule)}."));
        }

        if (isIcmpv6 && verdict.Allowed is null)
        {
            lines.Add(new NoteText().Text("The documentation of Azure does not say how security groups treat ICMPv6."));
        }

        var last = new NoteText().Text(verdict.Maybe.Count > 0 ? "Otherwise: " : string.Empty);
        WriteRule(last, verdict.Rule);
        lines.Add(last.Text(verdict.Rule.Allows is null ? $". Its access is {Gap(verdict.Rule, "access")}." : "."));
        return lines;
    }

    /// <summary>
    /// Returns why an attribute of a rule cannot be read.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The reason.</returns>
    private static string Gap(RuleState rule, string attribute)
        => RemarksView.Reasons(rule.Node![attribute].Gap is var gap and not StateGap.None ? gap : StateGap.Unexpected);

    /// <summary>
    /// Writes what a rule says.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="rule">The rule.</param>
    private static void WriteRule(NoteText line, RuleState rule)
    {
        line.Text($"Rule {rule.Number} ").Code(rule.Name).Text(rule.Allows switch { true => " allows ", false => " denies ", null => " allows or denies " });
        if (rule.Node is not { } node)
        {
            line.Text("this traffic. It is a default rule of Azure");
            return;
        }

        line.Text(rule.Protocol == RuleState.AnyProtocol ? "all protocols" : rule.Protocol ?? node["protocol"].Shown("an unknown protocol"));
        WriteValues(line, " from ", "source_address_prefix", "source_application_security_group_ids");
        if (!rule.HasAllSourcePorts)
        {
            WriteValues(line, " port ", "source_port_range");
        }

        WriteValues(line, " to ", "destination_address_prefix", "destination_application_security_group_ids");
        WriteValues(line, " port ", "destination_port_range");

        void WriteValues(NoteText text, string word, string attribute, string? groups = null)
        {
            var nodes = RuleState.Values(node, attribute);
            nodes.AddRange(groups is null || node.Gap != StateGap.None ? [] : node[groups].Filled());
            var values = nodes.ConvertAll(value => value.Shown("(not understood)").StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase) ? value.Text!.Split('/')[^1] : value.Shown("(not understood)"));
            text.Text(word).Code(values.Count == 0 ? "(not in the plan)" : string.Join(", ", values.Take(Named)));
            text.Text(values.Count > Named ? $" and {HtmlWriterExtensions.Number(values.Count - Named)} more" : string.Empty);
        }
    }

    /// <summary>
    /// Says why the plan does not prove that a rule applies.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="verdict">The result.</param>
    /// <param name="traffic">The direction.</param>
    /// <param name="own">The addresses behind the group.</param>
    /// <param name="other">The addresses at the other end.</param>
    /// <param name="kind">The protocol and the ports.</param>
    /// <returns>The reasons.</returns>
    private static string WriteReasons(RuleState rule, Verdict verdict, TrafficDirection traffic, Slice own, Slice other, TrafficKind kind)
    {
        var reasons = new List<string>();
        Add(rule.MayApply, "the plan does not say whether it belongs to this security group");
        AddGap(rule.Priority is null, "priority");
        AddGap(rule.IsInbound is null, "direction");
        AddGap(rule.Allows is null, "access");
        AddGap(rule.Protocol is null, "protocol");
        Add(rule.Priority == verdict.Rule.Priority, "it has the same priority as the next one");
        Add(!rule.HasAllSourcePorts, "it applies only to some source ports");
        if (rule.Ports.Of(kind, rule.Protocol) == Fit.Part)
        {
            reasons.Add(rule.Ports.Gaps == StateGap.None ? $"it names ports, which {kind.Protocol} does not have" : $"some of its ports are {RemarksView.Reasons(rule.Ports.Gaps)}");
        }

        var packets = Slice.FamilyOf(own, other) ?? IpFamily.Any;
        AddAddresses(own, rule.End(traffic.IsInbound, own: true));
        AddAddresses(other, rule.End(traffic.IsInbound, own: false));
        return string.Join("; ", reasons);

        void Add(bool applies, string reason)
        {
            if (applies)
            {
                reasons.Add(reason);
            }
        }

        void AddGap(bool applies, string attribute)
        {
            if (applies)
            {
                reasons.Add($"its {attribute} is {Gap(rule, attribute)}");
            }
        }

        void AddAddresses(Slice slice, CompactList<Peer> peers)
        {
            if (slice.Of(peers, packets) == Fit.Part)
            {
                Add(true, Reason(slice, peers.Find(peer => slice.Of(peer, packets) == Fit.Part)!));
            }
        }
    }

    /// <summary>
    /// Says why the plan does not prove that addresses belong to a value of a rule.
    /// </summary>
    /// <param name="slice">The addresses.</param>
    /// <param name="peer">The value.</param>
    /// <returns>The reason.</returns>
    private static string Reason(Slice slice, Peer peer)
    {
        if (peer.Gap != StateGap.None)
        {
            return $"{(peer.Kind == PeerKind.Group ? "an application security group" : "one of its addresses")} is {RemarksView.Reasons(peer.Gap)}";
        }

        // The addresses of a tag and the members of a group are not in the plan, on whichever side they are.
        var named = peer.Kind is PeerKind.Tag or PeerKind.Group ? peer : slice.Peer;
        return named.Kind switch
        {
            PeerKind.Tag => $"the plan does not list the addresses of the service tag {named.Text}",
            PeerKind.Group => $"the plan does not list the members of the application security group {named.Text}",
            _ when peer.Kind == PeerKind.Range => $"{peer.Text} may not include IPv6 addresses",
            _ => $"the plan does not say which of these addresses belong to {peer.Text}",
        };
    }
}
