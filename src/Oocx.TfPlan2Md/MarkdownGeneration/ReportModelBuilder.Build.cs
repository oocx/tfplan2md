using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Stages;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Builds a ReportModel from a TerraformPlan.
/// </summary>
/// <remarks>
/// Related features: docs/features/020-custom-report-title/specification.md and docs/features/014-unchanged-values-cli-option/specification.md.
/// </remarks>
internal partial class ReportModelBuilder
{
    /// <summary>
    /// Builds a fully-populated report model from a parsed Terraform plan.
    /// </summary>
    /// <param name="plan">Terraform plan to transform into a report model.</param>
    /// <returns>A model containing change details, summaries, and optional custom title.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1502:Avoid excessive complexity",
        Justification = "Build remains the orchestration boundary while explicit report stages are extracted incrementally.")]
    public ReportModel Build(TerraformPlan plan)
    {
        // Share the marks first, so no stage or view shows a value that is sensitive on the other side (issue 173).
        if (!_showSensitive)
        {
            plan = SensitiveChildMarks.Share(SensitivePlanMarks.Share(plan), _parentChildRelationshipRegistry);
        }

        // Index plan resources before any formatting, so every stage resolves against this plan (feature 147).
        _resolvedProviderContributions?.Identity?.LoadPlan(plan, _resolvedProviderContributions, _showSensitive, _summaryNameAttributes);

        _configurationReferenceIndex.Clear();
        foreach (var (key, value) in ConfigurationReferenceResolver.BuildReferenceIndex(plan.Configuration))
        {
            _configurationReferenceIndex[key] = value;
        }

        var allChanges = (_resourceChangeStage ?? CreateResourceChangeStage())
            .Build(plan, _configurationReferenceIndex)
            .ToList();

        allChanges = (_attributeFilteringStage ?? CreateAttributeFilteringStage())
            .Build(allChanges)
            .ToList();

        var codeAnalysisReport = BuildCodeAnalysisReport(allChanges, plan);

        // CRITICAL: Calculate summary BEFORE parent-child merging.
        // Parent-child grouping is visual only and must NOT affect resource counts.
        // The summary must reflect actual Terraform changes (all resources).
        // Related feature: docs/features/068-parent-child-resource-grouping/specification.md
        var summary = (_summaryEnrichmentStage ?? CreateSummaryEnrichmentStage()).Build(allChanges);
        var hasActionableChanges = ReportAssemblyStage.HasAnyActionableChanges(allChanges);

        // Links between resources need every resource of the plan, also those that merging and filtering remove.
        var planResources = allChanges.ToList();

        // Now merge parent-child relationships (this removes children from allChanges for display)
        MergeParentChildRelationships(allChanges);

        // Filter merged changes for display (removes no-op resources and Azure ID case-only changes)
        // and normalize module addresses. Runs after merging to ensure visual grouping doesn't
        // affect which resources are displayed.
        var filteringResult = (_displayFilteringStage ?? CreateDisplayFilteringStage()).Build(allChanges);
        var displayChanges = filteringResult.DisplayChanges.ToList();
        var filteredResourceCount = filteringResult.FilteredResourceCount;

        // Build output models from the plan
        // Related feature: docs/features/097-terraform-outputs/specification.md
        var allOutputs = BuildOutputModels(plan);

        // Build plan-context models from Terraform 1.14+ fields
        // Related feature: docs/features/122-terraform-1-15-support/adr-002-h2-report-layout.md
        var planStatus = BuildPlanStatus(plan);
        var driftModels = BuildResourceDrift(plan, _configurationReferenceIndex, displayChanges);
        var relevantAttributes = BuildRelevantAttributes(plan);
        var uncorrelatedRelevantAttributes = BuildInlineRelevantAttributeAnnotations(allChanges, relevantAttributes);
        var otherActions = BuildActionInvocations(plan, allChanges, _showSensitive);

        var metadata = _metadataProvider.GetMetadata();
        return (_reportAssemblyStage ?? CreateReportAssemblyStage()).Build(
            new ReportAssemblyInput(
                Plan: plan,
                AllChanges: allChanges,
                DisplayChanges: displayChanges,
                AllOutputs: allOutputs,
                Summary: summary,
                CodeAnalysisReport: codeAnalysisReport,
                FilteredResourceCount: filteredResourceCount,
                ReportTitle: _reportTitle,
                Metadata: metadata,
                HideMetadata: _hideMetadata,
                ShowUnchangedValues: _showUnchangedValues,
                IgnoreAzureIdCaseChanges: _ignoreAzureIdCaseChanges,
                ShowSensitive: _showSensitive,
                RenderTarget: _renderTarget,
                DetailsDisplayMode: _detailsDisplayMode)
            {
                PlanStatus = planStatus,
                Drift = driftModels.Groups,
                CollectionDrift = driftModels.Collections,
                IgnoredDrift = driftModels.Ignored,
                ReadBackDrift = driftModels.ReadBack,
                AttentionDrift = driftModels.Attention,
                MatchedDrift = driftModels.Matched,
                RelevantAttributes = uncorrelatedRelevantAttributes,
                OtherActions = otherActions,
                Checks = CheckReportBuilder.Build(plan.Checks),
                HasActionableChanges = hasActionableChanges,
                PlanResources = planResources,
                NetworkNames = _networkNames?.Create(planResources, plan.PriorState) ?? Reporting.Networks.NetworkNames.None
            });
    }

    /// <summary>
    /// Builds a collision-safe resource lookup keyed by <see cref="ResourceChangeModel.Address"/>, preferring the
    /// live instance (<see cref="ResourceChangeModel.Deposed"/> is <c>null</c>) over deposed predecessors when both
    /// share the same address.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 7).
    /// </summary>
    /// <param name="changes">The candidate resource change models.</param>
    /// <returns>A dictionary mapping resource addresses to preferred models.</returns>
    private static System.Collections.Generic.Dictionary<string, ResourceChangeModel> BuildPreferredAddressLookup(
        System.Collections.Generic.IEnumerable<ResourceChangeModel> changes)
    {
        var lookup = new System.Collections.Generic.Dictionary<string, ResourceChangeModel>(System.StringComparer.Ordinal);
        foreach (var change in changes)
        {
            if (!lookup.TryGetValue(change.Address, out var existing)
                || (existing.Deposed is not null && change.Deposed is null))
            {
                lookup[change.Address] = change;
            }
        }

        return lookup;
    }
}
