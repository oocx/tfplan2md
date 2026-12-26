using Oocx.TfPlan2Md.HtmlGeneration.Explanations;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html.Explanations;

/// <summary>
/// Explains the schedule of an Azure Container Apps job.
/// </summary>
/// <remarks>
/// Container Apps reads five-field cron expressions in UTC. Source, checked on 2026-12-26:
/// https://learn.microsoft.com/azure/container-apps/jobs#scheduled-jobs.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal sealed class ContainerAppJobScheduleExplainer : IValueExplainer
{
    /// <inheritdoc/>
    public ValueDescription? Describe(string resourceType, string path, string value)
    {
        if (!string.Equals(resourceType, "azurerm_container_app_job", StringComparison.OrdinalIgnoreCase)
            || !("." + path).EndsWith(".cron_expression", StringComparison.Ordinal)
            || CronSchedule.TryParse(value) is not { } schedule)
        {
            return null;
        }

        // A week says nothing about a schedule by day of the month.
        return new ValueDescription(schedule.Describe("UTC")) { Week = schedule.MonthDays is null ? schedule : null };
    }
}
