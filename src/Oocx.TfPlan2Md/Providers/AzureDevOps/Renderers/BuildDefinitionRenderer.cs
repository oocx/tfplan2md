using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Renders <c>azuredevops_build_definition</c> resources by composing variable and trigger/repository/schedule/job
/// tables onto <see cref="DefaultResourceRenderer"/> so unconsumed top-level attributes, changed header fields,
/// changed trigger/repository diffs, large variable values, findings, annotations, and actions are never dropped.
/// Masks secret variables cleanly while ensuring changed blocks expose full Before/After diffs.
/// Related features: docs/features/094-build-definition-tables/specification.md,
/// docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Renderer orchestrates build definition view model tables and DefaultResourceRenderer hooks.")]
internal sealed class BuildDefinitionRenderer : AzureDevOpsDelegatingRenderer
{
    /// <summary>
    /// Top-level header attributes rendered cleanly in paragraphs when single-sided, small, and unchanged.
    /// </summary>
    private static readonly HashSet<string> HeaderAttributeNames = new(StringComparer.Ordinal)
    {
        "name",
        "path",
        "agent_pool_name",
        "queue_status"
    };

    /// <summary>
    /// Optional mapper for resolving repository display names.
    /// Related feature: docs/features/096-azdo-repo-mapping-and-icons/specification.md.
    /// </summary>
    private readonly AzdoRepositoryMapper? _repositoryMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildDefinitionRenderer"/> class.
    /// </summary>
    /// <param name="repositoryMapper">Optional mapper for Azure DevOps repository display names.</param>
    public BuildDefinitionRenderer(AzdoRepositoryMapper? repositoryMapper = null)
        : base("azuredevops_build_definition")
    {
        _repositoryMapper = repositoryMapper;
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        // Fall back to default renderer when raw parsing data is unavailable.
        if (change.ResourceChange is null)
        {
            base.Render(writer, change, context);
            return;
        }

        var largeValueFormat = ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget);
        // The header and block tables read the masked state, so sensitive values show as (sensitive) in place; the
        // variables table masks by is_secret and per-element marks itself (docs/issues/167-rendering-fixes/analysis.md, scope D).
        var viewModel = BuildDefinitionViewModelFactory.Build(change.MaskedResourceChange("variable")!, change.ProviderName, largeValueFormat, _repositoryMapper, context.ValueFormatterRegistry, context.ShowSensitive);

        var delegatedHeaders = AzureDevOpsCompositionSupport.GetDelegatedHeaderAttributes(change, HeaderAttributeNames);
        var secretNames = CollectSecretVariableNames(change.ResourceChange.Change.Before, change.ResourceChange.Change.After);
        var largeVariablePaths = AzureDevOpsCompositionSupport.GetLargeNonSecretVariableValuePaths(change, secretNames);

        var customBlocks = new CustomBlockSelection(
            RenderCiTriggers: AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, "ci_trigger"),
            RenderPullRequestTriggers: AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, "pull_request_trigger"),
            RenderSchedules: AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, "schedules"),
            RenderRepositories: AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, "repository"),
            RenderJobs: AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, "jobs"));

        var hasCustomContent = HasAnyHeaderParagraph(viewModel, delegatedHeaders)
            || HasVisibleVariableSection(change, context, viewModel)
            || HasVisibleSupplementarySection(viewModel, customBlocks);

        var composedRenderer = new DefaultResourceRenderer(new DefaultResourceRendererOptions
        {
            RenderPreTableSection = (w, _, _) => RenderHeaderParagraphs(w, viewModel, delegatedHeaders),
            RenderAdditionalSection = (w, model, ctx) =>
            {
                var isForget = string.Equals(model.Action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);
                RenderVariableSection(w, model, ctx, viewModel, isForget);
                RenderSupplementarySections(w, viewModel, customBlocks, isForget);
            },
            ExcludePath = (_, _, path) => ShouldExcludePath(path, delegatedHeaders, largeVariablePaths, customBlocks),
            SuppressNoChangesMessage = (_, _) => hasCustomContent
        });

        composedRenderer.Render(writer, change, context);
    }

    /// <summary>
    /// Collects variable names flagged <c>is_secret = true</c> on either side so secret values never reach <c>Large values</c>.
    /// </summary>
    /// <param name="beforeState">Before JSON payload.</param>
    /// <param name="afterState">After JSON payload.</param>
    /// <returns>Case-insensitive set of secret variable names.</returns>
    internal static HashSet<string> CollectSecretVariableNames(object? beforeState, object? afterState)
    {
        var secretNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in BuildDefinitionExtractors.ExtractVariables(beforeState))
        {
            if (v.IsSecret && !string.IsNullOrEmpty(v.Name))
            {
                secretNames.Add(v.Name);
            }
        }

        foreach (var v in BuildDefinitionExtractors.ExtractVariables(afterState))
        {
            if (v.IsSecret && !string.IsNullOrEmpty(v.Name))
            {
                secretNames.Add(v.Name);
            }
        }

        return secretNames;
    }

    /// <summary>
    /// Determines whether an attribute path is already handled by <see cref="BuildDefinitionRenderer"/> sections.
    /// </summary>
    private static bool ShouldExcludePath(
        string path,
        HashSet<string> delegatedHeaders,
        HashSet<string> largeVariablePaths,
        CustomBlockSelection blocks)
    {
        if (HeaderAttributeNames.Contains(path))
        {
            return !delegatedHeaders.Contains(path);
        }

        if (AzureDevOpsCompositionSupport.ShouldExcludeVariablePath(path, largeVariablePaths))
        {
            return true;
        }

        return (blocks.RenderCiTriggers && AzureDevOpsCompositionSupport.MatchesBlockPath(path, "ci_trigger"))
            || (blocks.RenderPullRequestTriggers && AzureDevOpsCompositionSupport.MatchesBlockPath(path, "pull_request_trigger"))
            || (blocks.RenderSchedules && AzureDevOpsCompositionSupport.MatchesBlockPath(path, "schedules"))
            || (blocks.RenderRepositories && AzureDevOpsCompositionSupport.MatchesBlockPath(path, "repository"))
            || (blocks.RenderJobs && AzureDevOpsCompositionSupport.MatchesBlockPath(path, "jobs"));
    }

    /// <summary>
    /// Determines whether any unchanged small header paragraph will render in the pre-table section.
    /// </summary>
    private static bool HasAnyHeaderParagraph(BuildDefinitionViewModel viewModel, HashSet<string> delegatedHeaders)
        => (!delegatedHeaders.Contains("name") && !string.IsNullOrWhiteSpace(viewModel.Name))
           || (!delegatedHeaders.Contains("path") && !string.IsNullOrWhiteSpace(viewModel.Path))
           || (!delegatedHeaders.Contains("agent_pool_name") && !string.IsNullOrWhiteSpace(viewModel.AgentPoolName))
           || (!delegatedHeaders.Contains("queue_status") && !string.IsNullOrWhiteSpace(viewModel.QueueStatus));

    /// <summary>
    /// Renders unchanged, small build definition header fields above the attribute table.
    /// </summary>
    private static void RenderHeaderParagraphs(
        MarkdownWriter writer,
        BuildDefinitionViewModel viewModel,
        HashSet<string> delegatedHeaders)
    {
        var rendered = false;
        if (!delegatedHeaders.Contains("name") && !string.IsNullOrWhiteSpace(viewModel.Name))
        {
            writer.Paragraph($"**Build Definition:** <code>{MarkdownHelpers.EscapeMarkdown(viewModel.Name)}</code>");
            rendered = true;
        }

        if (!delegatedHeaders.Contains("path") && !string.IsNullOrWhiteSpace(viewModel.Path))
        {
            writer.Paragraph($"**Path:** <code>{MarkdownHelpers.EscapeMarkdown(viewModel.Path)}</code>");
            rendered = true;
        }

        if (!delegatedHeaders.Contains("agent_pool_name") && !string.IsNullOrWhiteSpace(viewModel.AgentPoolName))
        {
            writer.Paragraph($"**Agent Pool:** <code>{MarkdownHelpers.EscapeMarkdown(viewModel.AgentPoolName)}</code>");
            rendered = true;
        }

        if (!delegatedHeaders.Contains("queue_status") && !string.IsNullOrWhiteSpace(viewModel.QueueStatus))
        {
            writer.Paragraph($"**Queue Status:** <code>{MarkdownHelpers.EscapeMarkdown(viewModel.QueueStatus)}</code>");
            rendered = true;
        }

        if (rendered)
        {
            writer.BlankLine();
        }
    }

    /// <summary>
    /// Determines whether the Variables section will emit at least one row for the active change.
    /// </summary>
    private static bool HasVisibleVariableSection(ResourceChangeModel change, IRenderContext context, BuildDefinitionViewModel viewModel)
    {
        if (IsUpdateOrReplace(change))
        {
            return VisibleChanges(viewModel.VariableChanges, context, vc => vc.ChangeIcon).Count > 0;
        }

        return viewModel.VariableChanges.Count > 0
            || viewModel.AfterVariables.Count > 0
            || viewModel.BeforeVariables.Count > 0;
    }

    /// <summary>
    /// Determines whether any supplementary block table will render in <c>RenderSupplementarySections</c>.
    /// </summary>
    private static bool HasVisibleSupplementarySection(BuildDefinitionViewModel viewModel, CustomBlockSelection blocks)
        => (blocks.RenderCiTriggers && (viewModel.AfterCiTriggers.Count > 0 || viewModel.BeforeCiTriggers.Count > 0))
           || (blocks.RenderPullRequestTriggers && (viewModel.AfterPullRequestTriggers.Count > 0 || viewModel.BeforePullRequestTriggers.Count > 0))
           || (blocks.RenderSchedules && (viewModel.AfterSchedules.Count > 0 || viewModel.BeforeSchedules.Count > 0))
           || (blocks.RenderRepositories && (viewModel.AfterRepositories.Count > 0 || viewModel.BeforeRepositories.Count > 0))
           || (blocks.RenderJobs && (viewModel.AfterJobs.Count > 0 || viewModel.BeforeJobs.Count > 0));

    /// <summary>
    /// Renders the Variables table matching the resource action (delta columns on update/replace, flat otherwise).
    /// </summary>
    private static void RenderVariableSection(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context, BuildDefinitionViewModel viewModel, bool isForget)
    {
        if (IsUpdateOrReplace(change))
        {
            var visibleChanges = VisibleChanges(viewModel.VariableChanges, context, vc => vc.ChangeIcon);
            if (visibleChanges.Count > 0)
            {
                RenderVariableChangesTable(writer, visibleChanges);
            }
        }
        else if (viewModel.VariableChanges.Count > 0)
        {
            RenderVariableChangesTable(writer, viewModel.VariableChanges);
        }
        else if (viewModel.AfterVariables.Count > 0)
        {
            RenderVariablesTable(writer, viewModel.AfterVariables, heading: "Variables");
        }
        else if (viewModel.BeforeVariables.Count > 0)
        {
            RenderVariablesTable(writer, viewModel.BeforeVariables, heading: isForget ? "Variables (removed from state)" : "Variables (being deleted)");
        }
    }

    /// <summary>
    /// Renders single-sided or unchanged trigger, schedule, repository, and job tables not delegated to <see cref="DefaultResourceRenderer"/>.
    /// </summary>
    private static void RenderSupplementarySections(
        MarkdownWriter writer,
        BuildDefinitionViewModel viewModel,
        CustomBlockSelection blocks,
        bool isForget)
    {
        var beforeSuffix = isForget ? "removed from state" : "being deleted";

        if (blocks.RenderCiTriggers)
        {
            RenderActiveOrBefore(viewModel.AfterCiTriggers, viewModel.BeforeCiTriggers, rows => RenderCiTriggersTable(writer, rows, "CI Triggers"), rows => RenderCiTriggersTable(writer, rows, $"CI Triggers ({beforeSuffix})"));
        }

        if (blocks.RenderPullRequestTriggers)
        {
            RenderActiveOrBefore(viewModel.AfterPullRequestTriggers, viewModel.BeforePullRequestTriggers, rows => RenderPullRequestTriggersTable(writer, rows, "Pull Request Triggers"), rows => RenderPullRequestTriggersTable(writer, rows, $"Pull Request Triggers ({beforeSuffix})"));
        }

        if (blocks.RenderSchedules)
        {
            RenderActiveOrBefore(viewModel.AfterSchedules, viewModel.BeforeSchedules, rows => RenderSchedulesTable(writer, rows, "Schedules"), rows => RenderSchedulesTable(writer, rows, $"Schedules ({beforeSuffix})"));
        }

        if (blocks.RenderRepositories)
        {
            RenderActiveOrBefore(viewModel.AfterRepositories, viewModel.BeforeRepositories, rows => RenderRepositoriesTable(writer, rows, "Repository"), rows => RenderRepositoriesTable(writer, rows, $"Repository ({beforeSuffix})"));
        }

        if (blocks.RenderJobs)
        {
            RenderActiveOrBefore(viewModel.AfterJobs, viewModel.BeforeJobs, rows => RenderJobsTable(writer, rows, "Jobs"), rows => RenderJobsTable(writer, rows, $"Jobs ({beforeSuffix})"));
        }
    }

    /// <summary>
    /// Dispatches rendering to the after-state table when populated, falling back to before-state rows on delete/forget.
    /// </summary>
    private static void RenderActiveOrBefore<T>(
        IReadOnlyList<T> afterRows,
        IReadOnlyList<T> beforeRows,
        Action<IReadOnlyList<T>> renderAfter,
        Action<IReadOnlyList<T>> renderBefore)
    {
        if (afterRows.Count > 0)
        {
            renderAfter(afterRows);
        }
        else if (beforeRows.Count > 0)
        {
            renderBefore(beforeRows);
        }
    }

    /// <summary>
    /// Renders a create/delete/forget variable table without a Change column.
    /// </summary>
    private static void RenderVariablesTable(MarkdownWriter writer, IReadOnlyList<BuildDefinitionVariableRowViewModel> variables, string heading)
    {
        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.Raw("| Name | Value | Secret | Allow Override |\n");
        writer.Raw("| ---- | ----- | ------ | -------------- |\n");
        foreach (var v in variables)
        {
            writer.TableRow([v.Name, v.Value, v.IsSecret, v.AllowOverride]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders an update/replace variable change table with a Change indicator column.
    /// </summary>
    private static void RenderVariableChangesTable(MarkdownWriter writer, IReadOnlyList<BuildDefinitionVariableChangeRowViewModel> changes)
    {
        writer.ResourceHeading("Variables", 4);
        writer.BlankLine();
        writer.Raw("| Change | Name | Value | Secret | Allow Override |\n");
        writer.Raw("| ------ | ---- | ----- | ------ | -------------- |\n");
        foreach (var vc in changes)
        {
            writer.TableRow([vc.ChangeIcon, vc.Name, vc.Value, vc.IsSecret, vc.AllowOverride]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders a CI triggers table.
    /// </summary>
    private static void RenderCiTriggersTable(MarkdownWriter writer, IReadOnlyList<CiTriggerRowViewModel> triggers, string heading)
    {
        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.Raw("| Use YAML | Override Branch Filters |\n");
        writer.Raw("| -------- | ----------------------- |\n");
        foreach (var t in triggers)
        {
            writer.TableRow([t.UseYaml, t.Override]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders a pull request triggers table.
    /// </summary>
    private static void RenderPullRequestTriggersTable(MarkdownWriter writer, IReadOnlyList<PullRequestTriggerRowViewModel> triggers, string heading)
    {
        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.Raw("| Use YAML | Override Branch Filters | Forks Enabled | Forks Comment Requirement |\n");
        writer.Raw("| -------- | ----------------------- | ------------- | ------------------------- |\n");
        foreach (var t in triggers)
        {
            writer.TableRow([t.UseYaml, t.Override, t.ForksEnabled, t.ForksCommentRequirement]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders a schedules table.
    /// </summary>
    private static void RenderSchedulesTable(MarkdownWriter writer, IReadOnlyList<ScheduleRowViewModel> schedules, string heading)
    {
        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.Raw("| Branch Filters | Days | Only With Changes | Start Time | Time Zone |\n");
        writer.Raw("| -------------- | ---- | ----------------- | ---------- | --------- |\n");
        foreach (var s in schedules)
        {
            writer.TableRow([s.BranchFilters, s.DaysToBuild, s.ScheduleOnlyWithChanges, s.StartTime, s.TimeZone]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders a repository configuration table, conditionally adding <c>GitHub Enterprise URL</c> when populated.
    /// </summary>
    private static void RenderRepositoriesTable(MarkdownWriter writer, IReadOnlyList<RepositoryRowViewModel> repositories, string heading)
    {
        var includeEnterpriseUrl = repositories.Any(r => !string.IsNullOrEmpty(r.GithubEnterpriseUrl) && !string.Equals(r.GithubEnterpriseUrl, "-", StringComparison.Ordinal));
        writer.ResourceHeading(heading, 4);
        writer.BlankLine();

        if (includeEnterpriseUrl)
        {
            writer.Raw("| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection | GitHub Enterprise URL |\n");
            writer.Raw("| ---- | ------- | ------ | --------- | ------------- | ------------------ | --------------------- |\n");
            foreach (var r in repositories)
            {
                writer.TableRow([r.RepoType, r.RepoId, r.BranchName, r.YmlPath, r.ReportBuildStatus, r.ServiceConnectionId, r.GithubEnterpriseUrl]);
            }
        }
        else
        {
            writer.Raw("| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection |\n");
            writer.Raw("| ---- | ------- | ------ | --------- | ------------- | ------------------ |\n");
            foreach (var r in repositories)
            {
                writer.TableRow([r.RepoType, r.RepoId, r.BranchName, r.YmlPath, r.ReportBuildStatus, r.ServiceConnectionId]);
            }
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders a jobs table.
    /// </summary>
    private static void RenderJobsTable(MarkdownWriter writer, IReadOnlyList<JobRowViewModel> jobs, string heading)
    {
        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.Raw("| Name | Condition | Timeout (min) |\n");
        writer.Raw("| ---- | --------- | ------------- |\n");
        foreach (var j in jobs)
        {
            writer.TableRow([j.Name, j.Condition, j.TimeoutInMinutes]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Flags indicating which nested build-definition blocks remain rendered by custom tables vs <see cref="DefaultResourceRenderer"/>.
    /// </summary>
    private sealed record CustomBlockSelection(
        bool RenderCiTriggers,
        bool RenderPullRequestTriggers,
        bool RenderSchedules,
        bool RenderRepositories,
        bool RenderJobs);
}
