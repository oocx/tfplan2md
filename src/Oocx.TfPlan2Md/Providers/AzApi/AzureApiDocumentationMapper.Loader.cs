using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Providers.AzApi;

/// <summary>
/// Maps Azure resource types to their official REST API documentation URLs.
/// This partial class contains the loading logic for the mappings dictionary.
/// Related feature: docs/features/033-azure-api-doc-mapping/specification.md.
/// </summary>
public static partial class AzureApiDocumentationMapper
{
    /// <summary>Reads the documentation of one resource type.</summary>
    private static readonly JsonRecordBinding<ResourceTypeMapping> MappingBinding = new(
        "Oocx.TfPlan2Md.Providers.AzApi.ResourceTypeMapping", new ResourceTypeMapping(string.Empty), StringComparer.Ordinal)
    {
        ["url"] = static (ref reader, mapping) => mapping with { Url = reader.ReadString()! },
    };

    /// <summary>Reads the mappings file.</summary>
    private static readonly JsonRecordBinding<AzureApiDocumentationMappingsModel> ModelBinding = new(
        "Oocx.TfPlan2Md.Providers.AzApi.AzureApiDocumentationMappingsModel", new AzureApiDocumentationMappingsModel(Mappings: null), StringComparer.Ordinal)
    {
        ["mappings"] = static (ref reader, model) => model with
        {
            Mappings = reader.ReadMap(
                "System.Collections.Generic.Dictionary`2[System.String,Oocx.TfPlan2Md.Providers.AzApi.ResourceTypeMapping]",
                static (ref element) => element.ReadRecord(MappingBinding)!),
        },
    };

    /// <summary>The documentation URL by resource type. It is declared last because loading uses the bindings above.</summary>
    private static readonly FrozenDictionary<string, string> Mappings = LoadMappings();

    /// <summary>
    /// Loads Azure API documentation mappings from the embedded JSON resource file.
    /// </summary>
    /// <returns>
    /// A frozen dictionary mapping resource type names (without version) to documentation URLs.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the embedded resource cannot be loaded or parsed.
    /// </exception>
    /// <remarks>
    /// Uses a FrozenDictionary for optimal O(1) lookup performance. The dictionary uses
    /// case-insensitive string comparison to handle variations in resource type casing.
    /// 
    /// This method is called once during static initialization. If the JSON file is corrupted
    /// or missing, the application will fail fast at startup rather than during rendering.
    /// </remarks>
    private static FrozenDictionary<string, string> LoadMappings()
    {
        var model = JsonBindingReader.ReadDocument(
            EmbeddedJsonPayloads.AzureApiDocumentationMappings,
            static (ref reader) => reader.ReadRecord(ModelBinding));

        if (model is null || model.Mappings is null || model.Mappings.Count == 0)
        {
            throw new InvalidOperationException("Failed to parse Azure API documentation mappings from generated payload.");
        }

        // Convert nested structure to flat dictionary: ResourceType -> URL
        var flatMappings = model.Mappings
            .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value?.Url))
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Url,
                StringComparer.OrdinalIgnoreCase);

        return flatMappings.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
