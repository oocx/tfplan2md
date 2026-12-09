using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using static Oocx.TfPlan2Md.Providers.AzureDevOps.Models.BuildDefinitionExtractors;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Extracts nested build definition block arrays (triggers, schedules, repositories, jobs)
/// from Terraform JSON state while preserving uncolumned properties.
/// Related feature: docs/features/094-build-definition-tables/specification.md.
/// </summary>
internal static class BuildDefinitionBlockExtractors
{
    private static readonly HashSet<string> CiTriggerColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "use_yaml", "override"
    };

    private static readonly HashSet<string> PullRequestTriggerColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "use_yaml", "override", "forks", "comment_required"
    };

    private static readonly HashSet<string> ForksColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "enabled"
    };

    private static readonly HashSet<string> ScheduleColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "branch_filter", "days_to_build", "schedule_only_with_changes", "start_hours", "start_minutes", "time_zone"
    };

    private static readonly HashSet<string> RepositoryColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "repo_type", "repo_id", "branch_name", "yml_path", "report_build_status", "service_connection_id", "github_enterprise_url"
    };

    private static readonly HashSet<string> JobColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "name", "condition", "timeout_in_minutes"
    };

    /// <summary>
    /// Extracts CI trigger blocks from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Collection of CI trigger block values.</returns>
    public static IReadOnlyList<CiTriggerValues> ExtractCiTriggers(object? state)
    {
        if (!TryGetBlockArray(state, "ci_trigger", out var ciElement))
        {
            return Array.Empty<CiTriggerValues>();
        }

        var triggers = new List<CiTriggerValues>();
        foreach (var triggerElement in ciElement.EnumerateArray())
        {
            if (triggerElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            triggers.Add(new CiTriggerValues(
                GetNullableBool(triggerElement, "use_yaml"),
                GetStringArray(triggerElement, "override"),
                UncolumnedAttributeHelper.Extract(triggerElement, CiTriggerColumnKeys))
            {
                MaskedFields = MaskedTypedFields(triggerElement, string.Empty, "use_yaml")
            });
        }

        return triggers;
    }

    /// <summary>
    /// Extracts pull request trigger blocks from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Collection of pull request trigger block values.</returns>
    public static IReadOnlyList<PullRequestTriggerValues> ExtractPullRequestTriggers(object? state)
    {
        if (!TryGetBlockArray(state, "pull_request_trigger", out var prElement))
        {
            return Array.Empty<PullRequestTriggerValues>();
        }

        var triggers = new List<PullRequestTriggerValues>();
        foreach (var triggerElement in prElement.EnumerateArray())
        {
            if (triggerElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var triggerExtras = UncolumnedAttributeHelper.Extract(triggerElement, PullRequestTriggerColumnKeys);
            bool? forksEnabled = null;
            var masked = new HashSet<string>(MaskedTypedFields(triggerElement, string.Empty, "use_yaml"), StringComparer.Ordinal);
            if (triggerElement.TryGetProperty("forks", out var forksElement) && forksElement.ValueKind == JsonValueKind.Object)
            {
                forksEnabled = GetNullableBool(forksElement, "enabled");
                masked.UnionWith(MaskedTypedFields(forksElement, "forks.", "enabled"));
                triggerExtras = UncolumnedAttributeHelper.Merge(
                    triggerExtras,
                    UncolumnedAttributeHelper.Extract(forksElement, ForksColumnKeys));
            }

            triggers.Add(new PullRequestTriggerValues(
                GetNullableBool(triggerElement, "use_yaml"),
                GetStringArray(triggerElement, "override"),
                forksEnabled,
                GetString(triggerElement, "comment_required"),
                triggerExtras)
            {
                MaskedFields = masked
            });
        }

        return triggers;
    }

    /// <summary>
    /// Extracts schedule blocks from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Collection of schedule block values.</returns>
    public static IReadOnlyList<ScheduleValues> ExtractSchedules(object? state)
    {
        if (!TryGetBlockArray(state, "schedules", out var schedElement))
        {
            return Array.Empty<ScheduleValues>();
        }

        var schedules = new List<ScheduleValues>();
        foreach (var scheduleElement in schedElement.EnumerateArray())
        {
            if (scheduleElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            schedules.Add(new ScheduleValues(
                ExtractScheduleBranchFilters(scheduleElement),
                GetStringArray(scheduleElement, "days_to_build"),
                GetNullableBool(scheduleElement, "schedule_only_with_changes"),
                GetNullableInt(scheduleElement, "start_hours"),
                GetNullableInt(scheduleElement, "start_minutes"),
                GetString(scheduleElement, "time_zone"),
                UncolumnedAttributeHelper.Extract(scheduleElement, ScheduleColumnKeys))
            {
                MaskedFields = MaskedTypedFields(scheduleElement, string.Empty, "schedule_only_with_changes", "start_hours", "start_minutes")
            });
        }

        return schedules;
    }

    /// <summary>
    /// Extracts repository blocks from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Collection of repository block values.</returns>
    public static IReadOnlyList<RepositoryValues> ExtractRepositories(object? state)
    {
        if (!TryGetBlockArray(state, "repository", out var repoElement))
        {
            return Array.Empty<RepositoryValues>();
        }

        var repositories = new List<RepositoryValues>();
        foreach (var repositoryElement in repoElement.EnumerateArray())
        {
            if (repositoryElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            repositories.Add(new RepositoryValues(
                GetString(repositoryElement, "repo_type"),
                GetString(repositoryElement, "repo_id"),
                GetString(repositoryElement, "branch_name"),
                GetString(repositoryElement, "yml_path"),
                GetNullableBool(repositoryElement, "report_build_status"),
                GetString(repositoryElement, "service_connection_id"),
                GetString(repositoryElement, "github_enterprise_url"),
                UncolumnedAttributeHelper.Extract(repositoryElement, RepositoryColumnKeys))
            {
                MaskedFields = MaskedTypedFields(repositoryElement, string.Empty, "report_build_status")
            });
        }

        return repositories;
    }

    /// <summary>
    /// Extracts job blocks from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Collection of job block values.</returns>
    public static IReadOnlyList<JobValues> ExtractJobs(object? state)
    {
        if (!TryGetBlockArray(state, "jobs", out var jobsElement))
        {
            return Array.Empty<JobValues>();
        }

        var jobs = new List<JobValues>();
        foreach (var jobElement in jobsElement.EnumerateArray())
        {
            if (jobElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            jobs.Add(new JobValues(
                GetString(jobElement, "name"),
                GetString(jobElement, "condition"),
                GetNullableInt(jobElement, "timeout_in_minutes"),
                UncolumnedAttributeHelper.Extract(jobElement, JobColumnKeys))
            {
                MaskedFields = MaskedTypedFields(jobElement, string.Empty, "timeout_in_minutes")
            });
        }

        return jobs;
    }

    /// <summary>
    /// Extracts schedule branch filters, supporting both string lists and Terraform <c>include</c>/<c>exclude</c> objects.
    /// </summary>
    /// <param name="scheduleElement">JSON schedule object to inspect.</param>
    /// <returns>List of included and prefixed excluded branch patterns.</returns>
    private static IReadOnlyList<string> ExtractScheduleBranchFilters(JsonElement scheduleElement)
    {
        if (!scheduleElement.TryGetProperty("branch_filter", out var property) || property.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        var items = new List<string>();
        foreach (var item in property.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var value = item.GetString();
                if (!string.IsNullOrEmpty(value))
                {
                    items.Add(value);
                }

                continue;
            }

            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            items.AddRange(GetStringArray(item, "include"));
            foreach (var excluded in GetStringArray(item, "exclude"))
            {
                items.Add($"exclude: {excluded}");
            }
        }

        return items;
    }

    /// <summary>
    /// Attempts to resolve an array block property from a resource state object.
    /// </summary>
    /// <param name="state">State object to inspect.</param>
    /// <param name="propertyName">Block property name.</param>
    /// <param name="arrayElement">Resolved JSON array element when present.</param>
    /// <returns><c>true</c> if the property is an array; otherwise <c>false</c>.</returns>
    private static bool TryGetBlockArray(object? state, string propertyName, out JsonElement arrayElement)
    {
        if (state is JsonElement element
            && element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out arrayElement)
            && arrayElement.ValueKind == JsonValueKind.Array)
        {
            return true;
        }

        arrayElement = default;
        return false;
    }
}

/// <summary>
/// Internal record holding extracted CI trigger values from Terraform state.
/// </summary>
internal record CiTriggerValues(
    bool? UseYaml,
    IReadOnlyList<string> Override,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>Gets the typed fields whose value is sensitive and shows as <c>(sensitive)</c> (Maintainer decision 5).</summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = NoTypedFieldsMasked.Set;
}

/// <summary>
/// Internal record holding extracted pull request trigger values from Terraform state.
/// </summary>
internal record PullRequestTriggerValues(
    bool? UseYaml,
    IReadOnlyList<string> Override,
    bool? ForksEnabled,
    string? ForksCommentRequirement,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>Gets the typed fields whose value is sensitive and shows as <c>(sensitive)</c> (Maintainer decision 5).</summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = NoTypedFieldsMasked.Set;
}

/// <summary>
/// Internal record holding extracted schedule values from Terraform state.
/// </summary>
internal record ScheduleValues(
    IReadOnlyList<string> BranchFilters,
    IReadOnlyList<string> DaysToBuild,
    bool? ScheduleOnlyWithChanges,
    int? StartHours,
    int? StartMinutes,
    string? TimeZone,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>Gets the typed fields whose value is sensitive and shows as <c>(sensitive)</c> (Maintainer decision 5).</summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = NoTypedFieldsMasked.Set;
}

/// <summary>
/// Internal record holding extracted repository values from Terraform state.
/// </summary>
internal record RepositoryValues(
    string? RepoType,
    string? RepoId,
    string? BranchName,
    string? YmlPath,
    bool? ReportBuildStatus,
    string? ServiceConnectionId,
    string? GithubEnterpriseUrl,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>Gets the typed fields whose value is sensitive and shows as <c>(sensitive)</c> (Maintainer decision 5).</summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = NoTypedFieldsMasked.Set;
}

/// <summary>
/// Internal record holding extracted job values from Terraform state.
/// </summary>
internal record JobValues(
    string? Name,
    string? Condition,
    int? TimeoutInMinutes,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>Gets the typed fields whose value is sensitive and shows as <c>(sensitive)</c> (Maintainer decision 5).</summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = NoTypedFieldsMasked.Set;
}

/// <summary>
/// The shared empty set of masked typed fields for block values without sensitive typed fields.
/// </summary>
internal static class NoTypedFieldsMasked
{
    /// <summary>Gets the empty set.</summary>
    internal static IReadOnlySet<string> Set { get; } = new HashSet<string>(StringComparer.Ordinal);
}
