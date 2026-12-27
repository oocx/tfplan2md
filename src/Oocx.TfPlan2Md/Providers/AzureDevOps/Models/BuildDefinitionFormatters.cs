using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;
using static Oocx.TfPlan2Md.Providers.AzureDevOps.Models.AzureDevOpsFormatterHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Formats build definition values and change rows for Azure DevOps build definition rendering.
/// </summary>
/// <remarks>
/// Follows the pattern from VariableGroupFormatters to improve maintainability.
/// Related feature: docs/features/094-build-definition-tables/specification.md.
/// </remarks>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Formatters need many view model types to produce the correct rendering.")]
internal static class BuildDefinitionFormatters
{
    /// <summary>
    /// Cell for a name or value masked by a per-element sensitivity mark (docs/issues/167-rendering-fixes/analysis.md, D2).
    /// </summary>
    private const string MaskedCell = VariableSensitivity.MaskedCell;

    /// <summary>
    /// Formats variable values for create/delete tables.
    /// </summary>
    /// <param name="variables">Raw variable values.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted variable rows.</returns>
    public static List<BuildDefinitionVariableRowViewModel> FormatVariableRows(
        IReadOnlyList<BuildDefinitionVariableValues> variables,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return variables
            .OrderBy(variable => variable.Name, StringComparer.Ordinal)
            .Select(variable =>
            {
                var isLarge = IsLargeValue(variable, providerName, valueFormatterRegistry);
                return new BuildDefinitionVariableRowViewModel
                {
                    Name = FormatName(variable, providerName),
                    Value = isLarge ? "`(see Large values)`" : FormatVariableValue(variable, providerName, valueFormatterRegistry),
                    IsSecret = VariableSensitivity.Cell(variable.MaskedFields, "is_secret", FormatBoolean(variable.IsSecret)),
                    AllowOverride = AppendExtrasSingle(VariableSensitivity.Cell(variable.MaskedFields, "allow_override", FormatBoolean(variable.AllowOverride)), variable.DisplayExtras),
                    IsLargeValue = isLarge
                };
            })
            .ToList();
    }

    /// <summary>
    /// Creates a formatted row for an added variable.
    /// </summary>
    /// <param name="variable">Variable values from the after state.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted change row.</returns>
    public static BuildDefinitionVariableChangeRowViewModel CreateAddedRow(
        BuildDefinitionVariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry = null)
        => CreateSingleStateVariableRow(AddedChange, ActionIcons.Add, variable, providerName, valueFormatterRegistry);

    /// <summary>
    /// Creates a formatted row for a removed variable.
    /// </summary>
    /// <param name="variable">Variable values from the before state.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted change row.</returns>
    public static BuildDefinitionVariableChangeRowViewModel CreateRemovedRow(
        BuildDefinitionVariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry = null)
        => CreateSingleStateVariableRow(RemovedChange, ActionIcons.Delete, variable, providerName, valueFormatterRegistry);

    /// <summary>
    /// Creates a formatted row for an unchanged variable.
    /// </summary>
    /// <param name="variable">Variable values.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted change row.</returns>
    public static BuildDefinitionVariableChangeRowViewModel CreateUnchangedRow(
        BuildDefinitionVariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry = null)
        => CreateSingleStateVariableRow(UnchangedChange, ActionIcons.Unchanged, variable, providerName, valueFormatterRegistry);

    /// <summary>
    /// Creates a single-state variable change row (added, removed, or unchanged) without duplicating mapping logic.
    /// </summary>
    private static BuildDefinitionVariableChangeRowViewModel CreateSingleStateVariableRow(
        string change,
        string changeIcon,
        BuildDefinitionVariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        var isLarge = IsLargeValue(variable, providerName, valueFormatterRegistry);
        return new BuildDefinitionVariableChangeRowViewModel
        {
            Change = change,
            ChangeIcon = changeIcon,
            Name = FormatName(variable, providerName),
            Value = isLarge ? "`(see Large values)`" : FormatVariableValue(variable, providerName, valueFormatterRegistry),
            IsSecret = VariableSensitivity.Cell(variable.MaskedFields, "is_secret", FormatBoolean(variable.IsSecret)),
            AllowOverride = AppendExtrasSingle(VariableSensitivity.Cell(variable.MaskedFields, "allow_override", FormatBoolean(variable.AllowOverride)), variable.DisplayExtras),
            IsLargeValue = isLarge
        };
    }

    /// <summary>
    /// Creates a formatted diff row for a modified variable.
    /// </summary>
    /// <param name="before">Variable values before the change.</param>
    /// <param name="after">Variable values after the change.</param>
    /// <param name="largeValueFormat">Preferred diff format.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted diff row.</returns>
    public static BuildDefinitionVariableChangeRowViewModel CreateDiffRow(
        BuildDefinitionVariableValues before,
        BuildDefinitionVariableValues after,
        LargeValueFormat largeValueFormat,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        var format = largeValueFormat.ToString();
        var isLarge = !(HidesValue(before) || HidesValue(after))
            && (IsLargeValue(before, providerName, valueFormatterRegistry)
                || IsLargeValue(after, providerName, valueFormatterRegistry));

        // SECURITY: Mask the side on which a variable is secret or marked; the other side stays visible.
        string valueDisplay;
        if (HidesValue(before) || HidesValue(after))
        {
            valueDisplay = VariableSensitivity.ValueCell(
                HidesValue(before) ? null : before.Value ?? string.Empty,
                HidesValue(after) ? null : after.Value ?? string.Empty,
                before.IsSecret || after.IsSecret,
                format);
        }
        else if (isLarge)
        {
            valueDisplay = "`(see Large values)`";
        }
        else
        {
            valueDisplay = FormatVariableValueDiff(before, after, format, providerName, valueFormatterRegistry);
        }

        return new BuildDefinitionVariableChangeRowViewModel
        {
            Change = ModifiedChange,
            ChangeIcon = ActionIcons.Update,
            Name = FormatName(after, providerName),
            Value = valueDisplay,
            IsSecret = VariableSensitivity.DiffCell(before.MaskedFields, after.MaskedFields, "is_secret", FormatBooleanDiff(before.IsSecret, after.IsSecret, format), ConvertBoolToString(before.IsSecret), ConvertBoolToString(after.IsSecret), format),
            AllowOverride = AppendMaskedExtrasDiff(
                VariableSensitivity.DiffCell(before.MaskedFields, after.MaskedFields, "allow_override", FormatBooleanDiff(before.AllowOverride, after.AllowOverride, format), ConvertBoolToString(before.AllowOverride), ConvertBoolToString(after.AllowOverride), format),
                before.ExtraAttributes,
                after.ExtraAttributes,
                before.MaskedFields,
                after.MaskedFields,
                largeValueFormat),
            IsLargeValue = isLarge
        };
    }

    /// <summary>
    /// Formats a variable value, showing "(sensitive / hidden)" for secrets.
    /// SECURITY: This method ensures secret values are NEVER displayed.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted value.</returns>
    private static string FormatVariableValue(
        BuildDefinitionVariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        // SECURITY: Always mask secret variables
        if (variable.IsSecret)
        {
            return "`(sensitive / hidden)`";
        }

        if (variable.IsValueMasked)
        {
            return MaskedCell;
        }

        if (string.IsNullOrEmpty(variable.Value))
        {
            return "-";
        }

        if (valueFormatterRegistry is not null)
        {
            var resolved = valueFormatterRegistry.TryFormatTable(
                new ServiceResolutionContext(providerName, "azuredevops_build_definition", "value", variable.Value));
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                return resolved;
            }
        }

        return $"`{EscapeMarkdown(variable.Value)}`";
    }

    /// <summary>
    /// Formats a variable value diff for non-secret variables.
    /// </summary>
    /// <param name="before">Before variable.</param>
    /// <param name="after">After variable.</param>
    /// <param name="format">Diff format.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted diff or single value.</returns>
    private static string FormatVariableValueDiff(
        BuildDefinitionVariableValues before,
        BuildDefinitionVariableValues after,
        string format,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        var beforeStr = string.IsNullOrEmpty(before.Value) ? "-" : before.Value;
        var afterStr = string.IsNullOrEmpty(after.Value) ? "-" : after.Value;

        if (beforeStr == afterStr
            && !string.IsNullOrEmpty(after.Value)
            && valueFormatterRegistry is not null)
        {
            var resolved = valueFormatterRegistry.TryFormatTable(
                new ServiceResolutionContext(providerName, "azuredevops_build_definition", "value", after.Value));
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                return resolved;
            }
        }

        var beforePlain = ResolvePlainLargeValue(
            beforeStr, "value", providerName, "azuredevops_build_definition", valueFormatterRegistry, null);
        var afterPlain = ResolvePlainLargeValue(
            afterStr, "value", providerName, "azuredevops_build_definition", valueFormatterRegistry, null);

        return FormatDiff(beforePlain, afterPlain, format);
    }

    /// <summary>
    /// Formats a boolean value or displays dash for null.
    /// </summary>
    /// <param name="value">The boolean value.</param>
    /// <returns>Formatted string.</returns>
    private static string FormatBoolean(bool? value)
    {
        if (value == null)
        {
            return "-";
        }

        var icon = value.Value ? "✅" : "❌";
        var text = value.Value ? "true" : "false";
        return $"`{icon}{NonBreakingSpace}{text}`";
    }

    /// <summary>
    /// Formats a boolean diff.
    /// </summary>
    /// <param name="before">Before value.</param>
    /// <param name="after">After value.</param>
    /// <param name="format">Diff format.</param>
    /// <returns>Formatted diff or single value.</returns>
    private static string FormatBooleanDiff(bool? before, bool? after, string format)
    {
        var beforeStr = ConvertBoolToString(before);
        var afterStr = ConvertBoolToString(after);

        if (beforeStr == afterStr)
        {
            return FormatBoolean(after);
        }

        return FormatDiff(beforeStr, afterStr, format);
    }

    /// <summary>
    /// Formats a list of branch filters or other string arrays.
    /// </summary>
    /// <param name="filters">The list of filters.</param>
    /// <returns>Formatted comma-separated list or dash.</returns>
    private static string FormatStringList(IReadOnlyList<string>? filters)
    {
        if (filters == null || filters.Count == 0)
        {
            return "-";
        }

        return string.Join(", ", filters.Select(f => $"`{EscapeMarkdown(f)}`"));
    }

    /// <summary>
    /// Formats a time from hours and minutes.
    /// </summary>
    /// <param name="hours">The hours value.</param>
    /// <param name="minutes">The minutes value.</param>
    /// <returns>Formatted time as HH:MM or dash.</returns>
    private static string FormatTime(int? hours, int? minutes)
    {
        if (hours == null || minutes == null)
        {
            return "-";
        }

        return $"`{hours.Value:D2}:{minutes.Value:D2}`";
    }

    /// <summary>
    /// Formats the name cell; a name with a per-element sensitivity mark is masked (docs/issues/167-rendering-fixes/analysis.md, D3).
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <param name="providerName">The provider name for semantic formatting.</param>
    /// <returns>The name cell.</returns>
    private static string FormatName(BuildDefinitionVariableValues variable, string? providerName)
        => variable.IsNameMasked ? MaskedCell : FormatAttributeValueTable("name", variable.Name, providerName);

    /// <summary>
    /// Checks whether the value cell is masked, because the variable is secret or its value is marked sensitive.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <returns><c>true</c> when the value must not be shown.</returns>
    private static bool HidesValue(BuildDefinitionVariableValues variable) => variable.IsSecret || variable.IsValueMasked;

    /// <summary>
    /// Determines if a variable value should be treated as large.
    /// Secret variables are never large (value is masked). Single-line values exceeding 100 characters
    /// remain inline when a registered value formatter resolves them.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>True if large; otherwise false.</returns>
    private static bool IsLargeValue(
        BuildDefinitionVariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        // SECURITY: Secret or sensitive-marked variables are never large (value is masked)
        if (HidesValue(variable))
        {
            return false;
        }

        return MarkdownHelpers.IsLargeValue(
            variable.Value,
            providerName,
            "azuredevops_build_definition",
            "value",
            valueFormatterRegistry);
    }

    /// <summary>
    /// Creates a formatted row for a CI trigger block.
    /// </summary>
    /// <param name="trigger">CI trigger values.</param>
    /// <returns>Formatted CI trigger row.</returns>
    public static CiTriggerRowViewModel CreateCiTriggerRow(CiTriggerValues trigger)
    {
        return new CiTriggerRowViewModel
        {
            UseYaml = VariableSensitivity.Cell(trigger.MaskedFields, "use_yaml", FormatBoolean(trigger.UseYaml)),
            Override = AppendExtrasSingle(FormatStringList(trigger.Override), trigger.ExtraAttributes)
        };
    }

    /// <summary>
    /// Creates a formatted row for a pull request trigger block.
    /// </summary>
    /// <param name="trigger">Pull request trigger values.</param>
    /// <returns>Formatted pull request trigger row.</returns>
    public static PullRequestTriggerRowViewModel CreatePullRequestTriggerRow(PullRequestTriggerValues trigger)
    {
        return new PullRequestTriggerRowViewModel
        {
            UseYaml = VariableSensitivity.Cell(trigger.MaskedFields, "use_yaml", FormatBoolean(trigger.UseYaml)),
            Override = FormatStringList(trigger.Override),
            ForksEnabled = VariableSensitivity.Cell(trigger.MaskedFields, "forks.enabled", FormatBoolean(trigger.ForksEnabled)),
            ForksCommentRequirement = AppendExtrasSingle(
                FormatOptionalString(trigger.ForksCommentRequirement),
                trigger.ExtraAttributes)
        };
    }

    /// <summary>
    /// Creates a formatted row for a schedule block.
    /// </summary>
    /// <param name="schedule">Schedule values.</param>
    /// <returns>Formatted schedule row.</returns>
    public static ScheduleRowViewModel CreateScheduleRow(ScheduleValues schedule)
    {
        return new ScheduleRowViewModel
        {
            BranchFilters = FormatStringList(schedule.BranchFilters),
            DaysToBuild = FormatStringList(schedule.DaysToBuild),
            ScheduleOnlyWithChanges = VariableSensitivity.Cell(
                schedule.MaskedFields,
                "schedule_only_with_changes",
                FormatBoolean(schedule.ScheduleOnlyWithChanges)),
            StartTime = schedule.MaskedFields.Contains("start_hours") || schedule.MaskedFields.Contains("start_minutes")
                ? MaskedCell
                : FormatTime(schedule.StartHours, schedule.StartMinutes),
            TimeZone = AppendExtrasSingle(FormatOptionalString(schedule.TimeZone), schedule.ExtraAttributes)
        };
    }

    /// <summary>
    /// Creates a formatted row for a repository block.
    /// </summary>
    /// <param name="repository">Repository values.</param>
    /// <param name="repositoryMapper">Optional mapper for resolving repository display names.</param>
    /// <param name="identity">Identity services; when active a mapped repository shows its name only with a legend row (feature 147, R3).</param>
    /// <returns>Formatted repository row.</returns>
    public static RepositoryRowViewModel CreateRepositoryRow(RepositoryValues repository, AzdoRepositoryMapper? repositoryMapper = null, MarkdownGeneration.Identity.IdentityServices? identity = null)
    {
        string formattedRepoId;
        if (string.IsNullOrEmpty(repository.RepoId))
        {
            formattedRepoId = "-";
        }
        else if (repositoryMapper != null
            && AzdoFormatterHelper.TryFormat(repository.RepoId, repositoryMapper.GetName, "🗃️", identity, "azdoRepositories") is { } resolved
            && identity?.IsActive == true)
        {
            formattedRepoId = MarkdownGeneration.Helpers.DisplayValueMarkdown.TableCell(resolved, identity.Markers);
        }
        else if (repositoryMapper != null)
        {
            formattedRepoId = FormatIconValueTable(repositoryMapper.GetEntityName(repository.RepoId));
        }
        else
        {
            formattedRepoId = FormatIconValueTable($"🗃️\u00A0{repository.RepoId}");
        }

        return new RepositoryRowViewModel
        {
            RepoType = FormatOptionalString(repository.RepoType),
            RepoId = formattedRepoId,
            BranchName = string.IsNullOrEmpty(repository.BranchName)
                ? "-"
                : FormatIconValueTable($"⎇\u00A0{repository.BranchName}"),
            YmlPath = FormatOptionalString(repository.YmlPath),
            ReportBuildStatus = VariableSensitivity.Cell(
                repository.MaskedFields,
                "report_build_status",
                FormatBoolean(repository.ReportBuildStatus)),
            ServiceConnectionId = AppendExtrasSingle(
                FormatOptionalString(repository.ServiceConnectionId),
                repository.ExtraAttributes),
            GithubEnterpriseUrl = FormatOptionalString(repository.GithubEnterpriseUrl)
        };
    }

    /// <summary>
    /// Creates a formatted row for a job block.
    /// </summary>
    /// <param name="job">Job values.</param>
    /// <param name="providerName">The Terraform provider name for semantic formatting.</param>
    /// <returns>Formatted job row.</returns>
    public static JobRowViewModel CreateJobRow(JobValues job, string? providerName)
    {
        return new JobRowViewModel
        {
            Name = string.IsNullOrEmpty(job.Name) ? "-" : FormatAttributeValueTable("name", job.Name, providerName),
            Condition = FormatOptionalString(job.Condition),
            TimeoutInMinutes = AppendExtrasSingle(
                VariableSensitivity.Cell(
                    job.MaskedFields,
                    "timeout_in_minutes",
                    job.TimeoutInMinutes.HasValue ? $"`{job.TimeoutInMinutes.Value}`" : "-"),
                job.ExtraAttributes)
        };
    }
}
