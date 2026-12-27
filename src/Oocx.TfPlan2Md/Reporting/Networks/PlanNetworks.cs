using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// Finds the names of networks and addresses in the plan.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3).
/// </summary>
/// <param name="readers">The readers of the providers.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Connects the resources of the plan with the readers of the providers.")]
internal sealed class PlanNetworks(IReadOnlyList<INetworkOwnerReader> readers)
{
    private readonly List<(NamedNetwork Network, bool IsInline)> _found = [];

    /// <summary>
    /// Reads all owners of addresses.
    /// </summary>
    /// <param name="resources">Every resource of the plan, also the unchanged ones.</param>
    /// <param name="priorState">The state before the plan, or <c>null</c>. It has the data sources.</param>
    /// <returns>The named networks.</returns>
    internal List<NamedNetwork> Read(IReadOnlyList<ResourceChangeModel> resources, JsonElement? priorState)
    {
        var planned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resource in resources.Where(resource => !string.IsNullOrEmpty(resource.Address)))
        {
            planned.Add(resource.Address);
            if (string.IsNullOrWhiteSpace(resource.Deposed))
            {
                AddChange(resource);
            }
        }

        foreach (var resource in PriorResources.Of(priorState).Where(resource => !planned.Contains(resource.Address)))
        {
            AddUnchanged(resource.Address, Read(resource.Type, resource.State), resource.IsData ? NetworkChange.Read : NetworkChange.None);
        }

        // Azure lists the subnets of a network also in the network. The subnet's own resource knows better what happens to it.
        var separate = _found.Where(item => !item.IsInline).Select(item => Key(item.Network)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return _found.Where(item => !item.IsInline || !separate.Contains(Key(item.Network))).Select(item => item.Network).ToList();
    }

    private static string Key(NamedNetwork network) => network.Range.SortKey + network.FullName;

    private OwnedNetworks? Read(string type, StateNode? state)
        => state is null ? null : readers.Select(reader => reader.Read(type, state)).FirstOrDefault(owners => owners is not null);

    private void AddChange(ResourceChangeModel resource)
    {
        var before = Read(resource.Type, StateNode.Of(resource, before: true));
        var after = Read(resource.Type, StateNode.Of(resource, before: false));
        if (resource.ModuleRelativeAddress.StartsWith("data.", StringComparison.Ordinal))
        {
            AddUnchanged(resource.Address, after ?? before, NetworkChange.Read);
            return;
        }

        var isUntouched = resource.Action is TerraformActions.NoOp or TerraformActions.Forget;
        foreach (var owner in after?.Items ?? [])
        {
            AddRemaining(resource.Address, owner, before, isUntouched || owner.IsInline);
        }

        foreach (var owner in before?.Items ?? [])
        {
            AddOld(resource.Address, owner, after);
        }
    }

    private void AddRemaining(string address, OwnedNetwork owner, OwnedNetworks? before, bool isUntouched)
    {
        var old = Same(before, owner);
        var added = before is { IsIncomplete: true } ? NetworkChange.Unclear : NetworkChange.Added;
        var kept = isUntouched ? NetworkChange.None : NetworkChange.Changed;
        foreach (var range in owner.Ranges)
        {
            Add(address, owner, range, Has(old, range) ? kept : added);
        }
    }

    private void AddOld(string address, OwnedNetwork owner, OwnedNetworks? after)
    {
        var remaining = Same(after, owner);
        var change = remaining is null ? NetworkChange.Removed : NetworkChange.Left;

        // Without the whole new state, nothing says that the owner loses the range.
        change = after is { IsIncomplete: true } ? NetworkChange.Unclear : change;
        foreach (var range in owner.Ranges.Where(range => !Has(remaining, range)))
        {
            Add(address, owner, range, change);
        }
    }

    private void AddUnchanged(string address, OwnedNetworks? owners, NetworkChange change)
    {
        foreach (var owner in owners?.Items ?? [])
        {
            foreach (var range in owner.Ranges)
            {
                Add(address, owner, range, change);
            }
        }
    }

    private void Add(string address, OwnedNetwork owner, AddressRange range, NetworkChange change)
    {
        var network = new NamedNetwork(range, owner.Name)
        {
            ResourceId = owner.ResourceId,
            Resource = owner.Resource,
            Change = change,
            Owner = address,
            OwnName = owner.Name,
            IsNetwork = owner.IsNetwork,
            Related = owner.Related,
        };
        _found.Add((network, owner.IsInline));
    }

    private static OwnedNetwork? Same(OwnedNetworks? owners, OwnedNetwork owner)
        => owners?.Items.Find(other => string.Equals(other.Name, owner.Name, StringComparison.OrdinalIgnoreCase) && other.Resource.Kind == owner.Resource.Kind);

    private static bool Has(OwnedNetwork? owner, AddressRange range) => owner?.Ranges.Any(other => other.SortKey == range.SortKey) == true;
}
