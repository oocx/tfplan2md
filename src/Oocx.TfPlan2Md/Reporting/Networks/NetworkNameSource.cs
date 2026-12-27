using System.Text.Json;

namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// Creates the names of networks and addresses for a plan. Without it, reports have no names.
/// Related feature: docs/features/171-html-output/specification-network-names.md.
/// </summary>
/// <param name="Entries">The entries of the mapping file.</param>
/// <param name="FileName">The name of the mapping file, or <c>null</c>.</param>
/// <param name="Readers">The readers of the providers.</param>
/// <param name="RecordsUsage">Whether to record which names the reports use, for the debug information.</param>
internal sealed record NetworkNameSource(IReadOnlyList<NetworkMappingEntry> Entries, string? FileName, IReadOnlyList<INetworkOwnerReader> Readers, bool RecordsUsage = false)
{
    /// <summary>
    /// Creates the names.
    /// </summary>
    /// <param name="resources">Every resource of the plan, also the unchanged ones.</param>
    /// <param name="priorState">The state before the plan, or <c>null</c>.</param>
    /// <returns>The names.</returns>
    internal NetworkNames Create(IReadOnlyList<ResourceChangeModel> resources, JsonElement? priorState)
        => NetworkNames.Create(Entries, new PlanNetworks(Readers).Read(resources, priorState), FileName, RecordsUsage);
}
