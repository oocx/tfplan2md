using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Providers.AzureRM.Renderers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM;

/// <summary>
/// Provider module for Azure Resource Manager (azurerm) resources.
/// Related feature: docs/features/047-provider-code-separation/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Provider registration module naturally references all provider-specific types (mappers, factories, formatters, icon providers). Coupling is marginally over threshold (22 vs 21) after mapper registry refactoring.")]
internal sealed class AzureRMModule : IProvider, IValueFormatterProvider, IIconRegistrationProvider, IResourceRendererProvider, IAttributeChangeFilterProvider, IParentChildRelationshipProvider, IHtmlResourceViewProvider, IHtmlInsightProvider, INetworkOwnerProvider
{
    /// <summary>The virtual networks of the plan that is being rendered.</summary>
    private readonly Networks.NetworkMaps _networkMaps = new();

    /// <summary>The network security groups of the plan that is being rendered.</summary>
    private readonly Traffic.TrafficPlans _trafficPlans = new();

    /// <summary>The role assignments of the plan that is being rendered.</summary>
    private readonly Access.AccessPlans _accessPlans;

    private readonly LargeValueFormat _largeValueFormat;
    private readonly IPrincipalMapper _principalMapper;
    private readonly EnrichedAzureScopeFormatter? _scopeFormatter;
    private readonly IRoleDefinitionResolver _roleDefinitionResolver;

    /// <summary>
    /// Optional mapper for tenant and management group display names.
    /// </summary>
    private readonly AzureEntityMapper? _entityMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureRMModule"/> class.
    /// </summary>
    /// <param name="largeValueFormat">Format for rendering large values (inline-diff or simple-diff).</param>
    /// <param name="principalMapper">Mapper for resolving principal names in role assignments. Defaults to a no-op mapper when null.</param>
    /// <param name="scopeFormatter">Optional formatter for enriched Azure scope display.</param>
    /// <param name="entityMapper">Optional mapper for tenant and management group display names.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for Azure role definition names.</param>
    public AzureRMModule(
        LargeValueFormat largeValueFormat,
        IPrincipalMapper? principalMapper = null,
        EnrichedAzureScopeFormatter? scopeFormatter = null,
        AzureEntityMapper? entityMapper = null,
        IRoleDefinitionResolver? roleDefinitionResolver = null)
    {
        _largeValueFormat = largeValueFormat;
        _principalMapper = principalMapper ?? new NullPrincipalMapper();
        _scopeFormatter = scopeFormatter;
        _entityMapper = entityMapper;
        _roleDefinitionResolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
        _accessPlans = new Access.AccessPlans(_roleDefinitionResolver);
    }

    /// <summary>
    /// Gets the unique name of this Terraform provider.
    /// </summary>
    public string ProviderName => "azurerm";

    /// <summary>
    /// Gets the embedded resource prefix for this provider's templates.
    /// </summary>
    public string TemplateResourcePrefix => "Oocx.TfPlan2Md.Providers.AzureRM.Templates.";

    /// <summary>
    /// Registers AzureRM-specific resource view model factories.
    /// </summary>
    /// <param name="registry">The factory registry to register with.</param>
    public void RegisterFactories(IResourceViewModelFactoryRegistry registry)
    {
        AzureRmFactoryRegistration.Register(registry, _largeValueFormat, _principalMapper, _scopeFormatter, _roleDefinitionResolver);
    }

    /// <summary>
    /// Registers AzureRM-specific value formatters.
    /// </summary>
    /// <param name="registry">The value formatter registry to register with.</param>
    public void RegisterValueFormatters(ValueFormatterRegistry registry)
    {
        AzureRmValueFormatterRegistration.Register(registry, _scopeFormatter, _principalMapper, _entityMapper, _roleDefinitionResolver);
    }

    /// <summary>
    /// Registers AzureRM-specific icon providers.
    /// </summary>
    /// <param name="registry">The icon provider registry to register with.</param>
    public void RegisterIconProviders(IconProviderRegistry registry)
    {
        AzureRmIconProviderRegistration.Register(registry);
    }

    /// <summary>
    /// Creates the AzureRM HTML views (docs/features/171-html-output/architecture.md §3.7 step 4).
    /// </summary>
    /// <returns>The views.</returns>
    public IEnumerable<HtmlGeneration.Views.IHtmlResourceView> CreateHtmlResourceViews()
        => [Html.FirewallRuleCollectionHtmlView.Network, Html.FirewallRuleCollectionHtmlView.Application, new Html.NetworkSecurityGroupHtmlView(_trafficPlans), new Html.SecurityRuleHtmlView(_trafficPlans), Html.FirewallPolicyRuleCollectionGroupHtmlView.Instance, new Html.RoleAssignmentHtmlView(_roleDefinitionResolver, _principalMapper, _scopeFormatter), new Html.NetworkMapHtmlView("azurerm_virtual_network", _networkMaps), new Html.NetworkMapHtmlView("azurerm_subnet", _networkMaps), new Html.LifecycleTimelineHtmlView()];

    /// <summary>
    /// Creates the explainers of AzureRM values (docs/features/171-html-output/specification-html-insights.md, view 10).
    /// </summary>
    /// <returns>The explainers.</returns>
    public IEnumerable<HtmlGeneration.Explanations.IValueExplainer> CreateValueExplainers()
        => [new Html.Explanations.SubnetExplainer(), new Html.Explanations.ContainerAppJobScheduleExplainer(), Html.Explanations.KnownValueExplainer.StorageReplication, Html.Explanations.KnownValueExplainer.AppServicePlanSize];

    /// <inheritdoc/>
    public IEnumerable<HtmlGeneration.ReviewNoteSource> CreateReviewNoteSources()
        => [new(options => options.NetworkMap, _networkMaps.Notes), new(options => options.TrafficMatrix, _trafficPlans.Notes), new(options => options.AccessTree, _accessPlans.Notes), new(options => options.LifecycleTimeline, Lifecycle.LifecycleNotes.Find)];

    /// <inheritdoc/>
    public IEnumerable<Action<HtmlGeneration.HtmlReportContext>> CreateSections()
        => [context => Html.AccessTreeSection.Write(context, _accessPlans)];

    /// <summary>
    /// Creates the role assignments that previews of identities and groups list
    /// (docs/features/171-html-output/specification-html-insights.md, view 4).
    /// </summary>
    /// <returns>The relations.</returns>
    public IEnumerable<HtmlGeneration.Previews.PreviewRelation> CreatePreviewRelations()
        =>
        [
            new("Role assignments", "azurerm_role_assignment", "principal_id", "role_definition_name", "role_definition_id") { ScopeAttribute = "scope" },
            new("Eligible role assignments", "azurerm_pim_eligible_role_assignment", "principal_id", "role_definition_id") { ScopeAttribute = "scope" },
        ];

    /// <summary>
    /// Registers AzureRM-specific C# resource renderers.
    /// </summary>
    /// <param name="registry">The resource renderer registry to register with.</param>
    public void RegisterResourceRenderers(ResourceRendererRegistry registry)
    {
        registry.Register(new RoleAssignmentRenderer(_principalMapper, _scopeFormatter, _roleDefinitionResolver));
        registry.Register(new NsgRenderer());
        registry.Register(new FirewallNetworkRuleRenderer());
        registry.Register(new FirewallAppRuleRenderer());
        registry.Register(new FirewallPolicyRuleCollectionGroupRenderer());
    }

    /// <summary>
    /// Registers the AzureRM attribute change filter that suppresses Azure resource ID
    /// casing-only differences.
    /// </summary>
    /// <param name="registry">The attribute change filter registry to register with.</param>
    /// <remarks>
    /// The <see cref="AzureResourceIdCaseChangeFilter"/> is always registered here; the filter
    /// is only consulted by the core pipeline when <c>--ignore-case-changes</c> is active.
    /// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
    /// </remarks>
    public void RegisterAttributeChangeFilters(AttributeChangeFilterRegistry registry)
    {
        registry.Register(new AzureResourceIdCaseChangeFilter());
    }

    /// <summary>
    /// Registers AzureRM parent-child relationships for inline rendering.
    /// </summary>
    /// <param name="registry">The parent-child relationship registry to register with.</param>
    public void RegisterParentChildRelationships(IParentChildRelationshipRegistry registry)
    {
        // Virtual Network → Subnets
        registry.Register(new ParentChildRelationship
        {
            ParentResourceType = "azurerm_virtual_network",
            ChildResourceType = "azurerm_subnet",
            InlineAttributeName = "subnet",
            ChildReferenceAttribute = "virtual_network_name",
            ParentIdAttribute = "name",
            SharedScopeAttribute = "resource_group_name",
            ChildGroupLabel = "Subnets",
            SingularItemLabel = "subnet",
            PluralItemLabel = "subnets",
            TableColumns =
            [
                new ChildTableColumn("Name", "name"),
                new ChildTableColumn("Address Prefixes", "address_prefixes"),
                new ChildTableColumn("NSG", "nsg"),
                new ChildTableColumn("Delegation", "delegation"),
                new ChildTableColumn("Other", "other") { HideWhenEmpty = true }
            ],
            RowExtractor = new AzureRmSubnetRowExtractor(),
            DriftMatching = new DriftCollectionMatching(DriftCollectionKind.Objects)
        });

        // Route Table → Routes
        registry.Register(new ParentChildRelationship
        {
            ParentResourceType = "azurerm_route_table",
            ChildResourceType = "azurerm_route",
            InlineAttributeName = "route",
            ChildReferenceAttribute = "route_table_name",
            ParentIdAttribute = "name",
            SharedScopeAttribute = "resource_group_name",
            ChildGroupLabel = "Routes",
            SingularItemLabel = "route",
            PluralItemLabel = "routes",
            TableColumns =
            [
                new ChildTableColumn("Name", "name"),
                new ChildTableColumn("Address Prefix", "address_prefix"),
                new ChildTableColumn("Next Hop Type", "next_hop_type"),
                new ChildTableColumn("Next Hop Address", "next_hop_in_ip_address")
            ],
            RowExtractor = new AzureRmRouteRowExtractor(),
            DriftMatching = new DriftCollectionMatching(DriftCollectionKind.Objects)
        });

        // Network Security Group → Security Rules
        registry.Register(new ParentChildRelationship
        {
            ParentResourceType = "azurerm_network_security_group",
            ChildResourceType = "azurerm_network_security_rule",
            InlineAttributeName = "security_rule",
            ChildReferenceAttribute = "network_security_group_name",
            ParentIdAttribute = "name",
            SharedScopeAttribute = "resource_group_name",
            ChildGroupLabel = "Security Rules",
            SingularItemLabel = "security rule",
            PluralItemLabel = "security rules",
            TableColumns =
            [
                new ChildTableColumn("Name", "name"),
                new ChildTableColumn("Priority", "priority"),
                new ChildTableColumn("Direction", "direction"),
                new ChildTableColumn("Access", "access"),
                new ChildTableColumn("Protocol", "protocol"),
                new ChildTableColumn("Source Addresses", "source_addresses"),
                new ChildTableColumn("Source Ports", "source_ports"),
                new ChildTableColumn("Destination Addresses", "destination_addresses"),
                new ChildTableColumn("Destination Ports", "destination_ports"),
                new ChildTableColumn("Description", "description")
            ],
            RowExtractor = new AzureRmNetworkSecurityRuleRowExtractor(),
            DriftMatching = new DriftCollectionMatching(DriftCollectionKind.Objects)
        });

        // DNS Zone → DNS Records (public zone types)
        string[] dnsRecordTypes =
        [
            "azurerm_dns_a_record",
            "azurerm_dns_aaaa_record",
            "azurerm_dns_cname_record",
            "azurerm_dns_mx_record",
            "azurerm_dns_ns_record",
            "azurerm_dns_ptr_record",
            "azurerm_dns_srv_record",
            "azurerm_dns_txt_record",
            "azurerm_dns_caa_record"
        ];

        var dnsRecordExtractor = new AzureRmDnsRecordRowExtractor();
        ChildTableColumn[] dnsColumns =
        [
            new ChildTableColumn("Name", "name"),
            new ChildTableColumn("Type", "type"),
            new ChildTableColumn("TTL", "ttl"),
            new ChildTableColumn("Value", "value")
        ];

        foreach (var recordType in dnsRecordTypes)
        {
            registry.Register(new ParentChildRelationship
            {
                ParentResourceType = "azurerm_dns_zone",
                ChildResourceType = recordType,
                InlineAttributeName = null, // DNS records are always separate resources
                ChildReferenceAttribute = "zone_name",
                ParentIdAttribute = "name",
                SharedScopeAttribute = "resource_group_name",
                ChildGroupLabel = "DNS Records",
                SingularItemLabel = "DNS record",
                PluralItemLabel = "DNS records",
                TableColumns = dnsColumns,
                RowExtractor = dnsRecordExtractor
            });
        }

        // Private DNS Zone → Private DNS Records
        string[] privateDnsRecordTypes =
        [
            "azurerm_private_dns_a_record",
            "azurerm_private_dns_aaaa_record",
            "azurerm_private_dns_cname_record",
            "azurerm_private_dns_mx_record",
            "azurerm_private_dns_ptr_record",
            "azurerm_private_dns_srv_record",
            "azurerm_private_dns_txt_record"
        ];

        foreach (var recordType in privateDnsRecordTypes)
        {
            registry.Register(new ParentChildRelationship
            {
                ParentResourceType = "azurerm_private_dns_zone",
                ChildResourceType = recordType,
                InlineAttributeName = null, // DNS records are always separate resources
                ChildReferenceAttribute = "zone_name",
                ParentIdAttribute = "name",
                SharedScopeAttribute = "resource_group_name",
                ChildGroupLabel = "DNS Records",
                SingularItemLabel = "DNS record",
                PluralItemLabel = "DNS records",
                TableColumns = dnsColumns,
                RowExtractor = dnsRecordExtractor
            });
        }
    }

    /// <inheritdoc/>
    public Reporting.Networks.INetworkOwnerReader CreateNetworkOwnerReader() => new Networks.AzureRMNetworkOwnerReader();
}
