using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzApi.Renderers;

namespace Oocx.TfPlan2Md.Providers.AzApi;

/// <summary>
/// Provider module for Azure API (azapi) resources.
/// Related feature: docs/features/047-provider-code-separation/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Provider module implements multiple narrow capability interfaces (IProvider, IValueFormatterProvider, IIconRegistrationProvider) for contribution model. This design reduces overall coupling by removing need for a single monolithic interface.")]
internal sealed class AzApiModule : IProvider, IValueFormatterProvider, IIconRegistrationProvider, IResourceRendererProvider, IAttributeChangeFilterProvider, IHtmlResourceViewProvider, INetworkOwnerProvider
{
    /// <summary>
    /// Optional formatter for enriched Azure scope display.
    /// </summary>
    private readonly EnrichedAzureScopeFormatter? _scopeFormatter;

    /// <summary>
    /// Optional mapper for tenant and management group display names.
    /// </summary>
    private readonly AzureEntityMapper? _entityMapper;

    /// <summary>
    /// Optional run-scoped principal mapper for GUIDs in role assignment conditions.
    /// </summary>
    private readonly IPrincipalMapper? _principalMapper;

    /// <summary>
    /// Optional run-scoped role resolver for GUIDs in role assignment conditions, so failed lookups reach <c>--debug</c>.
    /// </summary>
    private readonly IRoleDefinitionResolver? _roleDefinitionResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzApiModule"/> class.
    /// </summary>
    /// <param name="scopeFormatter">Optional formatter for enriched Azure scope display.</param>
    /// <param name="entityMapper">Optional mapper for tenant and management group display names.</param>
    /// <param name="principalMapper">Optional principal mapper for role assignment conditions.</param>
    /// <param name="roleDefinitionResolver">Optional role resolver for role assignment conditions.</param>
    public AzApiModule(
        EnrichedAzureScopeFormatter? scopeFormatter = null,
        AzureEntityMapper? entityMapper = null,
        IPrincipalMapper? principalMapper = null,
        IRoleDefinitionResolver? roleDefinitionResolver = null)
    {
        _scopeFormatter = scopeFormatter;
        _entityMapper = entityMapper;
        _principalMapper = principalMapper;
        _roleDefinitionResolver = roleDefinitionResolver;
    }

    /// <summary>
    /// Gets the unique name of this Terraform provider.
    /// </summary>
    public string ProviderName => "azapi";

    /// <summary>
    /// Gets the embedded resource prefix for this provider's templates.
    /// </summary>
    public string TemplateResourcePrefix => "Oocx.TfPlan2Md.Providers.AzApi.Templates.";

    /// <summary>
    /// Registers AzApi-specific resource view model factories.
    /// </summary>
    /// <param name="registry">The factory registry to register with.</param>
    public void RegisterFactories(MarkdownGeneration.Models.IResourceViewModelFactoryRegistry registry)
    {
        // AzApi provider currently uses generic resource handling
        // No custom factories needed at this time
    }

    /// <summary>
    /// Registers AzApi-specific value formatters.
    /// </summary>
    /// <param name="registry">The value formatter registry to register with.</param>
    public void RegisterValueFormatters(ValueFormatterRegistry registry)
    {
        registry.Register(
            new MatchPattern("(^azapi$|.*/azapi$)", null, null, null),
            new AzureResourceIdFormatter(_scopeFormatter));

        if (_entityMapper is not null)
        {
            AzureValueFormatterRegistration.RegisterTenantAndManagementGroup(
                registry,
                "(^azapi$|.*/azapi$)",
                _entityMapper);
        }
    }

    /// <summary>
    /// Registers AzApi-specific icon providers.
    /// </summary>
    /// <param name="registry">The icon provider registry to register with.</param>
    public void RegisterIconProviders(IconProviderRegistry registry)
    {
        var resourceName = "Oocx.TfPlan2Md.Providers.Shared.Icons.azure-common-icons.json";
        registry.Register(new MatchPattern("(^azapi$|.*/azapi$)", null, null, null), FileBasedIconProvider.ForResource(resourceName));
    }

    /// <summary>
    /// Registers AzApi-specific C# resource renderers.
    /// </summary>
    /// <param name="registry">The resource renderer registry to register with.</param>
    public void RegisterResourceRenderers(ResourceRendererRegistry registry)
    {
        registry.Register(new AzApiResourceRenderer(_principalMapper, _roleDefinitionResolver));
        registry.Register(new AzApiUpdateResourceRenderer());
        registry.Register(new AzApiOutputValuesRenderer());
    }

    /// <summary>
    /// Creates the AzApi HTML views (docs/features/171-html-output/architecture.md §3.7 step 4).
    /// </summary>
    /// <returns>The views.</returns>
    public IEnumerable<HtmlGeneration.Views.IHtmlResourceView> CreateHtmlResourceViews()
        => Html.AzApiHtmlView.CreateAll(
            _roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn(),
            _principalMapper ?? new NullPrincipalMapper(),
            _scopeFormatter);

    /// <summary>
    /// Registers AzApi-specific attribute change filters.
    /// </summary>
    /// <param name="registry">The attribute change filter registry to register with.</param>
    public void RegisterAttributeChangeFilters(AttributeChangeFilterRegistry registry)
    {
        registry.Register(new AzApiResourceIdCaseChangeFilter());
    }

    /// <inheritdoc/>
    public Reporting.Networks.INetworkOwnerReader CreateNetworkOwnerReader() => new AzApiNetworkOwnerReader();
}
