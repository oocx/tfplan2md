using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzureAD.Html;
using Oocx.TfPlan2Md.Providers.AzureAD.Models;
using Oocx.TfPlan2Md.Providers.AzureAD.Renderers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Providers.AzureAD;

/// <summary>
/// Provider module for Azure AD (Entra) resources.
/// Related feature: docs/features/053-azuread-resources-enhancements/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Provider registration module aggregates provider-specific factories, formatters, and renderers.")]
internal sealed class AzureADModule : IProvider, IValueFormatterProvider, IIconRegistrationProvider, IParentChildRelationshipProvider, IPostMergeCallbackProvider, IResourceRendererProvider, MarkdownGeneration.Identity.IIdentityKindProvider, IHtmlResourceViewProvider, IHtmlInsightProvider
{
    /// <summary>Identity kinds of azuread resources (feature 147).</summary>
    private readonly AzureAdIdentityKindProvider _identityKinds = new();

    /// <inheritdoc />
    public MarkdownGeneration.Identity.IdentityKind? GetKind(string resourceType, System.Text.Json.JsonElement? state)
        => _identityKinds.GetKind(resourceType, state);

    /// <summary>
    /// Optional mapper for tenant display name resolution.
    /// </summary>
    private readonly AzureEntityMapper? _entityMapper;

    /// <summary>
    /// Optional resolver for Microsoft Graph app role GUIDs.
    /// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
    /// </summary>
    private readonly IAppRoleResolver? _appRoleResolver;

    /// <summary>
    /// Optional mapper for principal name resolution.
    /// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
    /// </summary>
    private readonly IPrincipalMapper? _principalMapper;

    /// <summary>
    /// The value formatters of the run, which know whether identity resolution is on.
    /// </summary>
    private ValueFormatterRegistry? _formatters;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureADModule"/> class.
    /// </summary>
    /// <param name="entityMapper">Optional mapper for tenant display names.</param>
    /// <param name="principalMapper">Optional mapper for principal name resolution.</param>
    /// <param name="appRoleResolver">Optional resolver for app role GUIDs.</param>
    public AzureADModule(AzureEntityMapper? entityMapper = null, IPrincipalMapper? principalMapper = null, IAppRoleResolver? appRoleResolver = null)
    {
        _entityMapper = entityMapper;
        _principalMapper = principalMapper;
        _appRoleResolver = appRoleResolver;
    }

    /// <summary>
    /// Gets the unique name of this Terraform provider.
    /// </summary>
    public string ProviderName => "azuread";

    /// <summary>
    /// Gets the embedded resource prefix for this provider's templates.
    /// </summary>
    public string TemplateResourcePrefix => "Oocx.TfPlan2Md.Providers.AzureAD.Templates.";

    /// <summary>
    /// Registers Azure AD-specific resource view model factories.
    /// </summary>
    /// <param name="registry">The factory registry to register with.</param>
    public void RegisterFactories(IResourceViewModelFactoryRegistry registry)
    {
        var summaryFactory = new AzureAdSummaryFactory(_appRoleResolver);

        registry.RegisterFactory("azuread_user", summaryFactory);
        registry.RegisterFactory("azuread_group", summaryFactory);
        registry.RegisterFactory("azuread_group_without_members", summaryFactory);
        registry.RegisterFactory("azuread_group_member", summaryFactory);
        registry.RegisterFactory("azuread_service_principal", summaryFactory);
        registry.RegisterFactory("azuread_invitation", summaryFactory);
        registry.RegisterFactory("azuread_app_role_assignment", summaryFactory);
        registry.RegisterFactory("azuread_directory_role_assignment", summaryFactory);
        registry.RegisterFactory("azuread_service_principal_delegated_permission_grant", summaryFactory);
    }

    /// <summary>
    /// Registers Azure AD-specific value formatters.
    /// </summary>
    /// <param name="registry">The value formatter registry to register with.</param>
    public void RegisterValueFormatters(ValueFormatterRegistry registry)
    {
        _formatters = registry;

        // Register app role value formatters (independent of entity mapper)
        registry.Register(
            new MatchPattern(
                "(^azuread$|.*/azuread$)",
                null,
                "^app_role_id$",
                null),
            new AppRoleIdFormatter(_appRoleResolver));

        if (_principalMapper is not null)
        {
            registry.Register(
                new MatchPattern("(^azuread$|.*/azuread$)", null, "^(principal_object_id|resource_object_id)$", null),
                new PrincipalIdFormatter(_principalMapper));
        }

        if (_entityMapper is null)
        {
            return;
        }

        AzureValueFormatterRegistration.RegisterTenantAndManagementGroup(
            registry,
            "(^azuread$|.*/azuread$)",
            _entityMapper);
    }

    /// <inheritdoc />
    public IEnumerable<IHtmlResourceView> CreateHtmlResourceViews() =>
    [
        new AzureAdGroupHtmlView(_principalMapper, () => _formatters?.Identity is { Enabled: true }),
        .. AzureAdHtmlView.CreateAll(),
        new ConditionalAccessPolicyHtmlView(),
    ];

    /// <summary>
    /// Registers Azure AD-specific icon providers.
    /// </summary>
    /// <param name="registry">The icon provider registry to register with.</param>
    public void RegisterIconProviders(IconProviderRegistry registry)
    {
        AzureAdIconProviderRegistration.Register(registry);
    }

    /// <summary>
    /// Registers Azure AD parent-child relationships for inline rendering.
    /// </summary>
    /// <param name="registry">The parent-child relationship registry to register with.</param>
    public void RegisterParentChildRelationships(IParentChildRelationshipRegistry registry)
    {
        registry.Register(new ParentChildRelationship
        {
            ParentResourceType = "azuread_group",
            ChildResourceType = "azuread_group_member",
            InlineAttributeName = "members",
            ChildReferenceAttribute = "group_object_id",
            ChildGroupLabel = "Members",
            SingularItemLabel = "member",
            PluralItemLabel = "members",
            TableColumns = [new ChildTableColumn("Member", "member")],
            RowExtractor = new AzureAdGroupMemberRowExtractor(),
            DriftMatching = new DriftCollectionMatching(DriftCollectionKind.Members, ChildMemberAttribute: "member_object_id")
        });
    }

    /// <summary>
    /// Registers Azure AD-specific post-merge callbacks for updating group summaries.
    /// </summary>
    /// <param name="builder">The report model builder to register callbacks with.</param>
    public void RegisterPostMergeCallbacks(MarkdownGeneration.ReportModelBuilder builder)
    {
        builder.RegisterPostMergeCallback(AzureAdGroupSummaryRebuilder.UpdateGroupSummaries);
    }

    /// <inheritdoc/>
    public IEnumerable<HtmlGeneration.ReviewNoteSource> CreateReviewNoteSources()
        => [new(options => options.ConditionalAccessFlow, model => Shared.ConditionalAccess.PolicyNotes.Find(model, ConditionalAccessPolicyHtmlView.ReadPolicy))];

    /// <summary>
    /// Creates the directory roles and members that previews of identities and groups list
    /// (docs/features/171-html-output/specification-html-insights.md, view 4).
    /// </summary>
    /// <returns>The relations.</returns>
    public IEnumerable<HtmlGeneration.Previews.PreviewRelation> CreatePreviewRelations()
        =>
        [
            new("Directory role assignments", "azuread_directory_role_assignment", "principal_object_id", "role_id"),
            new("Members", "azuread_group_member", "group_object_id", "member_object_id"),
            new("Members", "azuread_group", null, "members"),
        ];

    /// <summary>
    /// Registers Azure AD-specific C# resource renderers.
    /// </summary>
    /// <param name="registry">The resource renderer registry to register with.</param>
    public void RegisterResourceRenderers(ResourceRendererRegistry registry)
    {
        registry.Register(new UserRenderer());
        registry.Register(new GroupRenderer());
        registry.Register(new GroupWithoutMembersRenderer());
        registry.Register(new GroupMemberRenderer());
        registry.Register(new InvitationRenderer());
        registry.Register(new ServicePrincipalRenderer());
        registry.Register(new AppRoleAssignmentRenderer());
        registry.Register(new DirectoryRoleAssignmentRenderer());
        registry.Register(new DelegatedPermissionGrantRenderer());
    }
}
