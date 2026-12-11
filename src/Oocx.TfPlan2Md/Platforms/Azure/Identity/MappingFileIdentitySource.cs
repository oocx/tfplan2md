using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// One section of the user's mapping file as an identity source.
/// </summary>
/// <remarks>
/// Section to category: <c>users</c> → users, <c>groups</c> → groups, flat <c>principals</c> → users and groups,
/// <c>tenants</c> → tenants, <c>directoryRoles</c> → directory roles, <c>applications</c> → applications,
/// <c>namedLocations</c> → named locations; every other section (including <c>roles</c>, which holds Azure RBAC
/// roles) has no category and resolves random GUIDs only.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 4).
/// </remarks>
internal sealed class MappingFileIdentitySource : IIdentitySource
{
    /// <summary>The section.</summary>
    private readonly MappingSection _section;

    /// <summary>The section's category.</summary>
    private readonly IdentityCategory _category;

    /// <summary>The section's icon.</summary>
    private readonly string? _icon;

    /// <summary>The legend source label.</summary>
    private readonly string _source;

    /// <summary>
    /// Initializes a new instance of the <see cref="MappingFileIdentitySource"/> class.
    /// </summary>
    /// <param name="section">The section.</param>
    internal MappingFileIdentitySource(MappingSection section)
    {
        _section = section;
        (_category, _icon) = Describe(section.Name);
        _source = IdentitySourceLabels.Mapping(section.Name);
    }

    /// <summary>
    /// Creates one source per section of a mapping file, in file-format order.
    /// </summary>
    /// <param name="mapping">The loaded mapping file.</param>
    /// <returns>The sources.</returns>
    internal static IReadOnlyList<IIdentitySource> Create(AzureMappingFileResult mapping)
    {
        return mapping.Sections.Select(section => (IIdentitySource)new MappingFileIdentitySource(section)).ToList();
    }

    /// <inheritdoc/>
    public IReadOnlyList<IdentityCandidate> Find(string value)
        => _section.Entries.TryGetValue(value, out var name) && !string.IsNullOrEmpty(name)
            ? [new IdentityCandidate(name, _icon, _source, _category)]
            : [];

    /// <summary>
    /// Returns the category and icon of a section.
    /// </summary>
    private static (IdentityCategory Category, string? Icon) Describe(string section) => section switch
    {
        "users" => (IdentityCategory.Users, IdentityIcons.User),
        "groups" => (IdentityCategory.Groups, IdentityIcons.Group),
        "principals" => (IdentityCategory.Users | IdentityCategory.Groups, IdentityIcons.User),
        "servicePrincipals" => (IdentityCategory.None, IdentityIcons.Application),
        "subscriptions" => (IdentityCategory.None, IdentityIcons.Subscription),
        "managementGroups" => (IdentityCategory.None, IdentityIcons.ManagementGroup),
        "tenants" => (IdentityCategory.Tenants, IdentityIcons.Tenant),
        "roles" => (IdentityCategory.None, IdentityIcons.Role),
        "directoryRoles" => (IdentityCategory.DirectoryRoles, IdentityIcons.Role),
        "applications" => (IdentityCategory.Applications, IdentityIcons.Application),
        "namedLocations" => (IdentityCategory.NamedLocations, IdentityIcons.NamedLocation),
        "azdoUsers" => (IdentityCategory.None, IdentityIcons.User),
        "azdoGroups" => (IdentityCategory.None, IdentityIcons.Group),
        "azdoProjects" => (IdentityCategory.None, "📋"),
        "azdoRepositories" => (IdentityCategory.None, "🗃️"),
        _ => (IdentityCategory.None, null),
    };
}
