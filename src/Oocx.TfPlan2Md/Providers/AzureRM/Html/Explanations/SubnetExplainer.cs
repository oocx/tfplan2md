using Oocx.TfPlan2Md.HtmlGeneration.Explanations;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html.Explanations;

/// <summary>
/// Says how many addresses of an Azure subnet are usable, after the general explanation of the address range.
/// </summary>
/// <remarks>
/// Azure reserves the first four addresses and the last one of each subnet; the smallest IPv4 subnet is /29.
/// Source, checked on 2026-12-26:
/// https://learn.microsoft.com/azure/virtual-network/virtual-networks-faq (section "Configuration").
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal sealed class SubnetExplainer : IValueExplainer
{
    /// <summary>The addresses Azure reserves in each subnet.</summary>
    private const int Reserved = 5;

    /// <summary>The number of addresses of the smallest subnet, a /29.</summary>
    private const int Smallest = 8;

    /// <inheritdoc/>
    public ValueDescription? Describe(string resourceType, string path, string value)
        => IsSubnetPrefix(resourceType, path) && Ipv4Range.TryParse(value) is { Count: >= Smallest } range
            ? new ValueDescription(Ipv4RangeExplainer.Number(range.Count - Reserved) + " usable in Azure")
            : null;

    /// <summary>
    /// Checks whether an attribute holds the address range of a subnet.
    /// </summary>
    /// <param name="resourceType">The resource type.</param>
    /// <param name="path">The attribute path.</param>
    /// <returns><c>true</c> for a subnet resource or a subnet inside a virtual network.</returns>
    private static bool IsSubnetPrefix(string resourceType, string path)
        => path.Contains("address_prefix", StringComparison.Ordinal)
            && (string.Equals(resourceType, "azurerm_subnet", StringComparison.OrdinalIgnoreCase)
                || (string.Equals(resourceType, "azurerm_virtual_network", StringComparison.OrdinalIgnoreCase) && path.StartsWith("subnet", StringComparison.Ordinal)));
}
