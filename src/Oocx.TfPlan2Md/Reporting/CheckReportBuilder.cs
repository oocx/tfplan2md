using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Turns the check results of a plan into what both report formats show.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).</remarks>
internal static class CheckReportBuilder
{
    /// <summary>
    /// The text for a failed condition without a message. Terraform removes a message that refers to a sensitive or
    /// ephemeral value, and it never writes why a condition could not be evaluated.
    /// </summary>
    private const string NoMessage = "No message. The pipeline log may explain it.";

    /// <summary>The text after the messages of an instance that has a failed condition and one without a result.</summary>
    private const string AlsoNotEvaluated = "Another condition could not be evaluated. The pipeline log may explain it.";

    /// <summary>
    /// Builds the check results.
    /// </summary>
    /// <param name="checks">The results in the plan, or <c>null</c>.</param>
    /// <returns>The results, or <c>null</c> when nothing failed: passed and unknown checks need no attention.</returns>
    internal static CheckReportModel? Build(IReadOnlyList<CheckResult>? checks)
    {
        var rows = new List<CheckRow>();
        var unknown = 0;
        var passed = 0;
        foreach (var (address, status, problems) in (checks ?? []).SelectMany(Results))
        {
            switch (status)
            {
                case "fail" or "error":
                    rows.Add(new CheckRow(address, status == "error", Messages(status, problems)));
                    break;
                case "unknown":
                    unknown++;
                    break;
                case "pass":
                    passed++;
                    break;
            }
        }

        return rows.Count == 0 ? null : new CheckReportModel(rows, unknown, passed);
    }

    /// <summary>
    /// Lists the results of a checked object: one per instance, or its own when it has no instances. A failure that no
    /// instance shows is kept as a result of the object, so it cannot get lost.
    /// </summary>
    /// <param name="check">The checked object.</param>
    /// <returns>The results.</returns>
    private static IEnumerable<(string Address, string? Status, IReadOnlyList<CheckProblem> Problems)> Results(CheckResult check)
    {
        var address = check.Address?.ToDisplay ?? "(unknown address)";
        var instances = check.Instances ?? [];
        var isFailure = check.Status is "fail" or "error";
        if (instances.Count == 0 || (isFailure && !instances.Any(instance => instance.Status is "fail" or "error")))
        {
            yield return (address, check.Status, []);
        }

        foreach (var instance in instances)
        {
            yield return (instance.Address?.ToDisplay ?? address, instance.Status, instance.Problems ?? []);
        }
    }

    /// <summary>
    /// Returns the messages of a failed instance, with a hint for each missing one.
    /// </summary>
    /// <param name="status">The result of the instance.</param>
    /// <param name="problems">The failed conditions.</param>
    /// <returns>At least one text.</returns>
    private static List<string> Messages(string status, IReadOnlyList<CheckProblem> problems)
    {
        var messages = problems.Select(problem => problem.Message?.Trim() ?? string.Empty)
            .Select(message => message.Length == 0 ? NoMessage : message)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (messages.Count == 0)
        {
            messages.Add(NoMessage);
        }
        else if (status == "error")
        {
            messages.Add(AlsoNotEvaluated);
        }

        return messages;
    }
}
