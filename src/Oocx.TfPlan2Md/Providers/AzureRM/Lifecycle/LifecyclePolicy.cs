using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// A rule with both sides of its change.
/// </summary>
/// <param name="before">The rule before the change, or <c>null</c> for a new one.</param>
/// <param name="after">The rule after the change, or <c>null</c> for a removed one.</param>
/// <param name="isCertain">Whether it is certain that a rule on one side only is new or removed.</param>
internal sealed class LifecycleRule(LifecycleSide? before, LifecycleSide? after, bool isCertain = true)
{
    /// <summary>Gets the rule before the change, or <c>null</c> for a new one.</summary>
    internal LifecycleSide? Before { get; } = before;

    /// <summary>Gets the rule after the change, or <c>null</c> for a removed one.</summary>
    internal LifecycleSide? After { get; } = after;

    /// <summary>Gets a value indicating whether it is certain that a rule on one side only is new or removed.</summary>
    internal bool IsCertain { get; } = isCertain;

    /// <summary>Gets the name, or a placeholder if it cannot be read.</summary>
    internal string Name => (After ?? Before)!.Name ?? "(unreadable name)";
}

/// <summary>
/// The rules of a storage management policy that the plan changes.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
/// <param name="resource">The resource.</param>
/// <param name="rules">The rules that are new, changed or removed.</param>
/// <param name="otherRules">The number of rules without a visible change.</param>
internal sealed class LifecyclePolicy(ResourceChangeModel resource, IReadOnlyList<LifecycleRule> rules, int otherRules)
{
    /// <summary>Gets the resource.</summary>
    internal ResourceChangeModel Resource { get; } = resource;

    /// <summary>Gets the rules that are new, changed or removed.</summary>
    internal IReadOnlyList<LifecycleRule> Rules { get; } = rules;

    /// <summary>Gets the number of rules without a visible change.</summary>
    internal int OtherRules { get; } = otherRules;

    /// <summary>
    /// Reads a policy.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The policy, or <c>null</c> for another resource and for one without a changed rule.</returns>
    internal static LifecyclePolicy? Read(ResourceChangeModel change)
    {
        if (!string.Equals(change.Type, "azurerm_storage_management_policy", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var before = ReadRules(change, before: true);
        var after = ReadRules(change, before: false);
        var isOneSided = StateNode.Of(change, before: true) is null || StateNode.Of(change, before: false) is null;
        var isCertain = isOneSided || (before.TrueForAll(HasName) && after.TrueForAll(HasName));
        var pairs = Pairs(before, after);
        var changed = new List<LifecycleRule>();
        var others = 0;
        for (var index = 0; index < after.Count; index++)
        {
            if (StateNode.LookTheSame(pairs[index], after[index]))
            {
                others++;
            }
            else
            {
                changed.Add(new LifecycleRule(Side(pairs[index]), Side(after[index]), isCertain));
            }
        }

        before.ForEach(removed => changed.Add(new LifecycleRule(Side(removed), null, isCertain)));
        return changed.Count == 0 ? null : new LifecyclePolicy(change, changed, others);

        static LifecycleSide? Side(StateNode? rule) => rule is null ? null : new LifecycleSide(rule);
    }

    /// <summary>
    /// Finds the rules that belong together: by name, else as a renamed rule when exactly one rule on each side has the
    /// same filters.
    /// </summary>
    /// <param name="before">The rules before the change; the ones with a pair are taken out.</param>
    /// <param name="after">The rules after the change.</param>
    /// <returns>For each rule after the change, the one before it, or <c>null</c>.</returns>
    private static List<StateNode?> Pairs(List<StateNode> before, List<StateNode> after)
    {
        var pairs = after.ConvertAll(rule => Take(before, old => HasName(old) && old["name"].Text == rule["name"].Text));
        for (var index = 0; index < after.Count; index++)
        {
            var rule = after[index];
            if (IsNew(index) && after.Where((other, position) => IsNew(position) && SameFilters(other, rule)).Count() == 1)
            {
                pairs[index] = Take(before, old => HasName(old) && SameFilters(old, rule));
            }
        }

        return pairs;

        bool IsNew(int index) => pairs[index] is null && HasName(after[index]);
    }

    /// <summary>
    /// Tells whether the name of a rule can be read.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns><c>true</c> if it can.</returns>
    private static bool HasName(StateNode rule) => rule["name"].Text is not null;

    /// <summary>
    /// Reads the rules on one side.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="before">Whether to read the side before the change.</param>
    /// <returns>The rules.</returns>
    private static List<StateNode> ReadRules(ResourceChangeModel change, bool before)
        => StateNode.Of(change, before)?["rule"].Filled() ?? [];

    /// <summary>
    /// Compares the filters of two rules. Filters that cannot be read completely do not show that two rules are the same.
    /// </summary>
    /// <param name="left">One rule.</param>
    /// <param name="right">The other rule.</param>
    /// <returns><c>true</c> if they are certainly the same.</returns>
    private static bool SameFilters(StateNode left, StateNode right)
        => left["filters"].IsReadable() && right["filters"].IsReadable() && StateNode.LookTheSame(left["filters"], right["filters"]);

    /// <summary>
    /// Takes the only matching rule out of a list.
    /// </summary>
    /// <param name="rules">The rules.</param>
    /// <param name="matches">The condition.</param>
    /// <returns>The rule, or <c>null</c> if there is none or more than one.</returns>
    private static StateNode? Take(List<StateNode> rules, Predicate<StateNode> matches)
    {
        if (rules.FindAll(matches) is not [var only])
        {
            return null;
        }

        rules.Remove(only);
        return only;
    }
}
