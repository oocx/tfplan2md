using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The results for the traffic of some addresses behind a security group: one row per address at the other end, one column
/// per protocol and port.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="own">The addresses behind the group.</param>
/// <param name="rows">The addresses at the other end.</param>
/// <param name="columns">The protocols and ports.</param>
/// <param name="cells">The results, row by row.</param>
internal sealed class TrafficMatrix(CompactList<Slice> own, CompactList<CompactList<Slice>> rows, CompactList<CompactList<TrafficKind>> columns, CompactList<TrafficCell> cells)
{
    /// <summary>The most rows and the most columns.</summary>
    internal const int Lines = 12;

    /// <summary>The most matrices for a direction.</summary>
    internal const int Tables = 6;

    /// <summary>The most joined parts to which no rule applies: one for each family of addresses, and one for both.</summary>
    private const int Families = 3;

    /// <summary>Gets the addresses behind the group.</summary>
    internal CompactList<Slice> Own { get; } = own;

    /// <summary>Gets the addresses at the other end.</summary>
    internal CompactList<CompactList<Slice>> Rows { get; } = rows;

    /// <summary>Gets the protocols and ports.</summary>
    internal CompactList<CompactList<TrafficKind>> Columns { get; } = columns;

    /// <summary>Gets the results, row by row.</summary>
    internal CompactList<TrafficCell> Cells { get; } = cells;

    /// <summary>
    /// Creates the matrices for a direction. Traffic that no rule of the group names is left out: Azure's default rules
    /// decide it.
    /// </summary>
    /// <param name="traffic">The direction.</param>
    /// <returns>The matrices, or <c>null</c> if they need more space than the report gives them.</returns>
    internal static CompactList<TrafficMatrix>? Create(TrafficDirection traffic)
    {
        var inbound = traffic.IsInbound;
        var matrices = new CompactList<TrafficMatrix>();
        var targets = traffic.Join(traffic.Own, own: true, traffic.Named, Tables + Families).FindAll(target => Rules(target).Count > 0);
        if (targets.Count > Tables)
        {
            return null;
        }

        foreach (var target in targets)
        {
            var rules = Rules(target);
            var others = traffic.Other.FindAll(other => !other.IsHidden && Slice.FamilyOf(target[0], other) is not null);
            var hasIpv6 = others.Exists(other => other.Family == IpFamily.V6);
            var lines = traffic.Join(others, own: false, [.. rules, .. RuleState.Defaults(inbound)], Lines);
            var kinds = TrafficDirection.Join(traffic.Kinds.FindAll(kind => rules.Exists(rule => rule.Of(kind) != Fit.None)), (kind, key) =>
            {
                key.Append(hasIpv6 && kind.Protocol == "ICMP" ? "6" : string.Empty);
                rules.ForEach(rule => key.Append((char)('0' + (int)rule.Of(kind))));
            }, Lines);
            if (lines.Count > Lines || kinds.Count > Lines)
            {
                return null;
            }

            if (kinds.Count > 0)
            {
                var results = new CompactList<TrafficCell>();
                lines.ForEach(row => kinds.ForEach(column => results.Add(new TrafficCell(Decide(traffic.Before, row, column), Decide(traffic.After, row, column)))));
                matrices.Add(new TrafficMatrix(target, lines, kinds, results));
            }

            Verdict? Decide(CompactList<RuleState>? side, CompactList<Slice> row, CompactList<TrafficKind> column) => side is null ? null : traffic.Decide(side, target[0], row[0], column[0]);
        }

        return matrices;

        CompactList<RuleState> Rules(CompactList<Slice> target) => traffic.Named.FindAll(rule => target[0].Of(rule.End(inbound, own: true), target[0].Family) != Fit.None);
    }
}

/// <summary>
/// The result for some traffic on both sides of the change.
/// </summary>
/// <param name="before">The result before the change, or <c>null</c> for a new group.</param>
/// <param name="after">The result after the change, or <c>null</c> for a destroyed group.</param>
internal sealed class TrafficCell(Verdict? before, Verdict? after)
{
    /// <summary>Gets the result before the change, or <c>null</c> for a new group.</summary>
    internal Verdict? Before { get; } = before;

    /// <summary>Gets the result after the change, or <c>null</c> for a destroyed group.</summary>
    internal Verdict? After { get; } = after;

    /// <summary>Gets a value indicating whether the result changes.</summary>
    internal bool IsChanged => Before is not null && After is not null && Before.Allowed != After.Allowed;
}
