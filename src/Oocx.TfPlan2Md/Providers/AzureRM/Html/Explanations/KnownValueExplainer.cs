using Oocx.TfPlan2Md.HtmlGeneration.Explanations;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html.Explanations;

/// <summary>
/// Explains the known values of one attribute from a small table. A value the table does not hold gets no explanation.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
/// <param name="knownType">The resource type.</param>
/// <param name="attribute">The attribute.</param>
/// <param name="values">The known values with their meaning. A list, not a dictionary, to keep the binary small.</param>
internal sealed class KnownValueExplainer(string knownType, string attribute, (string Value, string Text)[] values) : IValueExplainer
{
    /// <summary>
    /// Gets the explainer of a storage account's replication type.
    /// </summary>
    /// <remarks>
    /// Source, checked on 2026-12-26: https://learn.microsoft.com/azure/storage/common/storage-redundancy.
    /// </remarks>
    internal static KnownValueExplainer StorageReplication { get; } = new("azurerm_storage_account", "account_replication_type",
    [
        ("LRS", "copies in one datacenter; survives the failure of a server or rack, not of the datacenter"),
        ("ZRS", "copies in three or more availability zones of the region; survives the failure of a zone, not of the region"),
        ("GRS", "copies in one datacenter, and asynchronously in a second region; survives the failure of the region after a failover, but the latest writes can be lost"),
        ("RAGRS", "copies in one datacenter, and asynchronously in a second region, which is always readable; survives the failure of the region after a failover, but the latest writes can be lost"),
        ("GZRS", "copies in three or more availability zones, and asynchronously in a second region; survives the failure of a zone, and of the region after a failover, but the latest writes can be lost"),
        ("RAGZRS", "copies in three or more availability zones, and asynchronously in a second region, which is always readable; survives the failure of a zone, and of the region after a failover, but the latest writes can be lost"),
    ]);

    /// <summary>
    /// Gets the explainer of an App Service plan's size.
    /// </summary>
    /// <remarks>
    /// Microsoft Learn does not list CPU cores and memory per size. Sources, checked on 2026-12-26:
    /// https://azure.microsoft.com/pricing/details/app-service/windows/ and .../windows-previous/ (S and Pv2 sizes), and
    /// https://learn.microsoft.com/azure/azure-functions/functions-premium-plan (EP sizes). The retired sizes I1 to I3,
    /// the workflow sizes WS1 to WS3 and the consumption plans Y1 and FC1 are left out: no current page states them.
    /// </remarks>
    internal static KnownValueExplainer AppServicePlanSize { get; } = new("azurerm_service_plan", "sku_name",
    [
        ("F1", "shared CPU, 60 minutes per day; 1 GB memory"),
        ("D1", "shared CPU, 240 minutes per day; 1 GB memory"),
        .. Sizes("B1 1 1.75|B2 2 3.5|B3 4 7|S1 1 1.75|S2 2 3.5|S3 4 7|P1v2 1 3.5|P2v2 2 7|P3v2 4 14"),
        .. Sizes("P0v3 1 4|P1v3 2 8|P2v3 4 16|P3v3 8 32|P1mv3 2 16|P2mv3 4 32|P3mv3 8 64|P4mv3 16 128|P5mv3 32 256"),
        .. Sizes("P0v4 1 4|P1v4 2 8|P2v4 4 16|P3v4 8 32|P1mv4 2 16|P2mv4 4 32|P3mv4 8 64|P4mv4 16 128|P5mv4 32 256"),
        .. Sizes("I1v2 2 8|I2v2 4 16|I3v2 8 32|I4v2 16 64|I5v2 32 128|I6v2 64 256|I1mv2 2 16|I2mv2 4 32|I3mv2 8 64|I4mv2 16 128|I5mv2 32 256"),
        .. Sizes("EP1 1 3.5|EP2 2 7|EP3 4 14"),
    ]);

    /// <inheritdoc/>
    public ValueDescription? Describe(string resourceType, string path, string value)
    {
        if (!string.Equals(resourceType, knownType, StringComparison.OrdinalIgnoreCase) || !string.Equals(path, attribute, StringComparison.Ordinal))
        {
            return null;
        }

        var index = Array.FindIndex(values, entry => string.Equals(entry.Value, value, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? null : new ValueDescription(values[index].Text);
    }

    /// <summary>
    /// Reads a compact list of sizes.
    /// </summary>
    /// <param name="list">Name, vCPUs and memory in GB of each size, such as <c>B1 1 1.75|B2 2 3.5</c>.</param>
    /// <returns>The sizes with their text.</returns>
    private static IEnumerable<(string Value, string Text)> Sizes(string list)
        => list.Split('|').Select(size => size.Split(' ')).Select(parts => (parts[0], $"{parts[1]} vCPU, {parts[2]} GB memory"));
}
