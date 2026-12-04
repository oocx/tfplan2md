using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.RenderTargets;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Renders <c>azurerm_role_assignment</c> resources with enriched principal, role, and scope display,
/// and the ABAC condition in its own section.
/// Supports create, update, delete, and replace scenarios via <see cref="RoleAssignmentViewModelFactory"/>.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// Related feature: docs/features/159-abac-condition-display/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "The renderer joins the view model, the condition section and the shared details markup for one resource type.")]
internal sealed class RoleAssignmentRenderer : AzureRmDelegatingRenderer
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

        var viewModel = RoleAssignmentViewModelFactory.Build(
            change.ResourceChange,
            change.Action,
            change.AttributeChanges,
            _principalMapper,
            _scopeFormatter,
            _roleDefinitionResolver,
            excludeCondition: conditionInput.HasCondition);

        // Fall back to default renderer when the view model cannot produce meaningful content.
        if (viewModel.SmallAttributes.Count == 0 && viewModel.LargeAttributes.Count == 0 && conditionSection is null)
        {
            base.Render(writer, change, context);
            return;
        }

        WriteEnrichedDetailsOpen(writer, change, context, viewModel.SummaryText, conditionSection?.HasWarnings == true);

        // Render description as a plain paragraph before the attribute table, if present.
        if (!string.IsNullOrWhiteSpace(viewModel.Description))
        {
            writer.Raw(viewModel.Description + "\n\n");
        }

        RenderActionNotes(writer, change);

        if (viewModel.SmallAttributes.Count > 0)
        {
            RenderAttributeTable(writer, change, viewModel);
            writer.BlankLine();
        }

        if (conditionSection is not null)
        {
            ConditionSectionRenderer.Render(writer, conditionSection, context);
        }

        writer.BlankLine();
        writer.DetailsClose();
        writer.BlankLine();
    }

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

    /// <summary>
    /// Writes the opening details tag with an enriched summary line that appends role-assignment-specific
    /// "principal → role on scope" text to the generic action/type/name summary.
    /// Related feature: docs/features/107-remove-scriban/specification.md.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">The resource change model providing generic summary and finding data.</param>
    /// <param name="context">The render context providing display mode settings.</param>
    /// <param name="summaryText">Role-assignment-specific enriched summary fragment produced by the view model factory.</param>
    /// <param name="hasConditionWarnings">Whether the condition section shows warnings, which opens the resource in auto mode (W6).</param>
    private static void WriteEnrichedDetailsOpen(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context, string? summaryText, bool hasConditionWarnings)
    {
        // Build the base prefix from scratch rather than using change.SummaryHtml, because
        // SummaryHtml for role assignments may already include provider-specific content
        // (e.g. Azure resource name badge, change-count badges) that is not part of the
        // plain action/type/name prefix the snapshot expects.
        var baseSummary = $"{change.ActionSymbol} {MarkdownHelpers.EscapeMarkdown(change.Type)} <b>{MarkdownHelpers.FormatCodeSummary(change.NameWithInstanceSuffix)}</b>";
        var enrichedSummary = !string.IsNullOrWhiteSpace(summaryText)
            ? $"{baseSummary} — {summaryText}"
            : baseSummary;

        var detailsTag = context.DetailsDisplayMode switch
        {
            DetailsDisplayMode.Open => "<details open",
            DetailsDisplayMode.Closed => "<details",
            _ => change.CodeAnalysisFindings.Count > 0 || hasConditionWarnings ? "<details open" : "<details"
        };

        writer.Raw(detailsTag + DetailsStyle + ">\n");
        writer.Raw("<summary>");
        writer.Raw(enrichedSummary);
        writer.Raw("</summary>\n");
        writer.Raw("<br>\n\n");
    }
}
