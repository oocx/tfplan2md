using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Represents the data model used by markdown renderers.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Holds every part of the report (docs/features/171-html-output/).")]
internal class ReportModel
{
    /// <summary>
    /// Gets the Terraform version that created the plan.
    /// </summary>
    public required string TerraformVersion { get; init; }

    /// <summary>
    /// Gets the Terraform plan format version.
    /// </summary>
    public required string FormatVersion { get; init; }

    /// <summary>
    /// Gets the tfplan2md semantic version used to generate the report.
    /// Related feature: docs/features/029-report-presentation-enhancements/specification.md.
    /// </summary>
    public required string TfPlan2MdVersion { get; init; }

    /// <summary>
    /// Gets the Short git commit hash (7 characters) of the tfplan2md build used for rendering.
    /// Related feature: docs/features/029-report-presentation-enhancements/specification.md.
    /// </summary>
    public required string CommitHash { get; init; }

    /// <summary>
    /// Gets the UTC timestamp captured when the report was generated.
    /// Related feature: docs/features/029-report-presentation-enhancements/specification.md.
    /// </summary>
    public required DateTimeOffset GeneratedAtUtc { get; init; }

    /// <summary>
    /// Gets a value indicating whether the metadata line should be hidden in the rendered report.
    /// Related feature: docs/features/029-report-presentation-enhancements/specification.md.
    /// </summary>
    public required bool HideMetadata { get; init; }

    /// <summary>
    /// Gets the timestamp string from the plan (if available).
    /// </summary>
    public string? Timestamp { get; init; }
    /// <summary>
    /// Gets the optional custom report title provided via the CLI.
    /// Related feature: docs/features/020-custom-report-title/specification.md.
    /// </summary>
    /// <value>
    /// The raw title text; each renderer encodes it once at render time. Null when no custom title is provided so the renderer applies its default.
    /// </value>
    public string? ReportTitle { get; init; }

    /// <summary>
    /// Gets the list of all resource changes in the plan.
    /// </summary>
    public required IReadOnlyList<ResourceChangeModel> Changes { get; init; }

    /// <summary>
    /// Gets resource changes organized by module.
    /// </summary>
    public required IReadOnlyList<ModuleChangeGroup> ModuleChanges { get; init; }

    /// <summary>
    /// Gets every resource of the plan, also unchanged ones without a card and children merged into a parent. The HTML
    /// report finds the target of a link here.
    /// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
    /// </summary>
    internal IReadOnlyList<ResourceChangeModel> PlanResources { get; init; } = [];

    /// <summary>
    /// Gets the names of networks and addresses.
    /// Related feature: docs/features/171-html-output/specification-network-names.md.
    /// </summary>
    internal Networks.NetworkNames NetworkNames { get; init; } = Networks.NetworkNames.None;

    /// <summary>
    /// Gets the configuration of the plan, or <c>null</c>. The HTML report follows its references from a replaced
    /// resource to the cause, and reads nothing else from it: a constant in it can be a secret without a mark.
    /// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
    /// </summary>
    internal JsonElement? Configuration { get; init; }

    /// <summary>
    /// Gets the summary statistics for the plan.
    /// </summary>
    public required SummaryModel Summary { get; init; }

    /// <summary>
    /// Gets the code analysis report data when SARIF inputs are provided.
    /// Related feature: docs/features/056-static-analysis-integration/specification.md.
    /// </summary>
    public CodeAnalysisReportModel? CodeAnalysis { get; init; }

    /// <summary>
    /// Gets a value indicating whether unchanged attribute values are included in attribute change tables.
    /// Related feature: docs/features/014-unchanged-values-cli-option/specification.md.
    /// </summary>
    public required bool ShowUnchangedValues { get; init; }

    /// <summary>
    /// Gets a value indicating whether attribute change rows where before and after values
    /// are Azure resource IDs that differ only in casing are suppressed.
    /// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
    /// </summary>
    public required bool IgnoreAzureIdCaseChanges { get; init; }

    /// <summary>
    /// Gets a value indicating whether sensitive values should be shown in plaintext instead of masked.
    /// When <c>false</c> (default), provider templates replace sensitive values with "(sensitive)".
    /// Related issue: docs/issues/098-sensitive-info-exposure/analysis.md.
    /// </summary>
    public required bool ShowSensitive { get; init; }

    /// <summary>
    /// Gets the target platform for markdown rendering.
    /// Related feature: docs/features/047-provider-code-separation/specification.md.
    /// </summary>
    public required RenderTargets.RenderTarget RenderTarget { get; init; }

    /// <summary>
    /// Gets the display mode for resource details blocks.
    /// Related feature: docs/features/092-details-display-mode/specification.md.
    /// </summary>
    public required RenderTargets.DetailsDisplayMode DetailsDisplayMode { get; init; }

    /// <summary>
    /// Gets the refactoring operations (imports and moves) included in the plan.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public required IReadOnlyList<RefactoringOperationModel> RefactoringOperations { get; init; }

    /// <summary>
    /// Gets the global/root outputs (outputs not belonging to any module).
    /// Ordered alphabetically by output name.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public IReadOnlyList<OutputChangeModel> GlobalOutputs { get; init; } = Array.Empty<OutputChangeModel>();

    /// <summary>
    /// Gets the number of resources suppressed from rendering because all their attribute changes
    /// were filtered out (e.g., by <c>--ignore-azure-id-case-changes</c>) and they have no other notable content.
    /// Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md.
    /// </summary>
    public int FilteredResourceCount { get; init; }

    /// <summary>
    /// Gets a value indicating whether the plan has at least one actionable infrastructure change based on
    /// pre-grouping changes and attribute filter suppressions, independent of card visibility, unchanged rows,
    /// static analysis annotations, or parent-child merging.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 4).
    /// </summary>
    public bool HasActionableChanges { get; init; }

    /// <summary>
    /// Gets the plan status information from Terraform 1.14+ plans.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-002-h2-report-layout.md.
    /// </summary>
    public PlanStatusModel? PlanStatus { get; init; }

    /// <summary>
    /// Gets grouped resource drift detected outside Terraform.
    /// Related feature: docs/features/145-drift-rendering/specification.md.
    /// </summary>
    public IReadOnlyList<DriftGroupModel> Drift { get; init; } = [];

    /// <summary>
    /// Gets resource drift in primitive collections, one entry per resource, detected outside Terraform.
    /// Related feature: docs/features/148-compact-collection-diffs/specification.md.
    /// </summary>
    public IReadOnlyList<CollectionDriftModel> CollectionDrift { get; init; } = [];

    /// <summary>
    /// Gets the note for drift removed by user-defined ignore rules, or <c>null</c> when no rule matched.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
    /// </summary>
    internal IgnoredDriftModel? IgnoredDrift { get; init; }

    /// <summary>
    /// Gets the parent collections with drifted elements that need attention: not managed in this state, or differing
    /// from their managed child.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §1).
    /// </summary>
    internal IReadOnlyList<CollectionAttentionDriftModel> AttentionDrift { get; init; } = [];

    /// <summary>
    /// Gets the groups of parent-collection drift that managed child resources account for.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §1).
    /// </summary>
    internal IReadOnlyList<MatchedCollectionDriftModel> MatchedDrift { get; init; } = [];

    /// <summary>
    /// Gets the likely provider read-back drift groups, one per resource type and attribute path.
    /// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §2).
    /// </summary>
    internal IReadOnlyList<ReadBackDriftGroupModel> ReadBackDrift { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the report has a drift section: any drift entry, or the ignored-drift note.
    /// Related feature: docs/features/166-drift-noise-reduction/design.md (section 7).
    /// </summary>
    internal bool HasDrift => Drift.Count > 0 || CollectionDrift.Count > 0 || AttentionDrift.Count > 0 || MatchedDrift.Count > 0
        || ReadBackDrift.Count > 0 || IgnoredDrift is not null;

    /// <summary>
    /// Gets the relevant attributes that influenced downstream resource computation.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-002-h2-report-layout.md.
    /// </summary>
    public IReadOnlyList<RelevantAttributeModel> RelevantAttributes { get; init; } = [];

    /// <summary>
    /// Gets the actions that do not attach to any rendered resource (invoke-mode
    /// + lifecycle orphans). Null when no such actions exist.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-003-inline-action-rendering.md.
    /// </summary>
    public OtherActionsModel? OtherActions { get; init; }

    /// <summary>
    /// Gets the check results, or <c>null</c> when no check failed.
    /// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).
    /// </summary>
    public CheckReportModel? Checks { get; init; }
}
