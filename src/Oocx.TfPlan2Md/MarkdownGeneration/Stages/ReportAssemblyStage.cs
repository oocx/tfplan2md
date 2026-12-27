using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Assembles the final <see cref="ReportModel"/> from pipeline outputs.
/// </summary>
/// <remarks>
/// Related features:
/// - docs/features/057-terraform-import-moved-blocks/specification.md.
/// - docs/features/097-terraform-outputs/specification.md.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1506:Avoid excessive class coupling",
    Justification = "The stage is the explicit assembly boundary and intentionally aggregates final report concerns.")]
internal sealed class ReportAssemblyStage : IReportAssemblyStage
{
    private const string ImportOperation = "Import";
    private const string MoveOperation = "Move";
    private const string AlreadyAppliedStatus = "AlreadyApplied";
    private const string ReadyStatus = "Ready";

    /// <inheritdoc />
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1506:Avoid excessive class coupling",
        Justification = "The assembly stage composes the full report model from multiple pipeline outputs by design.")]
    public ReportModel Build(ReportAssemblyInput input)
    {
        var globalOutputs = input.AllOutputs
            .Where(output => output.ModuleAddress == string.Empty)
            .OrderBy(output => output.Name, StringComparer.Ordinal)
            .ToList();

        var outputsByModule = input.AllOutputs
            .Where(output => output.ModuleAddress != string.Empty)
            .GroupBy(output => output.ModuleAddress)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<OutputChangeModel>)group
                    .OrderBy(output => output.Name, StringComparer.Ordinal)
                    .ToList());

        var moduleGroups = BuildModuleGroups(input.DisplayChanges, outputsByModule);
        var refactoringOperations = BuildRefactoringOperations(input.AllChanges);
        var planStatus = BuildPlanStatusFromInput(input);
        var drift = input.Drift ?? new List<DriftGroupModel>();
        var collectionDrift = input.CollectionDrift ?? new List<CollectionDriftModel>();
        var relevantAttributes = input.RelevantAttributes ?? new List<RelevantAttributeModel>();

        return new ReportModel
        {
            TerraformVersion = input.Plan.TerraformVersion,
            FormatVersion = input.Plan.FormatVersion,
            TfPlan2MdVersion = input.Metadata.Version,
            CommitHash = input.Metadata.CommitHash,
            GeneratedAtUtc = input.Metadata.GeneratedAtUtc,
            HideMetadata = input.HideMetadata,
            Timestamp = input.Plan.Timestamp,
            ReportTitle = input.ReportTitle,
            Changes = input.DisplayChanges,
            ModuleChanges = moduleGroups,
            Summary = input.Summary,
            CodeAnalysis = input.CodeAnalysisReport,
            ShowUnchangedValues = input.ShowUnchangedValues,
            IgnoreAzureIdCaseChanges = input.IgnoreAzureIdCaseChanges,
            ShowSensitive = input.ShowSensitive,
            RenderTarget = input.RenderTarget,
            DetailsDisplayMode = input.DetailsDisplayMode,
            RefactoringOperations = refactoringOperations,
            GlobalOutputs = globalOutputs,
            FilteredResourceCount = input.FilteredResourceCount,
            HasActionableChanges = input.HasActionableChanges ?? HasAnyActionableChanges(input.AllChanges),
            PlanStatus = planStatus,
            Drift = drift,
            CollectionDrift = collectionDrift,
            IgnoredDrift = input.IgnoredDrift,
            ReadBackDrift = input.ReadBackDrift ?? [],
            AttentionDrift = input.AttentionDrift ?? [],
            MatchedDrift = input.MatchedDrift ?? [],
            RelevantAttributes = relevantAttributes,
            OtherActions = input.OtherActions,
            Checks = input.Checks,
            PlanResources = input.PlanResources,
            NetworkNames = input.NetworkNames,
            Configuration = input.Plan.Configuration
        };
    }

    private static PlanStatusModel? BuildPlanStatusFromInput(ReportAssemblyInput input)
    {
        if (input.PlanStatus is null)
        {
            return null;
        }

        return new PlanStatusModel
        {
            Applyable = input.PlanStatus.Applyable,
            Complete = input.PlanStatus.Complete,
            Errored = input.PlanStatus.Errored
        };
    }

    private static List<ModuleChangeGroup> BuildModuleGroups(
        IReadOnlyList<ResourceChangeModel> displayChanges,
        Dictionary<string, IReadOnlyList<OutputChangeModel>> outputsByModule)
    {
        var firstIndexByModule = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < displayChanges.Count; i++)
        {
            var key = displayChanges[i].ModuleAddress ?? string.Empty;
            firstIndexByModule.TryAdd(key, i);
        }

        var moduleGroups = displayChanges
            .GroupBy(change => change.ModuleAddress ?? string.Empty)
            .Select(group => new
            {
                Key = group.Key,
                Changes = group.ToList(),
                FirstIndex = firstIndexByModule[group.Key]
            })
            .OrderBy(group => group.Key == string.Empty ? 0 : 1)
            .ThenBy(group => group.FirstIndex)
            .Select(group => new ModuleChangeGroup
            {
                ModuleAddress = group.Key,
                Changes = group.Changes,
                Outputs = outputsByModule.TryGetValue(group.Key, out var outputs)
                    ? outputs
                    : Array.Empty<OutputChangeModel>()
            })
            .ToList();

        foreach (var (moduleAddress, outputs) in outputsByModule)
        {
            if (!moduleGroups.Exists(module => module.ModuleAddress == moduleAddress))
            {
                var insertIndex = moduleGroups.Count;
                for (var i = 0; i < moduleGroups.Count; i++)
                {
                    if (string.Compare(moduleAddress, moduleGroups[i].ModuleAddress, StringComparison.Ordinal) < 0)
                    {
                        insertIndex = i;
                        break;
                    }
                }

                moduleGroups.Insert(insertIndex, new ModuleChangeGroup
                {
                    ModuleAddress = moduleAddress,
                    Changes = Array.Empty<ResourceChangeModel>(),
                    Outputs = outputs
                });
            }
        }

        return moduleGroups;
    }

    private static List<RefactoringOperationModel> BuildRefactoringOperations(
        IEnumerable<ResourceChangeModel> changes)
    {
        var operations = new List<RefactoringOperationModel>();

        foreach (var change in changes)
        {
            if (change.HasImport)
            {
                var (details, formattedDetails) = ResolveImportOperationDetails(change);
                operations.Add(new RefactoringOperationModel
                {
                    Operation = ImportOperation,
                    Address = change.Address,
                    DisplayIdentity = change.SummaryDisplayIdentity,
                    Details = details,
                    FormattedDetails = formattedDetails,
                    Status = change.IsImportAlreadyApplied ? AlreadyAppliedStatus : ReadyStatus,
                    IsAlreadyApplied = change.IsImportAlreadyApplied
                });
            }

            if (change.MovedFromAddress is not null)
            {
                operations.Add(new RefactoringOperationModel
                {
                    Operation = MoveOperation,
                    Address = change.Address,
                    DisplayIdentity = change.SummaryDisplayIdentity,
                    Details = change.MovedFromAddress,
                    Status = change.IsMoveAlreadyApplied ? AlreadyAppliedStatus : ReadyStatus,
                    IsAlreadyApplied = change.IsMoveAlreadyApplied
                });
            }
        }

        return operations
            .OrderBy(operation => operation.Operation == ImportOperation ? 0 : 1)
            .ThenBy(operation => operation.IsAlreadyApplied ? 0 : 1)
            .ThenBy(operation => operation.Address, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Determines whether any resource in a pre-grouping change list represents an actionable infrastructure change,
    /// independent of display card visibility, unchanged rows, static analysis findings, or parent-child grouping.
    /// </summary>
    /// <param name="changes">Pre-grouping resource change models.</param>
    /// <returns><c>true</c> if at least one resource represents an actionable change; otherwise <c>false</c>.</returns>
    internal static bool HasAnyActionableChanges(IEnumerable<ResourceChangeModel> changes)
        => changes.Any(IsActionableResource);

    /// <summary>
    /// Determines whether a single resource represents an actionable infrastructure change rather than a no-op,
    /// read/ephemeral action, or an update whose entire diff was suppressed by attribute filtering.
    /// </summary>
    /// <param name="resource">The resource change model to inspect.</param>
    /// <returns><c>true</c> if the resource is actionable; otherwise <c>false</c>.</returns>
    private static bool IsActionableResource(ResourceChangeModel resource)
    {
        if (resource.Action is TerraformActions.NoOp or TerraformActions.Read or TerraformActions.Open)
        {
            return false;
        }

        if (resource.Action is TerraformActions.Update or TerraformActions.Unknown
            && resource.AllChangesSuppressedByFilter
            && !resource.HasImport
            && resource.MovedFromAddress is null
            && !resource.HasWholeResourceUnknownAfterApply)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Resolves the raw details string and optional pre-formatted table cell text for an import refactoring entry,
    /// prioritizing explicit ID, then structured identity, then unknown-after-apply metadata.
    /// </summary>
    /// <param name="change">The imported resource change model.</param>
    /// <returns>The raw details value and optional pre-formatted markdown cell text.</returns>
    private static (string Details, string? FormattedDetails) ResolveImportOperationDetails(ResourceChangeModel change)
    {
        if (change.ImportId is not null)
        {
            return (change.ImportId, null);
        }

        if (change.ImportIdentityDetails is not null)
        {
            return (change.ImportIdentityDetails, change.ImportIdentityDetails);
        }

        return ("(known after apply)", "(known after apply)");
    }

}
