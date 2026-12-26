using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Represents a single resource change for template rendering.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Aggregates every precomputed aspect of a resource for rendering (docs/features/147-guid-display-name-resolution/).")]
public partial class ResourceChangeModel
{
    /// <summary>
    /// Gets the full Terraform address of the resource.
    /// </summary>
    public required string Address { get; init; }

    /// <summary>
    /// Gets or sets the module address containing this resource.
    /// </summary>
    public string? ModuleAddress { get; set; }

    /// <summary>
    /// Gets the resource type (e.g., "aws_s3_bucket").
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Gets the resource name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the resource's Terraform local name with its exact instance suffix for summary headers.
    /// </summary>
    internal string NameWithInstanceSuffix => TerraformResourceAddressFormatter.AppendInstanceSuffix(Name, Address);

    /// <summary>
    /// Gets the resource address without its module prefix (for example <c>azuredevops_group.engineering</c>),
    /// which is unique within the module and scopes per-resource headings (issue #706).
    /// </summary>
    internal string ModuleRelativeAddress
        => !string.IsNullOrEmpty(ModuleAddress) && Address.StartsWith(ModuleAddress + ".", System.StringComparison.Ordinal)
            ? Address[(ModuleAddress.Length + 1)..]
            : Address;

    /// <summary>
    /// Gets the module-relative heading scope, appending <c>(deposed &lt;key&gt;)</c> for deposed objects so
    /// per-resource headings never collide with live or sibling deposed instances (<c>MD024</c>).
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 7).
    /// </summary>
    internal string ModuleRelativeHeadingScope
        => WithDeposedKey(ModuleRelativeAddress);

    /// <summary>
    /// Gets the full address, appending <c>(deposed &lt;key&gt;)</c> for deposed objects.
    /// Related feature: docs/features/171-html-output/decisions.md (navigator design "Quiet tree").
    /// </summary>
    internal string FullHeadingScope => WithDeposedKey(Address);

    /// <summary>
    /// Appends the key of a deposed object to an address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The address, unique among live and deposed objects.</returns>
    private string WithDeposedKey(string address)
        => string.IsNullOrWhiteSpace(Deposed) ? address : $"{address} (deposed {Deposed})";

    /// <summary>
    /// Gets the optional deposed object key emitted by Terraform for <c>create_before_destroy</c> predecessors.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 7).
    /// </summary>
    public string? Deposed { get; init; }

    /// <summary>
    /// Gets the exact instance suffix from the final resource address segment.
    /// </summary>
    internal string ResourceInstanceSuffix => TerraformResourceAddressFormatter.GetFinalResourceInstanceSuffix(Address);

    /// <summary>
    /// Gets the provider name (e.g., "aws", "azurerm").
    /// </summary>
    public required string ProviderName { get; init; }

    /// <summary>
    /// Gets the action being performed (e.g., "create", "update", "delete").
    /// </summary>
    public required string Action { get; init; }

    /// <summary>
    /// Gets the symbol representing the action (e.g., "+", "~", "-").
    /// </summary>
    public required string ActionSymbol { get; init; }

    /// <summary>
    /// Gets the list of attribute changes for this resource.
    /// </summary>
    public required IReadOnlyList<AttributeChangeModel> AttributeChanges { get; init; }

    /// <summary>
    /// Gets or sets attributes moved by a provider into a secondary section instead of primary change summaries.
    /// </summary>
    internal IReadOnlyList<AttributeChangeModel> SecondaryAttributeChanges { get; set; } = [];

    /// <summary>
    /// Gets the raw JSON representation of the resource state before the change.
    /// Used by resource-specific templates for semantic diffing.
    /// </summary>
    public object? BeforeJson { get; init; }

    /// <summary>
    /// Gets the raw JSON representation of the resource state after the change.
    /// Used by resource-specific templates for semantic diffing.
    /// </summary>
    public object? AfterJson { get; init; }

    /// <summary>
    /// Gets or sets the paths to attributes that triggered replacement (from Terraform plan replace_paths).
    /// Related feature: docs/features/011-replacement-reasons-and-summaries/specification.md.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<object>>? ReplacePaths { get; set; }

    /// <summary>
    /// Gets or sets the human-readable summary of the resource change for quick scanning in templates.
    /// Related feature: docs/features/011-replacement-reasons-and-summaries/specification.md.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Gets or sets the precomputed HTML summary line content for rich summary rendering (includes action, type, name, and context values with HTML code spans).
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    public string? SummaryHtml { get; set; }

    /// <summary>
    /// Gets or sets the details after the resource name on the summary line, without the import, move and forget marks
    /// and without the changed attributes. A report that writes those itself shows these details.
    /// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
    /// </summary>
    internal Values.DisplayValue? SummaryDetails { get; set; }

    /// <summary>
    /// Gets or sets the precomputed changed-attributes summary for update operations (e.g., "2 🔧 attr1, attr2"). Empty for non-update actions.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    public string? ChangedAttributesSummary { get; set; }

    /// <summary>
    /// Gets or sets the precomputed tags badge string for create/delete actions (e.g., "**🏷️ Tags:** `env: prod` `owner: ops`"). Null when no tags or on updates.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    public string? TagsBadges { get; set; }

    /// <summary>
    /// Gets or sets the child resource groups rendered inline within this parent.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    public IReadOnlyList<ChildResourceGroup> ChildResourceGroups { get; set; } = [];

    /// <summary>
    /// Gets or sets the code analysis findings associated with this resource.
    /// Related feature: docs/features/056-static-analysis-integration/specification.md.
    /// </summary>
    public IReadOnlyList<CodeAnalysisFindingModel> CodeAnalysisFindings { get; set; } = [];

    /// <summary>
    /// Gets the import identifier when this resource is managed via an ID-based import block.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public string? ImportId { get; init; }

    /// <summary>
    /// Gets a value indicating whether this resource is managed via a Terraform import block (by ID, identity, or unknown target).
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    public bool IsImported { get; init; }

    /// <summary>
    /// Gets formatted identity details (<c>Identity: ...</c>) when an import uses <c>importing.identity</c>.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    internal string? ImportIdentityDetails { get; init; }

    /// <summary>
    /// Gets a value indicating whether the import block marks its target as unknown (<c>importing.unknown</c>).
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    internal bool IsImportUnknown { get; init; }

    /// <summary>
    /// Gets a value indicating whether this resource has any form of import metadata, preserving compatibility with
    /// unit tests that initialize <see cref="ImportId"/> directly without setting <see cref="IsImported"/>.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    internal bool HasImport => IsImported || ImportId is not null || !string.IsNullOrEmpty(ImportIdentityDetails) || IsImportUnknown;

    /// <summary>
    /// Gets or sets a value indicating whether an imported resource has no meaningful prior attribute state.
    /// Provider factories may refine this classification with their root housekeeping paths.
    /// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
    /// </summary>
    internal bool IsImportedWithEmptyPriorState { get; set; }

    /// <summary>
    /// Gets the previous address when this resource is moved by a refactoring block.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public string? MovedFromAddress { get; init; }

    /// <summary>
    /// Gets a value indicating whether the import operation has already been applied.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// Related issue: docs/issues/123-already-imported-false-positive/analysis.md.
    /// </summary>
    public bool IsImportAlreadyApplied { get; init; }

    /// <summary>
    /// Gets a value indicating whether the move operation has already been applied.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// Related issue: docs/issues/123-already-imported-false-positive/analysis.md.
    /// </summary>
    public bool IsMoveAlreadyApplied { get; init; }

    /// <summary>
    /// Gets the sensitivity map for the resource state before the change.
    /// Contains the <c>before_sensitive</c> structure from the Terraform plan,
    /// used by provider templates to mask sensitive values in rendered output.
    /// Related issue: docs/issues/098-sensitive-info-exposure/analysis.md.
    /// </summary>
    public object? BeforeSensitive { get; init; }

    /// <summary>
    /// Gets the sensitivity map for the resource state after the change.
    /// Contains the <c>after_sensitive</c> structure from the Terraform plan,
    /// used by provider templates to mask sensitive values in rendered output.
    /// Related issue: docs/issues/098-sensitive-info-exposure/analysis.md.
    /// </summary>
    public object? AfterSensitive { get; init; }

    /// <summary>
    /// Gets the raw <c>after_unknown</c> structure from the Terraform plan.
    /// Contains either a boolean (<c>true</c> = whole resource is computed) or an object tree
    /// where leaf <c>true</c> values mark individual attributes as unknown after apply.
    /// Used by provider templates to render "known after apply" notices.
    /// Related feature: docs/features/102-known-after-apply-rendering/specification.md.
    /// Related feature: docs/features/106-azapi-output-values/specification.md.
    /// </summary>
    public object? AfterUnknown { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether every changed attribute row on this resource was suppressed by
    /// attribute filtering (for example Azure resource ID casing differences), independently of retained unchanged
    /// presentation rows or parent-child grouping.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 4).
    /// </summary>
    internal bool AllChangesSuppressedByFilter { get; set; }

    /// <summary>
    /// Gets or sets the names of the attribute changes that a display filter removed: Azure IDs that differ only in
    /// letter case, which the whole report does not count as changes.
    /// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
    /// </summary>
    internal IReadOnlyList<string> SuppressedChanges { get; set; } = [];

    /// <summary>
    /// Gets or sets the original resource change from parsing.
    /// Used by resource model mappers to create provider-specific view models.
    /// Internal only - not exposed to templates.
    /// </summary>
    internal Parsing.ResourceChange? ResourceChange { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Terraform marked the whole resource as unknown after apply.
    /// Related feature: docs/features/102-known-after-apply-rendering/specification.md.
    /// </summary>
    public bool HasWholeResourceUnknownAfterApply { get; set; }

    /// <summary>
    /// Gets or sets configuration references grouped by top-level attribute name.
    /// Related feature: docs/features/102-known-after-apply-rendering/specification.md.
    /// </summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> ConfigurationReferences { get; set; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets the attribute path of the sensitivity-safe summary identity.
    /// </summary>
    /// <remarks>
    /// Kept on the shared resource model so text, HTML, and refactoring summaries use the same selected value.
    /// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
    /// </remarks>
    internal string? SummaryDisplayIdentityPath { get; set; }

    /// <summary>
    /// Gets or sets the sensitivity-safe scalar identity selected for resource summary context.
    /// </summary>
    /// <remarks>
    /// Kept on the shared resource model so text, HTML, and refactoring summaries use the same selected value.
    /// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
    /// </remarks>
    internal string? SummaryDisplayIdentity { get; set; }

    /// <summary>
    /// Gets or sets provider details placed before the display name on the summary line, such as an msgraph object kind.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision S3).
    /// </summary>
    internal Values.DisplayValue? SummaryLead { get; set; }

    /// <summary>
    /// Gets or sets provider details placed after the display name on the summary line, such as a Conditional Access state.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision S3).
    /// </summary>
    internal Values.DisplayValue? SummaryTrail { get; set; }

    /// <summary>
    /// Gets or sets an identity value the provider shows on the summary line, such as the tenant of a cross-tenant
    /// partner. An update may have no row for it, so the unresolved GUIDs file reads it here.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision U3).
    /// </summary>
    internal string? SummaryIdentityValue { get; set; }

    /// <summary>
    /// Gets or sets the attribute path of <see cref="SummaryIdentityValue"/>.
    /// </summary>
    internal string? SummaryIdentityPath { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the resource uses generic identity selection rather than a resource mapping.
    /// </summary>
    internal bool UsesGenericDisplayIdentityPolicy { get; set; }

    /// <summary>
    /// Gets or sets the action invocations attached to this resource via
    /// <c>lifecycle_action_trigger.triggering_resource_address</c>. Populated by
    /// <c>ReportModelBuilder.Actions</c> after parent-child merging. Empty for
    /// resources without lifecycle-triggered actions.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-003-inline-action-rendering.md.
    /// </summary>
    internal IReadOnlyList<Models.ActionInvocationModel> Actions { get; set; } = [];

    /// <summary>
    /// Gets or sets the forced-replacement inline annotations for this resource.
    /// Populated by <c>ReportModelBuilder.BuildInlineRelevantAttributeAnnotations</c> when
    /// the resource is being replaced or destroyed and has <c>replace_paths</c> entries that
    /// trace to upstream <c>relevant_attributes</c> entries via <see cref="ConfigurationReferences"/>.
    /// Empty for resources without forced-replacement correlations.
    /// Related feature: docs/features/660-inline-relevant-attributes/specification.md.
    /// </summary>
    internal IReadOnlyList<Models.ForcedReplacementAnnotation> ForcedReplacementAnnotations { get; set; } = [];

    /// <summary>
    /// Gets or sets the depends-on inline annotations for this resource.
    /// Populated by <c>ReportModelBuilder.BuildInlineRelevantAttributeAnnotations</c> when
    /// the resource is being replaced or destroyed and has correlated <c>relevant_attributes</c>
    /// entries that do not trace to forced-replacement paths.
    /// Empty for resources without depends-on correlations.
    /// Related feature: docs/features/660-inline-relevant-attributes/specification.md.
    /// </summary>
    internal IReadOnlyList<Models.DependsOnAnnotation> DependsOnAnnotations { get; set; } = [];

    /// <summary>
    /// Gets or sets the elements of name-matched lists, the skeleton that groups attribute rows by element.
    /// Related feature: docs/features/158-name-matched-object-lists/design.md (section 3).
    /// </summary>
    internal IReadOnlyList<Models.NamedElementModel> NamedElements { get; set; } = [];

    /// <summary>
    /// Gets or sets the attribute rows of inline children that parent-child grouping moved out of
    /// <see cref="AttributeChanges"/> into a child table. The markdown child table shows them pre-formatted; the HTML
    /// report renders the rows themselves, so no attribute is lost (ADR-013).
    /// Related feature: docs/features/171-html-output/architecture.md (§3.4 completeness by construction).
    /// </summary>
    internal IReadOnlyList<AttributeChangeModel> MergedInlineAttributeChanges { get; set; } = [];

    /// <summary>
    /// Gets or sets the separate child resources that parent-child grouping merged into this parent and removed from
    /// the module's resource list. The HTML report renders them as nested resources.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md,
    /// docs/features/171-html-output/architecture.md (§3.4 completeness by construction).
    /// </summary>
    internal IReadOnlyList<ResourceChangeModel> MergedChildResources { get; set; } = [];

    /// <summary>
    /// Gets or sets the configuration references of nested blocks with constant names, keyed by name-keyed attribute
    /// path (for example <c>network_rule_collection["c"].rule["r"].destination_ip_groups</c>).
    /// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
    /// </summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> NestedConfigurationReferences { get; set; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
}
