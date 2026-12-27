using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// Reads the networks and addresses that resources of the azurerm provider own.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3).
/// </summary>
internal sealed class AzureRMNetworkOwnerReader : INetworkOwnerReader
{
    private const string PrivateAddress = "private_ip_address";
    private const string PrivateAddresses = "private_ip_addresses";
    private const string AddressPrefixes = "address_prefixes";

    /// <inheritdoc/>
    public OwnedNetworks? Read(string resourceType, StateNode state)
    {
        var owners = new OwnedNetworks();
        var (name, id) = (state["name"], state["id"]);
        switch (resourceType)
        {
            case "azurerm_virtual_network":
                owners.AddNetwork(NetworkResourceIds.VirtualNetwork, name, parent: null, id, state[VirtualNetwork.AddressSpace]);
                owners.Check(state["subnet"]);
                foreach (var subnet in state["subnet"].Filled())
                {
                    owners.AddNetwork(NetworkResourceIds.Subnet, subnet["name"], name.Text, subnet["id"], Ranges(subnet), isInline: true);
                }

                return owners;
            case "azurerm_subnet":
                owners.AddNetwork(NetworkResourceIds.Subnet, name, state["virtual_network_name"].Text, id, Ranges(state));
                return owners;
            case "azurerm_network_interface":
                owners.Add("Network Interface", name, id, Of(state["ip_configuration"], PrivateAddress), [state["virtual_machine_id"]]);
                return owners;
            case "azurerm_private_endpoint":
                var connections = state["private_service_connection"];
                owners.Add("Private Endpoint", name, id, Of(connections, PrivateAddress).Concat(Of(state["ip_configuration"], PrivateAddress)).ToList(), Of(connections, "private_connection_resource_id"));
                return owners;
            case "azurerm_public_ip":
                owners.Add("Public IP Address", name, id, [state["ip_address"]]);
                return owners;
            case "azurerm_public_ip_prefix":
                owners.Add("Public IP Prefix", name, id, [state["ip_prefix"]]);
                return owners;
            case "azurerm_lb":
                owners.Add("Load Balancer", name, id, Of(state["frontend_ip_configuration"], PrivateAddress).Append(state[PrivateAddresses]).ToList());
                return owners;
            case "azurerm_firewall":
                owners.Add("Azure Firewall", name, id, Of(state["ip_configuration"], PrivateAddress).Concat(Of(state["management_ip_configuration"], PrivateAddress)).ToList());
                return owners;
            case "azurerm_local_network_gateway":
                owners.Add("Local Network Gateway", name, id, [state["gateway_address"], state[VirtualNetwork.AddressSpace]]);
                return owners;
            default:
                return null;
        }
    }

    private static StateNode Ranges(StateNode subnet)
        => subnet[AddressPrefixes] is { IsEmpty: false } list ? list : subnet["address_prefix"];

    private static List<StateNode> Of(StateNode blocks, string attribute) => blocks.Filled().ConvertAll(block => block[attribute]);
}
