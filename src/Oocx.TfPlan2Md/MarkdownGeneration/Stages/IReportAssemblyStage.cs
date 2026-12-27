using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Pipeline stage that assembles the final report model from precomputed inputs.
/// </summary>
/// <remarks>
/// Related features:
/// - docs/features/057-terraform-import-moved-blocks/specification.md.
/// - docs/features/097-terraform-outputs/specification.md.
/// </remarks>
internal interface IReportAssemblyStage
{
    /// <summary>
    /// Builds the final <see cref="ReportModel"/> from the supplied pipeline outputs.
    /// </summary>
    /// <param name="input">All data required to assemble the final report model.</param>
    /// <returns>The fully assembled report model.</returns>
    ReportModel Build(ReportAssemblyInput input);
}

/// <summary>
/// Immutable inputs required to assemble the final report model.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Collects the results of all stages for the assembly.")]
internal sealed record ReportAssemblyInput(
    TerraformPlan Plan,
    IReadOnlyList<ResourceChangeModel> AllChanges,
    IReadOnlyList<ResourceChangeModel> DisplayChanges,
    IReadOnlyList<OutputChangeModel> AllOutputs,
    SummaryModel Summary,
    CodeAnalysisReportModel? CodeAnalysisReport,
    int FilteredResourceCount,
    string? ReportTitle,
    ReportMetadata Metadata,
    bool HideMetadata,
    bool ShowUnchangedValues,
    bool IgnoreAzureIdCaseChanges,
    bool ShowSensitive,
    RenderTargets.RenderTarget RenderTarget,
    RenderTargets.DetailsDisplayMode DetailsDisplayMode)
{
    /// <summary>
    /// Gets the plan status information from Terraform 1.14+ plans.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-002-h2-report-layout.md.
    /// </summary>
    public PlanStatusModel? PlanStatus { get; init; }

    /// <summary>
    /// Gets grouped resource drift detected outside Terraform.
    /// Related feature: docs/features/145-drift-rendering/specification.md.
    /// </summary>
    public IReadOnlyList<DriftGroupModel>? Drift { get; init; }

    /// <summary>
    /// Gets per-resource drift in primitive collections. Never grouped across resources.
    /// Related feature: docs/features/148-compact-collection-diffs/specification.md.
    /// </summary>
    public IReadOnlyList<CollectionDriftModel>? CollectionDrift { get; init; }

    /// <summary>
    /// Gets the note for drift removed by user-defined ignore rules, or <c>null</c> when no rule matched.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
    /// </summary>
    public IgnoredDriftModel? IgnoredDrift { get; init; }

    /// <summary>
    /// Gets the likely provider read-back drift groups.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §2).
    /// </summary>
    public IReadOnlyList<ReadBackDriftGroupModel>? ReadBackDrift { get; init; }

    /// <summary>
    /// Gets the parent collections with drifted elements that need attention.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §1).
    /// </summary>
    public IReadOnlyList<CollectionAttentionDriftModel>? AttentionDrift { get; init; }

    /// <summary>
    /// Gets the groups of parent-collection drift that managed child resources account for.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §1).
    /// </summary>
    public IReadOnlyList<MatchedCollectionDriftModel>? MatchedDrift { get; init; }

    /// <summary>
    /// Gets the relevant attributes that influenced downstream resource computation.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-002-h2-report-layout.md.
    /// </summary>
    public IReadOnlyList<RelevantAttributeModel>? RelevantAttributes { get; init; }

    /// <summary>
    /// Gets the action invocations that do not attach to any rendered resource
    /// (invoke-mode actions and lifecycle orphans). Null when no such actions exist.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-003-inline-action-rendering.md.
    /// </summary>
    public OtherActionsModel? OtherActions { get; init; }

    /// <summary>
    /// Gets the check results, or <c>null</c> when no check failed.
    /// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).
    /// </summary>
    public CheckReportModel? Checks { get; init; }

    /// <summary>
    /// Gets an explicit pre-grouping actionability flag when computed before parent-child merging; otherwise
    /// <c>null</c> to compute actionability from <see cref="AllChanges"/>.
    /// </summary>
    public bool? HasActionableChanges { get; init; }

    /// <summary>
    /// Gets every resource of the plan, unchanged and later merged ones included.
    /// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
    /// </summary>
    public IReadOnlyList<ResourceChangeModel> PlanResources { get; init; } = [];

    /// <summary>
    /// Gets the names of networks and addresses.
    /// Related feature: docs/features/171-html-output/specification-network-names.md.
    /// </summary>
    public Reporting.Networks.NetworkNames NetworkNames { get; init; } = Reporting.Networks.NetworkNames.None;
}
