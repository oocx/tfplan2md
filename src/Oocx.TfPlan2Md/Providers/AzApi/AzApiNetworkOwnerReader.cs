using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzApi;

/// <summary>
/// Reads the virtual networks and subnets of the azapi provider.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3).
/// </summary>
internal sealed class AzApiNetworkOwnerReader : INetworkOwnerReader
{
    private const string Properties = "properties";

    /// <inheritdoc/>
    public OwnedNetworks? Read(string resourceType, StateNode state)
    {
        if (resourceType != "azapi_resource" || state["type"].Text is not { } type)
        {
            return null;
        }

        var owners = new OwnedNetworks();
        var (name, id) = (state["name"], state["id"]);
        var body = state["body"].Decoded();

        // A data source has no body. What it reads is in the output, if the configuration exports it.
        var properties = (body.IsEmpty ? state["output"].Decoded() : body)[Properties];
        switch (type.Split('@')[0].ToUpperInvariant())
        {
            case "MICROSOFT.NETWORK/VIRTUALNETWORKS":
                owners.AddNetwork(NetworkResourceIds.VirtualNetwork, name, parent: null, id, properties["addressSpace"]["addressPrefixes"]);
                owners.Check(properties["subnets"]);
                foreach (var subnet in properties["subnets"].Filled())
                {
                    owners.AddNetwork(NetworkResourceIds.Subnet, subnet["name"], name.Text, subnet["id"], Ranges(subnet[Properties]), isInline: true);
                }

                return owners;
            case "MICROSOFT.NETWORK/VIRTUALNETWORKS/SUBNETS":
                owners.AddNetwork(NetworkResourceIds.Subnet, name, state["parent_id"].Text?.Split('/')[^1], id, Ranges(properties));
                return owners;
            default:
                return null;
        }
    }

    private static StateNode Ranges(StateNode properties)
        => properties["addressPrefixes"] is { IsEmpty: false } list ? list : properties["addressPrefix"];
}
