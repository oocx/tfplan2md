namespace Oocx.TfPlan2Md.Providers.AzApi;

/// <summary>
/// The content of the Azure API documentation mappings file. The file also has metadata, which the application does not need.
/// Related feature: docs/features/033-azure-api-doc-mapping/specification.md.
/// </summary>
/// <param name="Mappings">The documentation by resource type, for example <c>Microsoft.Compute/virtualMachines</c>.</param>
internal sealed record AzureApiDocumentationMappingsModel(Dictionary<string, ResourceTypeMapping>? Mappings);

/// <summary>
/// Represents a single resource type mapping to its documentation URL.
/// </summary>
/// <param name="Url">The official Microsoft Learn documentation URL for the resource type.</param>
internal sealed record ResourceTypeMapping(string Url);
