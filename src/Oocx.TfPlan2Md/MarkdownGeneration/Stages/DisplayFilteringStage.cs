using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Filters merged resource changes for display by removing no-op resources
/// and Azure ID case-only changes (when enabled), then normalizes module addresses.
/// </summary>
/// <remarks>
/// Filtering occurs after parent-child merging to ensure visual grouping
/// does not affect which resources are displayed.
/// Related features:
/// - docs/features/068-parent-child-resource-grouping/specification.md
/// - docs/features/103-azure-id-case-insensitive-filter/specification.md.
/// </remarks>
internal class DisplayFilteringStage(bool ignoreAzureIdCaseChanges) : IDisplayFilteringStage
{
    private readonly bool _ignoreAzureIdCaseChanges = ignoreAzureIdCaseChanges;

    /// <inheritdoc />
    public DisplayFilteringResult Build(IReadOnlyList<ResourceChangeModel> mergedChanges)
    {
        const string noOpAction = TerraformActions.NoOp;

        // Make a mutable working copy for filtering
        var workingChanges = mergedChanges.ToList();

        // Filter out no-op resources from the rendered changes list.
        // No-op resources have no meaningful changes to display.
        // Exception: Preserve no-op parents that have children with actual changes (not just no-op children)
        var afterNoOpFilter = workingChanges
            .Where(c => c.Action != noOpAction || c.CodeAnalysisFindings.Count > 0 || c.HasImport || c.MovedFromAddress is not null || HasChildrenWithChanges(c))
            .ToList();

        // Also filter out update/unknown resources where all changed attribute rows were suppressed
        // by --ignore-azure-id-case-changes and there is nothing else meaningful to display.
        // Never treat an unfiltered empty update (zero changed and zero suppressed rows) as casing-filtered.
        // Related feature: docs/features/103-azure-id-case-insensitive-filter/specification.md
        var displayChanges = afterNoOpFilter
            .Where(c => !ShouldSuppressFromDisplay(c))
            .ToList();

        var filteredResourceCount = afterNoOpFilter.Count - displayChanges.Count;

        // SonarAnalyzer S3267: Cannot simplify with LINQ - this loop mutates existing objects
        // Justification: This loop modifies ModuleAddress property for null values, not filtering
#pragma warning disable S3267 // Loops should be simplified using the "Where" LINQ method
        foreach (var c in displayChanges)
        {
            if (c.ModuleAddress is null)
            {
                c.ModuleAddress = string.Empty;
            }
        }
#pragma warning restore S3267

        return new DisplayFilteringResult(displayChanges, filteredResourceCount);
    }

    /// <summary>
    /// Determines whether an update/unknown resource should be hidden because all of its changed attributes were
    /// suppressed by attribute filters and no secondary finding, refactoring, whole-resource unknown flag, or child
    /// change requires keeping the card visible.
    /// </summary>
    private bool ShouldSuppressFromDisplay(ResourceChangeModel resource)
        => _ignoreAzureIdCaseChanges
            && resource.Action is TerraformActions.Update or TerraformActions.Unknown
            && resource.AllChangesSuppressedByFilter
            && resource.CodeAnalysisFindings.Count == 0
            && !resource.HasImport
            && resource.MovedFromAddress is null
            && !resource.HasWholeResourceUnknownAfterApply
            && !HasChildrenWithChanges(resource);

    /// <summary>
    /// Determines whether a resource has child resources with non-no-op changes.
    /// </summary>
    /// <param name="resource">Resource to check for child changes.</param>
    /// <returns>True if any child has a change indicator other than "Unchanged" (⏺️).</returns>
    /// <remarks>
    /// This method ensures no-op parents are preserved only when their children have real changes,
    /// avoiding the opposite error where no-op parents with only no-op children are displayed.
    /// </remarks>
    private static bool HasChildrenWithChanges(ResourceChangeModel resource)
    {
        if (resource.ChildResourceGroups.Count == 0)
        {
            return false;
        }

        // Check if any child row has a change indicator other than "Unchanged" (⏺️)
        return resource.ChildResourceGroups
            .SelectMany(group => group.Rows)
            .Any(row => row.ChangeIndicator != ActionIcons.Unchanged);
    }
}
