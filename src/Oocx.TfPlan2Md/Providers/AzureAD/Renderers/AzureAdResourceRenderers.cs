using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Renderers;

/// <summary>
/// Base class for AzureAD resource renderers that currently delegate to the default renderer.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal abstract class AzureAdDelegatingRenderer : IResourceRenderer
{
    /// <summary>
    /// Default fallback renderer.
    /// </summary>
    private readonly DefaultResourceRenderer _defaultRenderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureAdDelegatingRenderer"/> class.
    /// </summary>
    /// <param name="resourceType">Terraform resource type handled by this renderer.</param>
    /// <param name="useResourceTypeForAttributeIcons">
    /// When <c>true</c>, resource-type-specific icon lookup is used in attribute tables.
    /// Only <c>azuread_user</c> sets this to <c>true</c>.
    /// </param>
    /// <param name="suppressNoAttributeChangesForNoOpParents">
    /// When <c>true</c>, the "_No attribute changes._" message is suppressed when child resource groups are present.
    /// Only <c>azuread_group</c> sets this to <c>true</c>.
    /// </param>
    protected AzureAdDelegatingRenderer(string resourceType, bool useResourceTypeForAttributeIcons = false, bool suppressNoAttributeChangesForNoOpParents = false)
    {
        ResourceType = resourceType;
        _defaultRenderer = new DefaultResourceRenderer(useResourceTypeForAttributeIcons, suppressNoAttributeChangesForNoOpParents);
    }

    /// <inheritdoc />
    public string ResourceType { get; }

    /// <inheritdoc />
    public virtual void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        _defaultRenderer.Render(writer, change, context);
    }
}

/// <summary>
/// Renders <c>azuread_user</c> resources.
/// </summary>
internal sealed class UserRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UserRenderer"/> class.
    /// </summary>
    public UserRenderer()
        : base("azuread_user", useResourceTypeForAttributeIcons: true)
    {
    }
}

/// <summary>
/// Renders <c>azuread_group</c> resources.
/// </summary>
internal sealed class GroupRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GroupRenderer"/> class.
    /// </summary>
    public GroupRenderer()
        : base("azuread_group", suppressNoAttributeChangesForNoOpParents: true)
    {
    }
}

/// <summary>
/// Renders <c>azuread_group_without_members</c> resources.
/// </summary>
internal sealed class GroupWithoutMembersRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GroupWithoutMembersRenderer"/> class.
    /// </summary>
    public GroupWithoutMembersRenderer()
        : base("azuread_group_without_members")
    {
    }
}

/// <summary>
/// Renders <c>azuread_group_member</c> resources.
/// </summary>
internal sealed class GroupMemberRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GroupMemberRenderer"/> class.
    /// </summary>
    public GroupMemberRenderer()
        : base("azuread_group_member")
    {
    }
}

/// <summary>
/// Renders <c>azuread_service_principal</c> resources.
/// </summary>
internal sealed class ServicePrincipalRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ServicePrincipalRenderer"/> class.
    /// </summary>
    public ServicePrincipalRenderer()
        : base("azuread_service_principal")
    {
    }
}

/// <summary>
/// Renders <c>azuread_invitation</c> resources.
/// </summary>
internal sealed class InvitationRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InvitationRenderer"/> class.
    /// </summary>
    public InvitationRenderer()
        : base("azuread_invitation")
    {
    }
}

/// <summary>
/// Renders <c>azuread_app_role_assignment</c> resources.
/// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
/// </summary>
internal sealed class AppRoleAssignmentRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AppRoleAssignmentRenderer"/> class.
    /// </summary>
    public AppRoleAssignmentRenderer()
        : base("azuread_app_role_assignment")
    {
    }
}

/// <summary>
/// Renders <c>azuread_directory_role_assignment</c> resources.
/// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
/// </summary>
internal sealed class DirectoryRoleAssignmentRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DirectoryRoleAssignmentRenderer"/> class.
    /// </summary>
    public DirectoryRoleAssignmentRenderer()
        : base("azuread_directory_role_assignment")
    {
    }
}

/// <summary>
/// Renders <c>azuread_service_principal_delegated_permission_grant</c> resources.
/// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
/// </summary>
internal sealed class DelegatedPermissionGrantRenderer : AzureAdDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DelegatedPermissionGrantRenderer"/> class.
    /// </summary>
    public DelegatedPermissionGrantRenderer()
        : base("azuread_service_principal_delegated_permission_grant")
    {
    }
}
