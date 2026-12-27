namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// What the plan does with the owner of a range.
/// </summary>
internal enum NetworkChange
{
    /// <summary>The owner is not in the plan.</summary>
    Outside,

    /// <summary>The plan only reads the owner, as a data source.</summary>
    Read,

    /// <summary>The plan does not change the owner.</summary>
    None,

    /// <summary>The plan has the owner, but does not say what happens to the range.</summary>
    Unclear,

    /// <summary>The plan adds the owner, or the range to it.</summary>
    Added,

    /// <summary>The plan changes the owner, which keeps the range.</summary>
    Changed,

    /// <summary>The plan removes the owner.</summary>
    Removed,

    /// <summary>The owner stays, but no longer has the range.</summary>
    Left,
}

/// <summary>
/// A network or an address with a name, from the mapping file, the plan or both.
/// Related feature: docs/features/171-html-output/specification-network-names.md.
/// </summary>
/// <param name="Range">The range.</param>
/// <param name="Name">The name to show.</param>
internal sealed record NamedNetwork(AddressRange Range, string Name)
{
    /// <summary>Gets the text a person wrote in the mapping file, or <c>null</c>.</summary>
    internal string? Description { get; init; }

    /// <summary>Gets the ID of the resource, or <c>null</c>.</summary>
    internal string? ResourceId { get; init; }

    /// <summary>Gets what is known about the resource, or <c>null</c>.</summary>
    internal NetworkResource? Resource { get; init; }

    /// <summary>Gets what the plan does with the owner.</summary>
    internal NetworkChange Change { get; init; }

    /// <summary>Gets a value indicating whether the mapping file has this range.</summary>
    internal bool IsInFile { get; init; }

    /// <summary>Gets the Terraform address of the owner, or <c>null</c> outside the plan.</summary>
    internal string? Owner { get; init; }

    /// <summary>Gets the name that the plan gives the owner. The mapping file can have another one.</summary>
    internal string? OwnName { get; init; }

    /// <summary>
    /// Gets the IDs of other resources that the address also belongs to, for example the virtual machine of a network
    /// interface.
    /// </summary>
    internal IReadOnlyList<string> Related { get; init; } = [];

    /// <summary>Gets a value indicating whether the owner is itself a network, not a resource inside one.</summary>
    internal bool IsNetwork { get; init; }

    /// <summary>Gets a value indicating whether the plan names the range.</summary>
    internal bool IsInPlan => Change != NetworkChange.Outside;

    /// <summary>Gets a value indicating whether the owner no longer has the range after the plan.</summary>
    internal bool IsGone => Change is NetworkChange.Removed or NetworkChange.Left;

    /// <summary>Gets the names that tell two owners with the same name apart.</summary>
    internal string FullName => Resource?.FullName ?? Name;
}
