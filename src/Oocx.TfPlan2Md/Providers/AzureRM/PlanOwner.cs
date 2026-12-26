using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM;

/// <summary>
/// A resource of the plan that other resources belong to: a virtual network or a network security group.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 5 and 6).
/// </remarks>
/// <param name="resource">The resource.</param>
internal abstract class PlanOwner(ResourceChangeModel resource)
{
    /// <summary>Gets the resource.</summary>
    internal ResourceChangeModel Resource { get; } = resource;

    /// <summary>Gets the state before the change, or <c>null</c> for a new resource.</summary>
    internal StateNode? Before { get; } = StateNode.Of(resource, before: true);

    /// <summary>Gets the state after the change, or <c>null</c> for a destroyed resource.</summary>
    internal StateNode? After { get; } = StateNode.Of(resource, before: false);

    /// <summary>Gets the name; the address in the plan if it cannot be read.</summary>
    internal string Name => (After ?? Before)?["name"].Text ?? Resource.Address;

    /// <summary>Gets the names, in the form of <see cref="NameOf"/>, of the children with a resource of their own.</summary>
    internal HashSet<string> SeparateChildren { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the child resources of which the plan does not prove the owner after the change.</summary>
    internal List<ResourceChangeModel> PossibleChildren { get; } = [];

    /// <summary>Gets the child resources of which the plan does not prove the owner before the change.</summary>
    internal List<ResourceChangeModel> PossibleOldChildren { get; } = [];

    /// <summary>
    /// Returns the child resources of which the plan does not prove the owner on one side of the change or on both.
    /// </summary>
    /// <returns>The child resources, each once.</returns>
    internal List<ResourceChangeModel> AllPossibleChildren() => PossibleOldChildren.Union(PossibleChildren).ToList();

    /// <summary>
    /// Returns the name of a resource for the reader.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <returns>The name; the address in the plan if it cannot be read.</returns>
    internal static string NameIn(ResourceChangeModel resource)
        => (StateNode.Of(resource, before: false) ?? StateNode.Of(resource, before: true))?["name"].Text ?? resource.Address;

    /// <summary>
    /// Returns the name of a child in a form that can be compared: Azure ignores upper and lower case.
    /// </summary>
    /// <param name="child">The child, or <c>null</c>.</param>
    /// <returns>The name; empty if it cannot be read.</returns>
    internal static string NameOf(StateNode? child) => child?["name"].Text?.ToUpperInvariant() ?? string.Empty;

    /// <summary>
    /// Returns the children inside the resource. The provider also lists children there that have a resource of their own;
    /// that resource says more, for example that the child is destroyed.
    /// </summary>
    /// <param name="state">The state of the owner, or <c>null</c>.</param>
    /// <param name="attribute">The attribute with the children.</param>
    /// <returns>The children without a resource of their own.</returns>
    internal List<StateNode> Inline(StateNode? state, string attribute)
        => state is null ? [] : state[attribute].Filled().FindAll(child => NameOf(child) is not { Length: > 0 } name || !SeparateChildren.Contains(name));

    /// <summary>
    /// Pairs the children inside the resource on both sides of the change by their names.
    /// </summary>
    /// <param name="before">The children before the change.</param>
    /// <param name="after">The children after the change. The paired ones are removed from it.</param>
    /// <param name="add">Gets each child with its state on both sides.</param>
    internal static void Pair(List<StateNode> before, List<StateNode> after, Action<StateNode?, StateNode?> add)
    {
        foreach (var old in before)
        {
            var name = NameOf(old);
            var index = name.Length == 0 ? -1 : after.FindIndex(candidate => NameOf(candidate) == name);
            add(old, index < 0 ? null : after[index]);
            if (index >= 0)
            {
                after.RemoveAt(index);
            }
        }

        after.ForEach(added => add(null, added));
    }

    /// <summary>
    /// Returns the managed resources of a plan without the deposed objects.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The resources, also unchanged ones.</returns>
    internal static List<ResourceChangeModel> Managed(ReportModel model)
        => model.PlanResources.Where(resource => string.IsNullOrWhiteSpace(resource.Deposed) && !resource.ModuleRelativeAddress.StartsWith("data.", StringComparison.Ordinal)).ToList();

    /// <summary>
    /// Returns the resources of a type.
    /// </summary>
    /// <param name="resources">The resources.</param>
    /// <param name="type">The type.</param>
    /// <returns>The matching resources.</returns>
    internal static IEnumerable<ResourceChangeModel> OfType(IEnumerable<ResourceChangeModel> resources, string type)
        => resources.Where(resource => string.Equals(resource.Type, type, StringComparison.OrdinalIgnoreCase));
}
