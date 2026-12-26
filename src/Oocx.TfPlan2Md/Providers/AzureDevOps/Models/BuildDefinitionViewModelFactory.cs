using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Builds <see cref="BuildDefinitionViewModel"/> instances from Terraform plan data.
/// Related feature: docs/features/094-build-definition-tables/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Factory orchestrates many view model types, extractors, and formatters by design.")]
internal static class BuildDefinitionViewModelFactory
{
    /// <summary>
    /// Creates a view model for the provided build definition change.
    /// </summary>
    /// <param name="change">The resource change containing before/after state.</param>
    /// <param name="providerName">The provider name for semantic formatting.</param>
    /// <param name="largeValueFormat">Preferred large value format for diff rendering.</param>
    /// <param name="repositoryMapper">Optional mapper for resolving repository display names.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <param name="showSensitive">Whether per-element sensitivity marks are ignored (<c>--show-sensitive</c>).</param>
    /// <returns>Populated <see cref="BuildDefinitionViewModel"/>.</returns>
    public static BuildDefinitionViewModel Build(
        ResourceChange change,
        string providerName,
        LargeValueFormat largeValueFormat,
        AzdoRepositoryMapper? repositoryMapper = null,
        ValueFormatterRegistry? valueFormatterRegistry = null,
        bool showSensitive = false)
    {
        // Extract metadata
        var name = BuildDefinitionExtractors.ExtractName(change.Change.After)
            ?? BuildDefinitionExtractors.ExtractName(change.Change.Before);
        var path = BuildDefinitionExtractors.ExtractPath(change.Change.After)
            ?? BuildDefinitionExtractors.ExtractPath(change.Change.Before);
        var agentPoolName = BuildDefinitionExtractors.ExtractAgentPoolName(change.Change.After)
            ?? BuildDefinitionExtractors.ExtractAgentPoolName(change.Change.Before);
        var queueStatus = BuildDefinitionExtractors.ExtractQueueStatus(change.Change.After)
            ?? BuildDefinitionExtractors.ExtractQueueStatus(change.Change.Before);

        // Extract variables
        var (beforeVariables, afterVariables) = AzureDevOpsVariablePairs.BuildDefinition(change.Change, showSensitive);

        // Extract other blocks
        var beforeCiTriggers = BuildDefinitionBlockExtractors.ExtractCiTriggers(change.Change.Before);
        var afterCiTriggers = BuildDefinitionBlockExtractors.ExtractCiTriggers(change.Change.After);

        var beforePullRequestTriggers = BuildDefinitionBlockExtractors.ExtractPullRequestTriggers(change.Change.Before);
        var afterPullRequestTriggers = BuildDefinitionBlockExtractors.ExtractPullRequestTriggers(change.Change.After);

        var beforeSchedules = BuildDefinitionBlockExtractors.ExtractSchedules(change.Change.Before);
        var afterSchedules = BuildDefinitionBlockExtractors.ExtractSchedules(change.Change.After);

        var beforeRepositories = BuildDefinitionBlockExtractors.ExtractRepositories(change.Change.Before);
        var afterRepositories = BuildDefinitionBlockExtractors.ExtractRepositories(change.Change.After);

        var beforeJobs = BuildDefinitionBlockExtractors.ExtractJobs(change.Change.Before);
        var afterJobs = BuildDefinitionBlockExtractors.ExtractJobs(change.Change.After);

        // Determine action type (create, update, delete, forget)
        var actions = change.Change.Actions ?? Array.Empty<string>();
        var isCreate = actions.Contains("create") && !actions.Contains("delete") && !actions.Contains(TerraformActions.Forget);
        var isDeleteOrForget = (actions.Contains("delete") || actions.Contains(TerraformActions.Forget)) && !actions.Contains("create");

        if (isCreate)
        {
            return new BuildDefinitionViewModel
            {
                Name = name,
                Path = path,
                AgentPoolName = agentPoolName,
                QueueStatus = queueStatus,
                AfterVariables = BuildDefinitionFormatters.FormatVariableRows(afterVariables, providerName, valueFormatterRegistry),
                AfterCiTriggers = FormatCiTriggerRows(afterCiTriggers),
                AfterPullRequestTriggers = FormatPullRequestTriggerRows(afterPullRequestTriggers),
                AfterSchedules = FormatScheduleRows(afterSchedules),
                AfterRepositories = FormatRepositoryRows(afterRepositories, repositoryMapper, valueFormatterRegistry),
                AfterJobs = FormatJobRows(afterJobs, providerName)
            };
        }
        else if (isDeleteOrForget)
        {
            return new BuildDefinitionViewModel
            {
                Name = name,
                Path = path,
                AgentPoolName = agentPoolName,
                QueueStatus = queueStatus,
                BeforeVariables = BuildDefinitionFormatters.FormatVariableRows(beforeVariables, providerName, valueFormatterRegistry),
                BeforeCiTriggers = FormatCiTriggerRows(beforeCiTriggers),
                BeforePullRequestTriggers = FormatPullRequestTriggerRows(beforePullRequestTriggers),
                BeforeSchedules = FormatScheduleRows(beforeSchedules),
                BeforeRepositories = FormatRepositoryRows(beforeRepositories, repositoryMapper, valueFormatterRegistry),
                BeforeJobs = FormatJobRows(beforeJobs, providerName)
            };
        }
        else // update or replace
        {
            // Build variable changes using semantic diffing
            var added = BuildDefinitionChangeBuilders.BuildAdded(afterVariables, beforeVariables, providerName, valueFormatterRegistry);
            var removed = BuildDefinitionChangeBuilders.BuildRemoved(beforeVariables, afterVariables, providerName, valueFormatterRegistry);
            var modified = BuildDefinitionChangeBuilders.BuildModified(beforeVariables, afterVariables, largeValueFormat, providerName, valueFormatterRegistry);
            var unchanged = BuildDefinitionChangeBuilders.BuildUnchanged(beforeVariables, afterVariables, providerName, valueFormatterRegistry);

            var variableChanges = new List<BuildDefinitionVariableChangeRowViewModel>();
            variableChanges.AddRange(added);
            variableChanges.AddRange(modified);
            variableChanges.AddRange(removed);
            variableChanges.AddRange(unchanged);

            return new BuildDefinitionViewModel
            {
                Name = name,
                Path = path,
                AgentPoolName = agentPoolName,
                QueueStatus = queueStatus,
                VariableChanges = variableChanges,
                AfterCiTriggers = FormatCiTriggerRows(afterCiTriggers),
                BeforeCiTriggers = FormatCiTriggerRows(beforeCiTriggers),
                AfterPullRequestTriggers = FormatPullRequestTriggerRows(afterPullRequestTriggers),
                BeforePullRequestTriggers = FormatPullRequestTriggerRows(beforePullRequestTriggers),
                AfterSchedules = FormatScheduleRows(afterSchedules),
                BeforeSchedules = FormatScheduleRows(beforeSchedules),
                AfterRepositories = FormatRepositoryRows(afterRepositories, repositoryMapper, valueFormatterRegistry),
                BeforeRepositories = FormatRepositoryRows(beforeRepositories, repositoryMapper, valueFormatterRegistry),
                AfterJobs = FormatJobRows(afterJobs, providerName),
                BeforeJobs = FormatJobRows(beforeJobs, providerName)
            };
        }
    }

    /// <summary>
    /// Formats CI trigger rows from extracted values.
    /// </summary>
    /// <param name="triggers">Extracted CI trigger values.</param>
    /// <returns>Formatted CI trigger rows.</returns>
    private static List<CiTriggerRowViewModel> FormatCiTriggerRows(IReadOnlyList<CiTriggerValues> triggers)
    {
        return triggers.Select(BuildDefinitionFormatters.CreateCiTriggerRow).ToList();
    }

    /// <summary>
    /// Formats pull request trigger rows from extracted values.
    /// </summary>
    /// <param name="triggers">Extracted pull request trigger values.</param>
    /// <returns>Formatted pull request trigger rows.</returns>
    private static List<PullRequestTriggerRowViewModel> FormatPullRequestTriggerRows(IReadOnlyList<PullRequestTriggerValues> triggers)
    {
        return triggers.Select(BuildDefinitionFormatters.CreatePullRequestTriggerRow).ToList();
    }

    /// <summary>
    /// Formats schedule rows from extracted values.
    /// </summary>
    /// <param name="schedules">Extracted schedule values.</param>
    /// <returns>Formatted schedule rows.</returns>
    private static List<ScheduleRowViewModel> FormatScheduleRows(IReadOnlyList<ScheduleValues> schedules)
    {
        return schedules.Select(BuildDefinitionFormatters.CreateScheduleRow).ToList();
    }

    /// <summary>
    /// Formats repository rows from extracted values.
    /// </summary>
    /// <param name="repositories">Extracted repository values.</param>
    /// <param name="repositoryMapper">Optional mapper for resolving repository display names.</param>
    /// <param name="valueFormatterRegistry">Registry whose identity services give name-only cells with legend rows.</param>
    /// <returns>Formatted repository rows.</returns>
    private static List<RepositoryRowViewModel> FormatRepositoryRows(IReadOnlyList<RepositoryValues> repositories, AzdoRepositoryMapper? repositoryMapper, ValueFormatterRegistry? valueFormatterRegistry)
    {
        return repositories.Select(r => BuildDefinitionFormatters.CreateRepositoryRow(r, repositoryMapper, valueFormatterRegistry?.Identity)).ToList();
    }

    /// <summary>
    /// Formats job rows from extracted values.
    /// </summary>
    /// <param name="jobs">Extracted job values.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <returns>Formatted job rows.</returns>
    private static List<JobRowViewModel> FormatJobRows(IReadOnlyList<JobValues> jobs, string? providerName)
    {
        return jobs.Select(job => BuildDefinitionFormatters.CreateJobRow(job, providerName)).ToList();
    }
}
