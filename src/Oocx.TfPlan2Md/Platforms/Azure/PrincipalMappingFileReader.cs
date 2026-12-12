using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Reads the JSON text of a principal mapping file in its nested and its flat form.
/// </summary>
/// <remarks>
/// Section names are compared without case, and the last value wins when a name is repeated.
/// Related feature: docs/features/170-reduce-binary-size/design.md (JSON binding).
/// </remarks>
internal static class PrincipalMappingFileReader
{
    /// <summary>Reads an ID with its display name.</summary>
    private static readonly JsonRecordBinding<MappingEntry> EntryBinding = new(
        "Oocx.TfPlan2Md.Platforms.Azure.MappingEntry", new MappingEntry(null!, null!), StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = static (ref reader, entry) => entry with { Id = reader.ReadString()! },
        ["displayName"] = static (ref reader, entry) => entry with { DisplayName = reader.ReadString()! },
    };

    /// <summary>Reads the nested form.</summary>
    private static readonly JsonRecordBinding<PrincipalMappingFile> FileBinding = new(
        "Oocx.TfPlan2Md.Platforms.Azure.PrincipalMappingFile", new PrincipalMappingFile(), StringComparer.OrdinalIgnoreCase)
    {
        ["users"] = static (ref reader, file) => file with { Users = MappingSectionReader.Read(ref reader) },
        ["groups"] = static (ref reader, file) => file with { Groups = MappingSectionReader.Read(ref reader) },
        ["servicePrincipals"] = static (ref reader, file) => file with { ServicePrincipals = MappingSectionReader.Read(ref reader) },
        ["subscriptions"] = static (ref reader, file) => file with { Subscriptions = ReadEntries(ref reader) },
        ["managementGroups"] = static (ref reader, file) => file with { ManagementGroups = ReadEntries(ref reader) },
        ["tenants"] = static (ref reader, file) => file with { Tenants = ReadEntries(ref reader) },
        ["roles"] = static (ref reader, file) => file with { Roles = ReadEntries(ref reader) },
        ["azdoUsers"] = static (ref reader, file) => file with { AzdoUsers = reader.ReadTextMap() },
        ["azdoGroups"] = static (ref reader, file) => file with { AzdoGroups = reader.ReadTextMap() },
        ["azdoProjects"] = static (ref reader, file) => file with { AzdoProjects = reader.ReadTextMap() },
        ["azdoRepositories"] = static (ref reader, file) => file with { AzdoRepositories = reader.ReadTextMap() },
        ["directoryRoles"] = static (ref reader, file) => file with { DirectoryRoles = MappingSectionReader.Read(ref reader) },
        ["applications"] = static (ref reader, file) => file with { Applications = MappingSectionReader.Read(ref reader) },
        ["namedLocations"] = static (ref reader, file) => file with { NamedLocations = MappingSectionReader.Read(ref reader) },
    };

    /// <summary>
    /// Reads the nested form, which has one section per kind of entry.
    /// </summary>
    /// <param name="json">The UTF-8 text.</param>
    /// <returns>The sections, or <c>null</c> when the document is a JSON <c>null</c>.</returns>
    /// <exception cref="System.Text.Json.JsonException">The text is not valid JSON, or a value has the wrong type.</exception>
    internal static PrincipalMappingFile? ReadNested(ReadOnlySpan<byte> json)
        => JsonBindingReader.ReadDocument(json, static (ref reader) => reader.ReadRecord(FileBinding));

    /// <summary>
    /// Reads the flat form, which maps IDs to display names.
    /// </summary>
    /// <param name="json">The UTF-8 text.</param>
    /// <returns>The names by ID, or <c>null</c> when the document is a JSON <c>null</c>.</returns>
    /// <exception cref="System.Text.Json.JsonException">The text is not valid JSON, or a value has the wrong type.</exception>
    internal static Dictionary<string, string>? ReadFlat(ReadOnlySpan<byte> json)
        => JsonBindingReader.ReadDocument(json, static (ref reader) => reader.ReadTextMap());

    /// <summary>Reads a list of IDs with display names.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The entries, or <c>null</c> for a JSON <c>null</c>.</returns>
    private static List<MappingEntry>? ReadEntries(ref JsonBindingReader reader)
        => reader.ReadList(
            "System.Collections.Generic.List`1[Oocx.TfPlan2Md.Platforms.Azure.MappingEntry]",
            static (ref element) => element.ReadRecord(EntryBinding)!);
}
