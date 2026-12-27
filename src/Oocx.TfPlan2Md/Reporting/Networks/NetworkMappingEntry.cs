namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// One usable entry of the network mapping file.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§1).
/// </summary>
/// <param name="Range">The network or the single address.</param>
/// <param name="Name">The name; from the resource ID if the file has none.</param>
/// <param name="Description">The text a person wrote, or <c>null</c>.</param>
/// <param name="ResourceId">The ID of the resource, or <c>null</c>.</param>
/// <param name="Resource">What the ID says about the resource, or <c>null</c>.</param>
internal sealed record NetworkMappingEntry(AddressRange Range, string Name, string? Description, string? ResourceId, NetworkResource? Resource)
{
    /// <summary>Gets a value indicating whether the ID belongs to a network, not to a resource inside one.</summary>
    internal bool IsNetwork { get; init; }
}

/// <summary>
/// The kind, the names and the subscription of the resource that owns an address.
/// </summary>
/// <param name="Kind">The kind, for example <c>Subnet</c>.</param>
/// <param name="Path">The names from the outermost resource to the owner, for example the virtual network and the subnet.</param>
/// <param name="Subscription">The name of the subscription, or <c>null</c> if it is not known.</param>
internal sealed record NetworkResource(string Kind, IReadOnlyList<string> Path, string? Subscription = null)
{
    /// <summary>Gets the names joined with slashes.</summary>
    internal string FullName => string.Join('/', Path);

    /// <summary>Gets the text for a reader, for example <c>Subnet vnet-hub/default in subscription Shared Services</c>.</summary>
    internal string Text => $"{Kind} {FullName}{(Subscription is null ? string.Empty : " in subscription " + Subscription)}";
}
