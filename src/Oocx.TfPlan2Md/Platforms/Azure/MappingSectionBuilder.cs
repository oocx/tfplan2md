using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Builds the per-section view of a mapping file.
/// </summary>
/// <remarks>
/// IDs that differ only by case are one ID and the last entry wins, like in the other lookups built from the file. Only
/// Azure DevOps descriptors (in <c>azdoUsers</c>, <c>azdoGroups</c> and <c>azdoProjects</c>) have a case-sensitive
/// base64 part, so they stay separate entries.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
/// </remarks>
internal static class MappingSectionBuilder
{
    /// <summary>Compares the keys of the sections that hold Azure DevOps descriptors.</summary>
    private static readonly IEqualityComparer<string> AzdoKeyComparer = new GuidOrDescriptorComparer();

    /// <summary>
    /// Lists the GUID-keyed sections of a nested file separately, in file-format order, for the generic identity
    /// resolver. Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
    /// </summary>
    /// <param name="mapping">The parsed mapping file.</param>
    /// <returns>The present sections.</returns>
    internal static List<MappingSection> Build(PrincipalMappingFile mapping)
    {
        var sections = new List<MappingSection>();
        AddSection(sections, "users", mapping.Users);
        AddSection(sections, "groups", mapping.Groups);
        AddSection(sections, "servicePrincipals", mapping.ServicePrincipals);
        AddSection(sections, "subscriptions", ToDictionary(mapping.Subscriptions));
        AddSection(sections, "managementGroups", ToDictionary(mapping.ManagementGroups));
        AddSection(sections, "tenants", ToDictionary(mapping.Tenants));
        AddSection(sections, "roles", ToDictionary(mapping.Roles));
        AddSection(sections, "directoryRoles", mapping.DirectoryRoles);
        AddSection(sections, "applications", mapping.Applications);
        AddSection(sections, "namedLocations", mapping.NamedLocations);
        AddSection(sections, "azdoUsers", mapping.AzdoUsers, AzdoKeyComparer);
        AddSection(sections, "azdoGroups", mapping.AzdoGroups, AzdoKeyComparer);
        AddSection(sections, "azdoProjects", mapping.AzdoProjects, AzdoKeyComparer);
        AddSection(sections, "azdoRepositories", mapping.AzdoRepositories);
        return sections;
    }

    /// <summary>
    /// Exposes a flat-format file as one <c>principals</c> section.
    /// </summary>
    /// <param name="principals">The parsed flat mapping.</param>
    /// <returns>The single section.</returns>
    internal static List<MappingSection> BuildFlat(Dictionary<string, string> principals)
        => [new MappingSection("principals", principals.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase))];

    /// <summary>
    /// Adds a section when present; of keys that are equal for the comparer, the last entry wins.
    /// </summary>
    private static void AddSection(
        List<MappingSection> sections,
        string name,
        IReadOnlyDictionary<string, string>? entries,
        IEqualityComparer<string>? comparer = null)
    {
        if (entries is not null)
        {
            sections.Add(new MappingSection(name, entries.ToFrozenDictionary(comparer ?? StringComparer.OrdinalIgnoreCase)));
        }
    }

    /// <summary>
    /// Converts list-shaped entries to a dictionary (last entry per ID wins).
    /// </summary>
    private static Dictionary<string, string>? ToDictionary(List<MappingEntry>? entries)
    {
        if (entries is null)
        {
            return null;
        }

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries.Where(entry => !string.IsNullOrWhiteSpace(entry.Id) && entry.DisplayName is not null))
        {
            result[entry.Id] = entry.DisplayName;
        }

        return result;
    }

    /// <summary>
    /// Compares GUIDs without case and every other key (an Azure DevOps descriptor) exactly.
    /// </summary>
    private sealed class GuidOrDescriptorComparer : IEqualityComparer<string>
    {
        /// <inheritdoc/>
        public bool Equals(string? x, string? y)
            => string.Equals(x, y, GenericIdentityResolver.IsGuid(x) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        /// <inheritdoc/>
        public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
}
