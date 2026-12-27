using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Drift;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Builds the drift section models: selection, then grouping of the remaining rows.
/// Related features: docs/features/145-drift-rendering/specification.md and
/// docs/features/166-drift-noise-reduction/design.md.
/// </summary>
internal partial class ReportModelBuilder
{
    /// <summary>
    /// Builds deterministic groups for drift detected outside Terraform.
    /// Related feature: docs/features/145-drift-rendering/specification.md.
    /// </summary>
    /// <param name="plan">The Terraform plan containing optional resource drift.</param>
    /// <param name="configurationReferenceIndex">Configuration reference index for drift resources.</param>
    /// <param name="displayChanges">Already display-filtered planned changes used by relevant mode.</param>
    /// <returns>A list of grouped displayable drift entries.</returns>
    private DriftModels BuildResourceDrift(
        TerraformPlan plan,
        IReadOnlyDictionary<(string Address, string Attribute), IReadOnlyList<string>> configurationReferenceIndex,
        IReadOnlyList<ResourceChangeModel> displayChanges)
    {
        if (_driftDisplayMode == DriftDisplayMode.None || plan.ResourceDrift is null || plan.ResourceDrift.Count == 0)
        {
            return DriftModels.Empty;
        }

        // Drift groups represent changed attributes only. Keep this independent from the
        // planned-change display option: --show-unchanged-values must not turn stable state
        // into drift groups. The normal stage still supplies canonical masking and formatting.
        var resourceChangeStage = _resourceChangeStage ?? CreateResourceChangeStage(showUnchangedValues: false);

        // Simulate a plan with just drift entries to reuse the resource change stage
        var driftPlan = plan with { ResourceChanges = plan.ResourceDrift };
        var builtDrift = resourceChangeStage.Build(driftPlan, configurationReferenceIndex).ToList();

        var attributeFilteredDrift = (_attributeFilteringStage ?? CreateAttributeFilteringStage())
            .Build(builtDrift)
            .ToList();
        var displayableDrift = (_displayFilteringStage ?? CreateDisplayFilteringStage())
            .Build(attributeFilteredDrift)
            .DisplayChanges;

        var selectedDrift = _driftDisplayMode == DriftDisplayMode.Relevant
            ? SelectRelevantDrift(displayableDrift, displayChanges)
            : displayableDrift;

        var selected = selectedDrift.Select(change => new DriftResource(change, change.AttributeChanges)).ToList();
        // Order matters (docs/features/166-drift-noise-reduction/design.md, overview): ignored rows never reach
        // classification, and classified rows never become read-back or scalar groups.
        var (unignored, ignored) = DriftIgnoreFilter.Apply(selected, _driftIgnoreRules);
        var classification = DriftCollectionClassifier.Classify(
            unignored,
            _parentChildRelationshipRegistry,
            new Lazy<PriorStateIndex>(() => PriorStateIndex.Build(plan.PriorState)),
            _showSensitive);
        var (resources, readBack) = ReadBackDriftGrouper.Group(classification.Remaining);
        return new DriftModels(GroupDrift(resources), GroupCollectionDrift(resources), ignored)
        {
            ReadBack = readBack,
            Attention = classification.Attention,
            Matched = classification.Matched
        };
    }

    /// <summary>
    /// Scalar drift groups and per-resource collection drift entries built from the selected drift.
    /// </summary>
    /// <param name="Groups">Scalar attribute transitions grouped across resources.</param>
    /// <param name="Collections">Collection drift entries, one per resource.</param>
    /// <param name="Ignored">The note for drift removed by ignore rules, or <c>null</c> when no rule matched.</param>
    private sealed record DriftModels(List<DriftGroupModel> Groups, List<CollectionDriftModel> Collections, IgnoredDriftModel? Ignored)
    {
        /// <summary>
        /// Gets an instance without any drift.
        /// </summary>
        internal static DriftModels Empty { get; } = new([], [], null);

        /// <summary>
        /// Gets the likely provider read-back groups.
        /// </summary>
        internal IReadOnlyList<ReadBackDriftGroupModel> ReadBack { get; init; } = [];

        /// <summary>
        /// Gets the parent collections with elements that need attention.
        /// </summary>
        internal IReadOnlyList<CollectionAttentionDriftModel> Attention { get; init; } = [];

        /// <summary>
        /// Gets the groups of parent-collection drift that managed children account for.
        /// </summary>
        internal IReadOnlyList<MatchedCollectionDriftModel> Matched { get; init; } = [];
    }

    /// <summary>
    /// Selects drift whose Terraform address has a displayable planned change.
    /// </summary>
    private static List<ResourceChangeModel> SelectRelevantDrift(
        IReadOnlyList<ResourceChangeModel> displayableDrift,
        IReadOnlyList<ResourceChangeModel> displayChanges)
    {
        var displayableAddresses = new HashSet<string>(
            displayChanges
                .Where(HasDisplayablePlannedChange)
                .Select(change => change.Address),
            StringComparer.Ordinal);
        return displayableDrift.Where(change => displayableAddresses.Contains(change.Address)).ToList();
    }

    /// <summary>
    /// Determines whether a displayed resource represents a substantive planned change for <c>--drift relevant</c>,
    /// excluding <c>no-op</c> resources and <c>update</c>/<c>unknown</c> entries with no changed attributes, child rows,
    /// whole-resource unknown state, or refactoring metadata.
    /// </summary>
    /// <param name="change">Displayed resource change model.</param>
    /// <returns><c>true</c> if matching drift on the same address is relevant; otherwise <c>false</c>.</returns>
    private static bool HasDisplayablePlannedChange(ResourceChangeModel change)
    {
        if (change.Action == TerraformActions.NoOp)
        {
            return false;
        }

        if (change.Action is TerraformActions.Update or TerraformActions.Unknown)
        {
            return change.AttributeChanges.Any(attribute => !attribute.IsUnchanged)
                || change.SecondaryAttributeChanges.Any(attribute => !attribute.IsUnchanged)
                || change.ChildResourceGroups.SelectMany(group => group.Rows).Any(row => row.ChangeIndicator != ActionIcons.Unchanged)
                || change.HasWholeResourceUnknownAfterApply
                || change.HasImport
                || change.MovedFromAddress is not null;
        }

        return true;
    }

    /// <summary>
    /// Groups selected drift attribute transitions using their normalized display values.
    /// </summary>
    private static List<DriftGroupModel> GroupDrift(IReadOnlyList<DriftResource> selectedDrift)
    {
        return selectedDrift
            .SelectMany(resource => resource.Rows.Where(attribute => attribute.Collection is null).Select(attribute => new
            {
                resource.Type,
                AttributePath = attribute.Name,
                attribute.Before,
                attribute.After,
                resource.Address
            }))
            .GroupBy(candidate => (candidate.Type, candidate.AttributePath, candidate.Before, candidate.After))
            .OrderBy(group => group.Key.Type, StringComparer.Ordinal)
            .ThenBy(group => group.Key.AttributePath, AttributePathComparer.Instance)
            .ThenBy(group => group.Key.Before, StringComparer.Ordinal)
            .ThenBy(group => group.Key.After, StringComparer.Ordinal)
            .Select(group => new DriftGroupModel
            {
                ResourceType = group.Key.Type,
                AttributePath = group.Key.AttributePath,
                Before = group.Key.Before,
                After = group.Key.After,
                Addresses = group.Select(candidate => candidate.Address)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(address => address, StringComparer.Ordinal)
                    .ToList()
            })
            .ToList();
    }

    /// <summary>
    /// Builds one collection drift entry per resource from rows that carry a collection diff.
    /// Entries are ordered by resource type and address; paths are naturally ordered.
    /// </summary>
    private static List<CollectionDriftModel> GroupCollectionDrift(IReadOnlyList<DriftResource> selectedDrift)
    {
        return selectedDrift
            .Select(resource => new
            {
                resource.Type,
                resource.Address,
                Paths = resource.Rows
                    .Where(attribute => attribute.Collection is not null)
                    .OrderBy(attribute => attribute.Name, AttributePathComparer.Instance)
                    .Select(attribute => new CollectionDriftPath(attribute.Name, attribute.Collection!))
                    .ToList()
            })
            .Where(candidate => candidate.Paths.Count > 0)
            .GroupBy(candidate => (candidate.Type, candidate.Address))
            .OrderBy(group => group.Key.Type, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Address, StringComparer.Ordinal)
            .Select(group => new CollectionDriftModel
            {
                ResourceType = group.Key.Type,
                Address = group.Key.Address,
                Paths = group.SelectMany(candidate => candidate.Paths)
                    .OrderBy(path => path.Path, AttributePathComparer.Instance)
                    .ToList()
            })
            .ToList();
    }
}
