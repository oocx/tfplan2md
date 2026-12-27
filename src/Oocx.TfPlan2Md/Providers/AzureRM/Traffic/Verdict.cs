using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// What the rules of a security group do with some traffic on one side of the change.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="allowed">Whether the traffic is allowed, or <c>null</c> if that is not certain.</param>
/// <param name="rule">The first rule that applies to all of the traffic.</param>
/// <param name="maybe">The rules before it that may apply.</param>
internal sealed class Verdict(bool? allowed, RuleState rule, CompactList<RuleState> maybe)
{
    /// <summary>Gets whether the traffic is allowed, or <c>null</c> if that is not certain.</summary>
    internal bool? Allowed { get; } = allowed;

    /// <summary>Gets the first rule that applies to all of the traffic.</summary>
    internal RuleState Rule { get; } = rule;

    /// <summary>Gets the rules that come before it, or have the same priority, and may apply.</summary>
    internal CompactList<RuleState> Maybe { get; } = maybe;

    /// <summary>
    /// Finds the result: that of the first rule in the order of priority that applies.
    /// </summary>
    /// <param name="rules">The rules in the order of priority, with Azure's default rules.</param>
    /// <param name="fits">How each rule fits to the traffic.</param>
    /// <returns>The result.</returns>
    internal static Verdict Of(CompactList<RuleState> rules, Func<RuleState, Fit> fits)
    {
        RuleState? first = null;
        var others = new CompactList<RuleState>();
        foreach (var next in rules)
        {
            // Azure does not allow two rules with the same priority, so nothing says which of them comes first.
            if (first is not null && next.Order > first.Order)
            {
                break;
            }

            if (first is null && next.Node is null)
            {
                // A rule without a readable priority still comes before the default rules.
                first = others.Find(other => other is { MayApply: false, IsInbound: not null, Priority: null } && fits(other) == Fit.Full);
                if (first is not null)
                {
                    others = others.FindAll(other => other != first);
                    break;
                }
            }

            var fit = fits(next);
            if (fit == Fit.Full && next.IsPlaced && first is null)
            {
                first = next;
            }
            else if (fit != Fit.None)
            {
                others.Add(next);
            }
        }

        // The last default rule applies to everything.
        return new Verdict(others.Exists(other => other.Allows != first!.Allows) ? null : first!.Allows, first!, others);
    }
}
