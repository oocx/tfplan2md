// Baseline suppression for code-quality metrics rollout.
// Related feature: docs/features/046-code-quality-metrics-enforcement/.
#pragma warning disable CA1506

using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.CodeAnalysis;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzApi;
using Oocx.TfPlan2Md.Providers.AzureAD;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Providers.MsGraph;
using Oocx.TfPlan2Md.Reporting.Drift;

namespace Oocx.TfPlan2Md;

/// <summary>
/// Composes application services using Pure Dependency Injection.
/// Centralizes object graph construction and eliminates constructor-based DI container coupling.
/// Related ADR: docs/adr-006-dependency-injection.md.
/// </summary>
internal sealed class CompositionRoot(CliOptions options)
{
    /// <summary>
    /// Creates a diagnostic context when debug mode is enabled.
    /// </summary>
    /// <returns>A diagnostic context when debug is enabled; otherwise <c>null</c>.</returns>
    internal DiagnosticContext? CreateDiagnosticContext()
    {
        return options.Debug ? new DiagnosticContext() : null;
    }

    /// <summary>
    /// Creates the Terraform plan parser.
    /// </summary>
    /// <returns>A new parser instance.</returns>
    internal TerraformPlanParser CreateParser()
    {
        return new TerraformPlanParser();
    }

    /// <summary>
    /// Creates the principal mapper for Azure role assignment resolution.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for troubleshooting.</param>
    /// <returns>A configured principal mapper instance.</returns>
    internal PrincipalMapper CreatePrincipalMapper(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new PrincipalMapper(
            mappingResult.Principals,
            mappingResult.PrincipalTypes,
            diagnostics);
    }

    /// <summary>
    /// Creates the Azure entity mapper for subscription, management group, and tenant resolution.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for troubleshooting.</param>
    /// <returns>A configured entity mapper instance.</returns>
    internal AzureEntityMapper CreateEntityMapper(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new AzureEntityMapper(
            mappingResult.Subscriptions,
            mappingResult.ManagementGroups,
            mappingResult.Tenants,
            diagnostics);
    }

    /// <summary>
    /// Creates the Azure DevOps user mapper for user ID resolution.
    /// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for troubleshooting.</param>
    /// <returns>A configured Azure DevOps user mapper instance.</returns>
    internal AzdoUserMapper CreateAzdoUserMapper(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new AzdoUserMapper(mappingResult.AzdoUsers, diagnostics);
    }

    /// <summary>
    /// Creates the Azure DevOps group mapper for group descriptor resolution.
    /// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for troubleshooting.</param>
    /// <returns>A configured Azure DevOps group mapper instance.</returns>
    internal AzdoGroupMapper CreateAzdoGroupMapper(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new AzdoGroupMapper(mappingResult.AzdoGroups, diagnostics);
    }

    /// <summary>
    /// Creates the Azure DevOps project mapper for project ID resolution.
    /// Related feature: docs/features/085-azdo-principal-mapping/specification.md.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for troubleshooting.</param>
    /// <returns>A configured Azure DevOps project mapper instance.</returns>
    internal AzdoProjectMapper CreateAzdoProjectMapper(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new AzdoProjectMapper(mappingResult.AzdoProjects, diagnostics);
    }

    /// <summary>
    /// Creates the Azure DevOps repository mapper for repository ID resolution.
    /// Related feature: docs/features/096-azdo-repo-mapping-and-icons/specification.md.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for troubleshooting.</param>
    /// <returns>A configured Azure DevOps repository mapper instance.</returns>
    internal AzdoRepositoryMapper CreateAzdoRepositoryMapper(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new AzdoRepositoryMapper(mappingResult.AzdoRepositories, diagnostics);
    }

    /// <summary>
    /// Creates the enriched Azure scope formatter.
    /// </summary>
    /// <param name="entityMapper">The entity mapper for resolving Azure entities.</param>
    /// <returns>A configured scope formatter instance.</returns>
    internal EnrichedAzureScopeFormatter CreateScopeFormatter(AzureEntityMapper entityMapper)
    {
        return new EnrichedAzureScopeFormatter(entityMapper);
    }

    /// <summary>
    /// Creates the run-scoped Azure role definition resolver.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <param name="diagnostics">Optional diagnostic context for failed role resolution tracking.</param>
    /// <returns>A configured role definition resolver instance.</returns>
    internal IRoleDefinitionResolver CreateRoleDefinitionResolver(
        AzureMappingFileResult mappingResult,
        DiagnosticContext? diagnostics)
    {
        return new AzureRoleDefinitionResolver(mappingResult.Roles, diagnostics);
    }

    /// <summary>
    /// Creates the Microsoft Graph app role resolver for app role assignment resolution.
    /// Related feature: docs/features/116-azuread-app-role-assignment/specification.md.
    /// </summary>
    /// <returns>A resolver for Microsoft Graph app role GUIDs.</returns>
    internal IAppRoleResolver CreateAppRoleResolver()
    {
        return MicrosoftGraphAppRoleResolver.CreateBuiltIn();
    }

    /// <summary>
    /// Creates and configures the provider registry with all supported Terraform providers.
    /// Registers AzApi, AzureAD, AzureRM, and AzureDevOps modules.
    /// </summary>
    /// <param name="principalMapper">The principal mapper for role assignment resolution.</param>
    /// <param name="scopeFormatter">The scope formatter for Azure resource scopes.</param>
    /// <param name="entityMapper">The mapper for tenant and management group display names.</param>
    /// <param name="roleDefinitionResolver">The resolver for Azure role definition display names.</param>
    /// <param name="azdoUserMapper">The mapper for Azure DevOps user display names.</param>
    /// <param name="azdoGroupMapper">The mapper for Azure DevOps group display names.</param>
    /// <param name="azdoProjectMapper">The mapper for Azure DevOps project display names.</param>
    /// <param name="azdoRepositoryMapper">The mapper for Azure DevOps repository display names.</param>
    /// <param name="appRoleResolver">The resolver for Microsoft Graph app role GUIDs.</param>
    /// <returns>A configured provider registry with all modules registered.</returns>
    internal ProviderRegistry CreateProviderRegistry(
        IPrincipalMapper principalMapper,
        EnrichedAzureScopeFormatter scopeFormatter,
        AzureEntityMapper entityMapper,
        IRoleDefinitionResolver roleDefinitionResolver,
        AzdoUserMapper azdoUserMapper,
        AzdoGroupMapper azdoGroupMapper,
        AzdoProjectMapper azdoProjectMapper,
        AzdoRepositoryMapper azdoRepositoryMapper,
        IAppRoleResolver appRoleResolver)
    {
        var registry = new ProviderRegistry();
        var largeValueFormat = ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(options.RenderTarget);

        registry.RegisterProvider(new AzApiModule(scopeFormatter, entityMapper, principalMapper, roleDefinitionResolver));
        registry.RegisterProvider(new AzureADModule(entityMapper, principalMapper, appRoleResolver));
        registry.RegisterProvider(new AzureRMModule(
            largeValueFormat: largeValueFormat,
            principalMapper: principalMapper,
            scopeFormatter: scopeFormatter,
            entityMapper: entityMapper,
            roleDefinitionResolver: roleDefinitionResolver));
        registry.RegisterProvider(new AzureDevOpsModule(
            entityMapper: entityMapper,
            azdoUserMapper: azdoUserMapper,
            azdoGroupMapper: azdoGroupMapper,
            azdoProjectMapper: azdoProjectMapper,
            azdoRepositoryMapper: azdoRepositoryMapper));
        registry.RegisterProvider(new MsGraphModule());

        return registry;
    }

    /// <summary>
    /// Creates the run-scoped identity resolution services: mapping file sections first, then plan resources, then the
    /// built-in Microsoft Entra catalogs. With <c>--no-resolve-guids</c> the services resolve (for
    /// <c>--unresolved-guids</c>) but the report keeps the formats from before feature 147.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md.
    /// </summary>
    /// <param name="mappingResult">The Azure mapping data loaded from file.</param>
    /// <returns>The identity services.</returns>
    internal IdentityServices CreateIdentityServices(AzureMappingFileResult mappingResult)
    {
        return AzureIdentityServicesFactory.Create(mappingResult, enabled: !options.NoResolveGuids);
    }

    /// <summary>
    /// Creates the centralized provider contribution set used by composition code.
    /// </summary>
    /// <param name="providerRegistry">The provider registry containing registered providers.</param>
    /// <returns>A contribution set that can build provider-specific registries on demand.</returns>
    internal ProviderContributionSet CreateProviderContributionSet(ProviderRegistry providerRegistry)
    {
        return providerRegistry.CreateContributionSet();
    }

    /// <summary>
    /// Creates the report model builder with all required dependencies.
    /// </summary>
    /// <param name="valueFormatterRegistry">The value formatter registry for resource summaries.</param>
    /// <param name="principalMapper">The principal mapper for role assignment resolution.</param>
    /// <param name="providerRegistry">The provider registry for module-specific formatting.</param>
    /// <param name="providerContributionSet">The centralized provider contribution set.</param>
    /// <param name="codeAnalysisInput">Optional code analysis results to include in the report.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for resource icons.</param>
    /// <param name="entityMapper">The names of the subscriptions, or <c>null</c>.</param>
    /// <returns>A configured report model builder instance.</returns>
    internal ReportModelBuilder CreateReportModelBuilder(
        ValueFormatterRegistry valueFormatterRegistry,
        IPrincipalMapper principalMapper,
        ProviderRegistry providerRegistry,
        ProviderContributionSet providerContributionSet,
        CodeAnalysisInput? codeAnalysisInput,
        IconProviderRegistry iconProviderRegistry,
        AzureEntityMapper? entityMapper = null)
    {
        return new ReportModelBuilder(
            options: new ReportModelBuilderOptions(
                ShowSensitive: options.ShowSensitive,
                ShowUnchangedValues: options.ShowUnchangedValues,
                RenderTarget: options.RenderTarget,
                ReportTitle: options.ReportTitle,
                HideMetadata: options.HideMetadata,
                DetailsDisplayMode: options.DetailsDisplayMode,
                IgnoreAzureIdCaseChanges: options.IgnoreAzureIdCaseChanges,
                DriftDisplayMode: options.DriftDisplayMode,
                SummaryNameAttributes: options.SummaryNameAttributes,
                HideUnchangedOutputs: options.HideUnchangedOutputs,
                DriftIgnoreRules: CreateDriftIgnoreRules()),
            services: new ReportModelBuilderServices(
                SummaryBuilder: new ResourceSummaryBuilder(valueFormatterRegistry),
                PrincipalMapper: principalMapper,
                ProviderRegistry: providerRegistry,
                ProviderContributions: providerContributionSet,
                CodeAnalysisInput: codeAnalysisInput,
                IconProviderRegistry: iconProviderRegistry,
                AttributeChangeFilterRegistry: providerContributionSet.CreateAttributeChangeFilterRegistry(),
                NetworkNames: CreateNetworkNames(providerContributionSet, entityMapper)));
    }

    /// <summary>
    /// Creates the source of the names of networks and addresses, and reads the mapping file.
    /// Related feature: docs/features/171-html-output/specification-network-names.md.
    /// </summary>
    /// <param name="providerContributionSet">The providers, which know the resources with addresses.</param>
    /// <param name="entityMapper">The names of the subscriptions, or <c>null</c>.</param>
    /// <returns>The source, or <c>null</c> when the names are off. The mapping file is not read then.</returns>
    internal Reporting.Networks.NetworkNameSource? CreateNetworkNames(ProviderContributionSet providerContributionSet, AzureEntityMapper? entityMapper)
        => options.NoNetworkNames
            ? null
            : new Reporting.Networks.NetworkNameSource(
                NetworkMappingFile.Load(options.NetworkMappingFile, entityMapper, Console.Error),
                Path.GetFileName(options.NetworkMappingFile),
                providerContributionSet.Providers.OfType<INetworkOwnerProvider>().Select(provider => provider.CreateNetworkOwnerReader()).ToList(),
                RecordsUsage: options.Debug);

    /// <summary>
    /// Builds the drift ignore rules in note order: command-line rules in the order given, then each file's rules in
    /// file order, with the files in the order given. A repeated rule keeps its first position.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3, Combining sources).
    /// </summary>
    /// <returns>The rule set; empty when no rule source was given.</returns>
    /// <exception cref="DriftIgnoreFileException">Thrown when a rules file is missing, unreadable or invalid.</exception>
    internal DriftIgnoreRuleSet CreateDriftIgnoreRules()
    {
        if (options.DriftIgnoreRules.Count == 0 && options.DriftIgnoreFiles.Count == 0)
        {
            return DriftIgnoreRuleSet.Empty;
        }

        // Command-line rules were validated by CliParser, so parsing cannot fail here.
        var commandLineRules = options.DriftIgnoreRules
            .Select(text => DriftIgnoreRule.TryParse(text, out var rule) ? rule : throw new InvalidOperationException($"Unvalidated drift ignore rule '{text}'."));
        var fileRules = options.DriftIgnoreFiles.SelectMany(DriftIgnoreFileReader.Read);
        return DriftIgnoreRuleSet.Create(commandLineRules.Concat(fileRules));
    }

    /// <summary>
    /// Creates the markdown renderer with all required dependencies.
    /// </summary>
    /// <param name="diagnosticContext">Optional diagnostic context for troubleshooting.</param>
    /// <param name="providerRegistry">The provider registry for module-specific rendering.</param>
    /// <param name="providerContributionSet">The centralized provider contribution set.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for value rendering.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for resource icons.</param>
    /// <returns>A configured markdown renderer instance.</returns>
    internal MarkdownRenderer CreateMarkdownRenderer(
        DiagnosticContext? diagnosticContext,
        ProviderRegistry providerRegistry,
        ProviderContributionSet providerContributionSet,
        ValueFormatterRegistry valueFormatterRegistry,
        IconProviderRegistry iconProviderRegistry)
    {
        return new MarkdownRenderer(
            diagnosticContext,
            providerRegistry,
            providerContributions: providerContributionSet,
            valueFormatterRegistry,
            iconProviderRegistry);
    }

    /// <summary>
    /// Creates the HTML report renderer, only when an HTML output is requested, so markdown-only runs compose nothing
    /// of the HTML side.
    /// Related feature: docs/features/171-html-output/architecture.md (§3.4, Composition).
    /// </summary>
    /// <param name="providerContributionSet">The provider contributions: the HTML views, and the renderers that format summary lines.</param>
    /// <param name="valueFormatterRegistry">The value formatters, which the HTML report shares with the markdown report.</param>
    /// <param name="iconProviderRegistry">The icon providers.</param>
    /// <returns>The HTML renderer, or <c>null</c> when no output is HTML.</returns>
    internal HtmlReportRenderer? CreateHtmlReportRenderer(
        ProviderContributionSet providerContributionSet,
        ValueFormatterRegistry valueFormatterRegistry,
        IconProviderRegistry iconProviderRegistry)
    {
        if (!options.OutputJobs.Any(job => job.Format == OutputFormat.Html))
        {
            return null;
        }

        var renderers = providerContributionSet.CreateResourceRendererRegistry();
        var views = providerContributionSet.Providers
            .OfType<IHtmlResourceViewProvider>()
            .SelectMany(provider => provider.CreateHtmlResourceViews())
            .ToList();
        var insightProviders = providerContributionSet.Providers.OfType<IHtmlInsightProvider>().ToList();
        return new HtmlReportRenderer(
            new ValueDisplayFormatter(valueFormatterRegistry, iconProviderRegistry, renderers),
            views,
            HtmlInsights.Create(
                options.HtmlViews,
                insightProviders.SelectMany(provider => provider.CreateValueExplainers()),
                insightProviders.SelectMany(provider => provider.CreatePreviewRelations()),
                insightProviders.SelectMany(provider => provider.CreateReviewNoteSources()),
                insightProviders.SelectMany(provider => provider.CreateSections())));
    }

    /// <summary>
    /// Creates code analysis input from CLI options.
    /// Loads SARIF results and parses severity thresholds.
    /// </summary>
    /// <returns>Code analysis input when SARIF patterns are provided; otherwise <c>null</c>.</returns>
    internal CodeAnalysisInput? CreateCodeAnalysisInput()
    {
        if (options.CodeAnalysisResultsPatterns.Count == 0)
        {
            return null;
        }

        var loader = new CodeAnalysisLoader(new SarifParser());
        var loadResult = loader.Load(options.CodeAnalysisResultsPatterns);
        var minimumLevel = CodeAnalysisSeverityParser.ParseOptional(options.CodeAnalysisMinimumLevel);
        var failOnLevel = CodeAnalysisSeverityParser.ParseOptional(options.FailOnStaticCodeAnalysisErrorsLevel);

        return new CodeAnalysisInput
        {
            Model = loadResult.Model,
            Warnings = loadResult.Warnings,
            MinimumLevel = minimumLevel,
            FailOnLevel = failOnLevel
        };
    }

    /// <summary>
    /// Composes all application services in the correct dependency order.
    /// This is the main entry point for service composition.
    /// </summary>
    /// <returns>A fully composed set of application services ready for use.</returns>
    internal ApplicationServices ComposeServices()
    {
        // Create diagnostic context first (used by many subsequent services)
        var diagnosticContext = CreateDiagnosticContext();

        // Create parser (no dependencies)
        var parser = CreateParser();

        // Create code analysis input (independent of other services)
        var codeAnalysisInput = CreateCodeAnalysisInput();

        // Load Azure mapping file and build run-scoped Azure lookup services
        var mappingResult = AzureMappingFileLoader.Load(options.PrincipalMappingFile, diagnosticContext);
        var roleDefinitionResolver = CreateRoleDefinitionResolver(mappingResult, diagnosticContext);

        // Create app role resolver for Microsoft Graph permissions
        var appRoleResolver = CreateAppRoleResolver();

        // Create Azure-specific mappers and formatters
        var principalMapper = CreatePrincipalMapper(mappingResult, diagnosticContext);
        var entityMapper = CreateEntityMapper(mappingResult, diagnosticContext);
        var scopeFormatter = CreateScopeFormatter(entityMapper);

        // Create Azure DevOps-specific mappers
        var azdoUserMapper = CreateAzdoUserMapper(mappingResult, diagnosticContext);
        var azdoGroupMapper = CreateAzdoGroupMapper(mappingResult, diagnosticContext);
        var azdoProjectMapper = CreateAzdoProjectMapper(mappingResult, diagnosticContext);
        var azdoRepositoryMapper = CreateAzdoRepositoryMapper(mappingResult, diagnosticContext);

        // Create provider registry and dependent registries
        var providerRegistry = CreateProviderRegistry(
            principalMapper,
            scopeFormatter,
            entityMapper,
            roleDefinitionResolver,
            azdoUserMapper,
            azdoGroupMapper,
            azdoProjectMapper,
            azdoRepositoryMapper,
            appRoleResolver);
        providerRegistry.Identity = CreateIdentityServices(mappingResult);
        scopeFormatter.Identity = providerRegistry.Identity;
        var providerContributionSet = CreateProviderContributionSet(providerRegistry);
        var valueFormatterRegistry = providerContributionSet.CreateValueFormatterRegistry();
        var iconProviderRegistry = providerContributionSet.CreateIconProviderRegistry();

        // Create model builder and renderer
        var modelBuilder = CreateReportModelBuilder(
            valueFormatterRegistry,
            principalMapper,
            providerRegistry,
            providerContributionSet,
            codeAnalysisInput,
            iconProviderRegistry,
            entityMapper);

        var renderer = CreateMarkdownRenderer(
            diagnosticContext,
            providerRegistry,
            providerContributionSet,
            valueFormatterRegistry,
            iconProviderRegistry);

        return new ApplicationServices(
            Parser: parser,
            ModelBuilder: modelBuilder,
            Renderer: renderer,
            DiagnosticContext: diagnosticContext,
            CodeAnalysisInput: codeAnalysisInput,
            Identity: providerRegistry.Identity,
            HtmlRenderer: CreateHtmlReportRenderer(providerContributionSet, valueFormatterRegistry, iconProviderRegistry));
    }
}

/// <summary>
/// Contains the fully composed application services ready for workflow execution.
/// Returned by <see cref="CompositionRoot.ComposeServices"/>.
/// </summary>
internal sealed record ApplicationServices(
    TerraformPlanParser Parser,
    ReportModelBuilder ModelBuilder,
    MarkdownRenderer Renderer,
    DiagnosticContext? DiagnosticContext,
    CodeAnalysisInput? CodeAnalysisInput,
    MarkdownGeneration.Identity.IdentityServices? Identity = null,
    HtmlReportRenderer? HtmlRenderer = null);

#pragma warning restore CA1506
