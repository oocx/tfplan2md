namespace Oocx.TfPlan2Md.Providers;

/// <summary>
/// Represents a Terraform provider with resource types that own networks or addresses, so that both reports can name them.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3).
/// </remarks>
internal interface INetworkOwnerProvider
{
    /// <summary>
    /// Creates the reader for the provider's resource types.
    /// </summary>
    /// <returns>The reader.</returns>
    Reporting.Networks.INetworkOwnerReader CreateNetworkOwnerReader();
}
