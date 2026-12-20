using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Renders <c>azurerm_role_assignment</c> resources by composing enriched principal, role, scope,
/// and ABAC condition presentation onto <see cref="DefaultResourceRenderer"/> so large non-condition attributes,
/// extra fields, tags, findings, inline annotations, and Terraform 1.14 actions are never dropped.
/// Related features: docs/features/107-remove-scriban/specification.md, docs/features/159-abac-condition-display/specification.md,
/// docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Composes RoleAssignment view model and ABAC condition section onto DefaultResourceRenderer.")]
internal sealed class RoleAssignmentRenderer : AzureRmDelegatingRenderer, ISummaryDetailsSource
{
    /// <summary>Mapper used for principal display name resolution.</summary>
    private readonly IPrincipalMapper _principalMapper;

    /// <summary>Optional scope formatter for enriched Azure scope display names.</summary>
    private readonly EnrichedAzureScopeFormatter? _scopeFormatter;

    /// <summary>Resolver used to format Azure role definition names for the current run.</summary>
    private readonly IRoleDefinitionResolver _roleDefinitionResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleAssignmentRenderer"/> class.
    /// </summary>
    public RoleAssignmentRenderer()
        : this(new NullPrincipalMapper())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleAssignmentRenderer"/> class.
    /// </summary>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    /// <param name="scopeFormatter">Optional formatter for scope display enrichment.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for role definition names.</param>
    public RoleAssignmentRenderer(
        IPrincipalMapper principalMapper,
        EnrichedAzureScopeFormatter? scopeFormatter = null,
        IRoleDefinitionResolver? roleDefinitionResolver = null)
        : base("azurerm_role_assignment")
    {
        _principalMapper = principalMapper;
        _scopeFormatter = scopeFormatter;
        _roleDefinitionResolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        if (change.ResourceChange is null)
        {
            base.Render(writer, change, context);
            return;
        }

        // The condition section is built first: its warnings decide whether the resource opens (W6).
        var conditionInput = RoleAssignmentConditionInput.Create(change);
        var conditionSection = conditionInput.HasCondition
            ? ConditionSectionBuilder.Build(conditionInput, context, _roleDefinitionResolver, _principalMapper)
            : null;

        // The view reads the masked state, so sensitive values show as (sensitive) in place; the condition section reads
        // the raw condition and masks a sensitive one itself (docs/issues/167-rendering-fixes/analysis.md, scope D).
        var viewModel = RoleAssignmentViewModelFactory.Build(
            change.MaskedResourceChange()!,
            change.Action,
            change.AttributeChanges,
            _principalMapper,
            _scopeFormatter,
            _roleDefinitionResolver,
            excludeCondition: conditionInput.HasCondition,
            valueFormatterRegistry: context.ValueFormatterRegistry,
            iconProviderRegistry: context.IconProviderRegistry);

        if (viewModel.SmallAttributes.Count == 0 && viewModel.LargeAttributes.Count == 0 && conditionSection is null)
        {
            base.Render(writer, change, context);
            return;
        }

        var smallAttributeNames = viewModel.SmallAttributes
            .Select(attr => attr.Name)
            .ToHashSet(StringComparer.Ordinal);
        var hasSmallParagraphDescription = !viewModel.IsDescriptionLarge && !string.IsNullOrWhiteSpace(viewModel.Description);
        var renderedCustomContent = viewModel.SmallAttributes.Count > 0 || conditionSection is not null || hasSmallParagraphDescription;

        var composedRenderer = new DefaultResourceRenderer(new DefaultResourceRendererOptions
        {
            ResolveSummary = (model, _) => BuildEnrichedSummary(model, viewModel.SummaryText),
            ShouldOpenDetails = (_, _) => conditionSection?.HasWarnings == true,
            RenderPreTableSection = (w, model, _) =>
            {
                if (hasSmallParagraphDescription)
                {
                    w.Raw(viewModel.Description + "\n\n");
                }

                if (viewModel.SmallAttributes.Count > 0)
                {
                    RenderAttributeTable(w, model, viewModel);
                    w.BlankLine();
                }
            },
            RenderAdditionalSection = (w, _, ctx) =>
            {
                if (conditionSection is not null)
                {
                    ConditionSectionRenderer.Render(w, conditionSection, ctx);
                }
            },
            ExcludePath = (_, _, path) =>
                (conditionInput.HasCondition && IsConditionPath(path))
                || smallAttributeNames.Contains(path),
            SuppressNoChangesMessage = (_, _) => renderedCustomContent
        });

        composedRenderer.Render(writer, change, context);
    }

    /// <inheritdoc/>
    public string? BuildSummaryDetails(ResourceChangeModel change, ValueFormatterRegistry values, IconProviderRegistry? icons)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.MaskedResourceChange() is not { } masked)
        {
            return null;
        }

        var viewModel = RoleAssignmentViewModelFactory.Build(
            masked,
            change.Action,
            change.AttributeChanges,
            _principalMapper,
            _scopeFormatter,
            _roleDefinitionResolver,
            excludeCondition: RoleAssignmentConditionInput.Create(change).HasCondition,
            valueFormatterRegistry: values,
            iconProviderRegistry: icons);
        return string.IsNullOrWhiteSpace(viewModel.SummaryText) ? null : viewModel.SummaryText;
    }

    /// <summary>
    /// Builds the enriched summary line combining base action/type/name with principal → role on scope context.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="summaryText">Role assignment summary suffix produced by the view model factory.</param>
    /// <returns>The formatted HTML summary string.</returns>
    private static string BuildEnrichedSummary(ResourceChangeModel change, string? summaryText)
    {
        var baseSummary = MarkdownGeneration.Helpers.ResourceSummaryHtmlBuilder.BuildSummaryPrefix(change);
        return !string.IsNullOrWhiteSpace(summaryText)
            ? $"{baseSummary} — {summaryText}"
            : baseSummary;
    }

    /// <summary>
    /// Determines whether a path refers to the condition or condition_version attributes consumed by the condition section.
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <returns><c>true</c> for condition attributes; otherwise <c>false</c>.</returns>
    private static bool IsConditionPath(string path)
        => string.Equals(path, AzureRoleAssignmentAttributes.Condition, StringComparison.Ordinal)
        || string.Equals(path, AzureRoleAssignmentAttributes.ConditionVersion, StringComparison.Ordinal);

    /// <summary>
    /// Writes the attribute table: before and after columns for update and replace, one value column otherwise.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">The resource change.</param>
    /// <param name="viewModel">The view model with the rows.</param>
    private static void RenderAttributeTable(MarkdownWriter writer, ResourceChangeModel change, RoleAssignmentViewModel viewModel)
    {
        var isDeleteOrForget = string.Equals(change.Action, "delete", StringComparison.OrdinalIgnoreCase)
            || string.Equals(change.Action, "forget", StringComparison.OrdinalIgnoreCase);
        var isUpdateOrReplace = !string.Equals(change.Action, "create", StringComparison.OrdinalIgnoreCase) && !isDeleteOrForget;

        if (isUpdateOrReplace)
        {
            writer.Raw("| Attribute | Before | After |\n");
            writer.Raw("| ----------- | -------- | ------- |\n");
            foreach (var attr in viewModel.SmallAttributes)
            {
                writer.TableRow([MarkdownHelpers.EscapeMarkdown(attr.Name), string.IsNullOrWhiteSpace(attr.Before) ? "-" : attr.Before, attr.After ?? string.Empty]);
            }

            return;
        }

        writer.Raw("| Attribute | Value |\n");
        writer.Raw("| ----------- | ------- |\n");
        foreach (var attr in viewModel.SmallAttributes)
        {
            var value = isDeleteOrForget ? attr.Before : attr.After;
            writer.TableRow([MarkdownHelpers.EscapeMarkdown(attr.Name), value ?? string.Empty]);
        }
    }
}
