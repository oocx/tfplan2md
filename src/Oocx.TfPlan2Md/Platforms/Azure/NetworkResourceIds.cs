using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Reads the kind, the names and the subscription from the Azure ID of a resource that has an address.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§2).
/// </summary>
internal static class NetworkResourceIds
{
    /// <summary>The kind of a virtual network.</summary>
    internal const string VirtualNetwork = "Virtual Network";

    /// <summary>The kind of a subnet.</summary>
    internal const string Subnet = "Subnet";

    /// <summary>
    /// Reads an ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="entities">The names of the subscriptions, or <c>null</c>.</param>
    /// <returns>The resource, or <c>null</c> if the text is not the ID of an Azure resource.</returns>
    internal static NetworkResource? Read(string id, AzureEntityMapper? entities)
    {
        var parts = id.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var provider = Array.FindLastIndex(parts, part => part.Equals("providers", StringComparison.OrdinalIgnoreCase)) + 1;

        // An ID has a type and a name at each level after the provider.
        if (provider < 1 || !id.StartsWith('/') || parts.Length < provider + 3 || (parts.Length - provider) % 2 == 0)
        {
            return null;
        }

        var types = new List<string>();
        var names = new List<string>();
        for (var index = provider + 1; index < parts.Length; index += 2)
        {
            types.Add(parts[index]);
            names.Add(parts[index + 1]);
        }

        var subscription = parts[0].Equals("subscriptions", StringComparison.OrdinalIgnoreCase) && entities?.TryGetSubscriptionName(parts[1], out var name) == true ? name : null;
        return new NetworkResource(Kind(parts[provider], types), names, subscription);
    }

    private static string Kind(string provider, List<string> types)
        => (provider + "/" + string.Join('/', types)).ToUpperInvariant() switch
        {
            "MICROSOFT.NETWORK/VIRTUALNETWORKS" => VirtualNetwork,
            "MICROSOFT.NETWORK/VIRTUALNETWORKS/SUBNETS" => Subnet,
            "MICROSOFT.NETWORK/PUBLICIPADDRESSES" => "Public IP Address",
            "MICROSOFT.NETWORK/PUBLICIPPREFIXES" => "Public IP Prefix",
            "MICROSOFT.APIMANAGEMENT/SERVICE" => "API Management",
            "MICROSOFT.CONTAINERSERVICE/MANAGEDCLUSTERS" => "AKS Cluster",
            "MICROSOFT.SQL/SERVERS" => "SQL Server",
            "MICROSOFT.SQL/MANAGEDINSTANCES" => "SQL Managed Instance",
            "MICROSOFT.WEB/SITES" => "App Service",
            "MICROSOFT.DOCUMENTDB/DATABASEACCOUNTS" => "Cosmos DB Account",
            "MICROSOFT.KEYVAULT/VAULTS" => "Key Vault",
            "MICROSOFT.CONTAINERREGISTRY/REGISTRIES" => "Container Registry",
            _ => Words(types[^1]),
        };

    /// <summary>
    /// Turns a type such as <c>networkInterfaces</c> into words, for example <c>Network Interface</c>.
    /// </summary>
    private static string Words(string type)
    {
        var words = new System.Text.StringBuilder();
        for (var index = 0; index < type.Length; index++)
        {
            var character = type[index];
            if (index > 0 && char.IsUpper(character) && char.IsLower(type[index - 1]))
            {
                words.Append(' ');
            }

            words.Append(index == 0 ? char.ToUpperInvariant(character) : character);
        }

        var text = words.ToString();
        return text switch
        {
            _ when text.EndsWith("ies", StringComparison.Ordinal) => text[..^3] + "y",
            _ when text.EndsWith("sses", StringComparison.Ordinal) => text[..^2],
            _ when text.EndsWith('s') && !text.EndsWith("ss", StringComparison.Ordinal) => text[..^1],
            _ => text,
        };
    }
}
