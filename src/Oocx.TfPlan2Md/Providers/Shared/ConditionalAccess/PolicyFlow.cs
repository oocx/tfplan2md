using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// A Conditional Access policy with both sides of its change.
/// </summary>
/// <param name="resource">The resource.</param>
/// <param name="before">The policy before the change, or <c>null</c> for a new one.</param>
/// <param name="after">The policy after the change, or <c>null</c> for a destroyed one.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins both sides of a policy with the configuration (docs/features/171-html-output/).")]
internal sealed class PolicyFlow(ResourceChangeModel resource, PolicySide? before, PolicySide? after)
{
    /// <summary>Gets the resource.</summary>
    internal ResourceChangeModel Resource { get; } = resource;

    /// <summary>Gets the policy before the change, or <c>null</c> for a new one.</summary>
    internal PolicySide? Before { get; } = before;

    /// <summary>Gets the policy after the change, or <c>null</c> for a destroyed one.</summary>
    internal PolicySide? After { get; } = after;

    /// <summary>The attribute of <c>msgraph_resource</c> with the policy.</summary>
    private const string Body = "body";

    /// <summary>Gets the grant controls.</summary>
    internal PolicyItems Controls => Join(side => side.Controls);

    /// <summary>Gets the session controls.</summary>
    internal PolicyItems Session => Join(side => side.Session);

    /// <summary>Gets the state.</summary>
    internal PolicyItems State => Join(side => side.State);

    /// <summary>Gets the state that counts: after the change, or before a policy is destroyed; <c>null</c> if it cannot be read.</summary>
    internal string? CurrentState => StateOf(After ?? Before);

    /// <summary>
    /// Reads a policy.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="isGraph">Whether the resource has the names of Microsoft Graph, below <c>body</c>.</param>
    /// <returns>The policy.</returns>
    internal static PolicyFlow Read(ResourceChangeModel change, bool isGraph)
    {
        return new PolicyFlow(change, Side(before: true), Side(before: false));

        PolicySide? Side(bool before)
        {
            var state = StateNode.Of(change, before);
            var policy = isGraph ? state?[Body].Decoded() : state;
            return policy is null ? null : new PolicySide(policy, isGraph);
        }
    }

    /// <summary>
    /// Returns the state of the policy on one side.
    /// </summary>
    /// <param name="side">The side, or <c>null</c>.</param>
    /// <returns>The state, or <c>null</c> if it cannot be read.</returns>
    internal static string? StateOf(PolicySide? side) => side?.State is [{ Gap: StateGap.None, Value: var value }] ? value : null;

    /// <summary>
    /// Returns the settings of a step.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="isExclusion">Whether to return the exclusions.</param>
    /// <param name="onlyPeople">Whether to return only settings that name users, groups, roles and guests.</param>
    /// <returns>The items of each setting.</returns>
    internal List<PolicyItems> Conditions(PolicyStep step, bool isExclusion, bool onlyPeople = false)
    {
        var conditions = new List<PolicyItems>();
        for (var index = 0; index < PolicySetting.All.Count; index++)
        {
            var setting = PolicySetting.All[index];
            var position = index;
            if (setting.Step == step && setting.IsExclusion == isExclusion && (setting.IsAboutPeople || !onlyPeople))
            {
                conditions.Add(Join(side => side.Conditions[position]));
            }
        }

        return conditions;
    }

    /// <summary>
    /// Returns the settings that the flow does not show.
    /// </summary>
    /// <returns>Their paths.</returns>
    internal IReadOnlyList<string> More() => [.. (Before?.More ?? []).Union(After?.More ?? [], StringComparer.Ordinal)];

    /// <summary>
    /// Names the resources that will give the values known only after apply. In a list, the values have no order that
    /// matters, so each of them gets one of the resources.
    /// </summary>
    /// <param name="items">The items of a setting.</param>
    /// <param name="sources">Finds the resources.</param>
    /// <returns>The items; unchanged when the numbers of values and resources differ.</returns>
    internal PolicyItems WithSources(PolicyItems items, UnknownSources sources)
    {
        var unknown = items.After.FindAll(item => item.Gap == StateGap.Unknown && item.IsElement);
        if (unknown.Count == 0)
        {
            return items;
        }

        var found = sources.Of(Resource, string.Join('[', unknown[0].Path.Split('[')[..^1]));
        if (found.Count != unknown.Count)
        {
            return items;
        }

        var named = items.After.ConvertAll(item => unknown.IndexOf(item) is >= 0 and var index ? item with { Source = found[index].Address } : item);
        return new PolicyItems(items.Before, named, items.HasBothSides);
    }

    /// <summary>
    /// Joins a part of both sides.
    /// </summary>
    /// <param name="part">Selects the part.</param>
    /// <returns>The items.</returns>
    private PolicyItems Join(Func<PolicySide, List<PolicyItem>> part)
        => new(Before is null ? [] : part(Before), After is null ? [] : part(After), Before is not null && After is not null);
}
