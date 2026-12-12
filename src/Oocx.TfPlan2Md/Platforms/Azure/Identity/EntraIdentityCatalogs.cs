using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// An embedded identity catalog. The file also names its source, which the application does not need.
/// </summary>
/// <param name="Entries">The display names keyed by ID.</param>
internal sealed record IdentityCatalogFile(Dictionary<string, string>? Entries);

/// <summary>
/// Loads the embedded Microsoft Entra role template and first-party application catalogs.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 5).
/// </summary>
internal static class EntraIdentityCatalogs
{
    /// <summary>Reads a catalog file.</summary>
    private static readonly JsonRecordBinding<IdentityCatalogFile> CatalogBinding = new(
        "Oocx.TfPlan2Md.Platforms.Azure.Identity.IdentityCatalogFile", new IdentityCatalogFile(Entries: null), StringComparer.Ordinal)
    {
        ["entries"] = static (ref reader, catalog) => catalog with { Entries = reader.ReadTextMap() },
    };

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
        var file = JsonBindingReader.ReadDocument(payload, static (ref reader) => reader.ReadRecord(CatalogBinding));
        if (file?.Entries is not { Count: > 0 } entries)
        {
            throw new InvalidOperationException($"Failed to parse the {name} catalog from the generated payload.");
        }

        return entries.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
