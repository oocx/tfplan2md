using System.Globalization;
using Oocx.TfPlan2Md.Diagnostics;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the principal mapping part of the debug section: how the mapping file loaded, its counts and the IDs that failed to resolve.
/// </summary>
/// <remarks>
/// Related feature: docs/features/026 (debug output).
/// </remarks>
internal static class DebugPrincipalMappingView
{
    /// <summary>
    /// Writes the principal mapping diagnostics.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="report">The diagnostics.</param>
    internal static void Write(HtmlWriter html, DiagnosticReport report)
    {
        html.Element("h3", "Principal mapping");
        html.Start("p").Text(report.PrincipalMappingLoadedSuccessfully ? "Loaded successfully from " : "Failed to load from ")
            .Code(report.PrincipalMappingFilePath ?? string.Empty).End();

        var facts = new List<string>();
        if (report.PrincipalTypeCount.Count > 0)
        {
            facts.Add("Found " + string.Join(", ", report.PrincipalTypeCount.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => $"{Count(entry.Value)} {entry.Key}")));
        }

        AddCount(facts, report.SubscriptionCount, "subscription", "subscriptions");
        AddCount(facts, report.ManagementGroupCount, "management group", "management groups");
        AddCount(facts, report.TenantCount, "tenant", "tenants");
        AddCount(facts, report.RoleCount, "custom role", "custom roles");
        AddCount(facts, report.AzdoUserCount, "azdo user", "azdo users");
        AddCount(facts, report.AzdoGroupCount, "azdo group", "azdo groups");
        AddCount(facts, report.AzdoProjectCount, "azdo project", "azdo projects");
        AddCount(facts, report.AzdoRepositoryCount, "azdo repository", "azdo repositories");
        AddFailureFacts(facts, report);
        WriteList(html, facts);
        DebugSolutionsView.Write(html, report.PrincipalMappingErrorType);


        if (report.FailedResolutions.Count > 0)
        {
            html.Element("p", $"Failed to resolve {Count(report.FailedResolutions.Count)} {(report.FailedResolutions.Count == 1 ? "mapping" : "mappings")}:");
            html.Start("ul");
            foreach (var failure in report.FailedResolutions)
            {
                html.Start("li").Text(failure.Type + " ").Code(failure.Id).Text(" (referenced in ").Code(failure.ResourceAddress).Text(")");
                if (!string.IsNullOrWhiteSpace(failure.Reason))
                {
                    html.Text(" - " + failure.Reason);
                }

                html.End();
            }

            html.End();
        }
    }

    /// <summary>
    /// Adds the facts about a mapping file that failed to load.
    /// </summary>
    /// <param name="facts">The facts.</param>
    /// <param name="report">The diagnostics.</param>
    private static void AddFailureFacts(List<string> facts, DiagnosticReport report)
    {
        if (report.PrincipalMappingFileExists is { } fileExists)
        {
            facts.Add("File exists: " + (fileExists ? "✅" : "❌"));
        }

        if (report.PrincipalMappingDirectoryExists is { } directoryExists)
        {
            facts.Add("Directory exists: " + (directoryExists ? "✅" : "❌"));
        }

        if (report.PrincipalMappingErrorType is { } errorType)
        {
            facts.Add("Error type: " + errorType);
        }

        if (!string.IsNullOrEmpty(report.PrincipalMappingErrorMessage))
        {
            facts.Add("Error message: " + report.PrincipalMappingErrorMessage);
        }

        if (!string.IsNullOrEmpty(report.PrincipalMappingErrorDetails))
        {
            facts.Add("Details: " + report.PrincipalMappingErrorDetails);
        }
    }

    /// <summary>
    /// Adds a counted fact when the count is not zero.
    /// </summary>
    /// <param name="facts">The facts.</param>
    /// <param name="count">The count.</param>
    /// <param name="singular">The singular noun.</param>
    /// <param name="plural">The plural noun.</param>
    private static void AddCount(List<string> facts, int count, string singular, string plural)
    {
        if (count > 0)
        {
            facts.Add($"Found {Count(count)} {(count == 1 ? singular : plural)}");
        }
    }

    /// <summary>
    /// Writes a list of texts, or nothing for none.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="items">The texts.</param>
    private static void WriteList(HtmlWriter html, List<string> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        html.Start("ul");
        foreach (var item in items)
        {
            html.Element("li", item);
        }

        html.End();
    }

    /// <summary>
    /// Formats a count.
    /// </summary>
    /// <param name="count">The count.</param>
    /// <returns>The text.</returns>
    private static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);
}
