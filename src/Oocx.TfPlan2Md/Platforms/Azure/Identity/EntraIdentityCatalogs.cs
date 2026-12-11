using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// An embedded identity catalog: where the data came from and its entries keyed by ID.
/// </summary>
internal sealed class IdentityCatalogFile
{
    /// <summary>Gets or sets the source URL, retrieval date and notes.</summary>
    [JsonPropertyName("source")]
    public Dictionary<string, string>? Source { get; set; }

    /// <summary>Gets or sets the display names keyed by ID.</summary>
    [JsonPropertyName("entries")]
    public Dictionary<string, string>? Entries { get; set; }
}

/// <summary>
/// Loads the embedded Microsoft Entra role template and first-party application catalogs.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 5).
/// </summary>
internal static class EntraIdentityCatalogs
{
    /// <summary>Lazily loaded role templates.</summary>
    private static readonly Lazy<FrozenDictionary<string, string>> RoleTemplatesValue = new(() => Load(EmbeddedJsonPayloads.EntraRoleTemplates, "EntraRoleTemplates"));

    /// <summary>Lazily loaded first-party applications.</summary>
    private static readonly Lazy<FrozenDictionary<string, string>> FirstPartyApplicationsValue = new(() => Load(EmbeddedJsonPayloads.FirstPartyApplications, "FirstPartyApplications"));

    /// <summary>Gets the Microsoft Entra built-in role templates by template ID.</summary>
    internal static FrozenDictionary<string, string> RoleTemplates => RoleTemplatesValue.Value;

    /// <summary>Gets the well-known Microsoft first-party applications by application ID.</summary>
    internal static FrozenDictionary<string, string> FirstPartyApplications => FirstPartyApplicationsValue.Value;

    /// <summary>
    /// Parses a catalog payload.
    /// </summary>
    private static FrozenDictionary<string, string> Load(ReadOnlySpan<byte> payload, string name)
    {
        var file = JsonSerializer.Deserialize(payload, IdentityCatalogJsonContext.Default.IdentityCatalogFile);
        if (file?.Entries is not { Count: > 0 } entries)
        {
            throw new InvalidOperationException($"Failed to parse the {name} catalog from the generated payload.");
        }

        return entries.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
