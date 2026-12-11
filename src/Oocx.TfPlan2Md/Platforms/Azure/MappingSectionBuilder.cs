using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Builds the per-section view of a nested mapping file.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
/// </summary>
internal static class MappingSectionBuilder
{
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
        AddSection(sections, "azdoUsers", mapping.AzdoUsers);
        AddSection(sections, "azdoGroups", mapping.AzdoGroups);
        AddSection(sections, "azdoProjects", mapping.AzdoProjects);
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
    /// Adds a section when present.
    /// </summary>
    private static void AddSection(List<MappingSection> sections, string name, IReadOnlyDictionary<string, string>? entries)
    {
        if (entries is not null)
        {
            sections.Add(new MappingSection(name, entries.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase)));
        }
    }

    /// <summary>
    /// Converts list-shaped entries to a dictionary (first entry per ID wins).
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
            result.TryAdd(entry.Id, entry.DisplayName);
        }

        return result;
    }
}
