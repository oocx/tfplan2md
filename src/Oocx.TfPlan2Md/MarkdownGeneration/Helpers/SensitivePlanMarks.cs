using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Applies <see cref="SensitiveSameValue"/> to every resource of a plan. The drift of a resource and its planned change
/// describe the same resource at three points in time: a value that the planned change marks must not be shown in the
/// drift section.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitivePlanMarks
{
    /// <summary>
    /// Returns the plan with shared marks. A plan without sensitive values is returned as it is.
    /// </summary>
    /// <param name="plan">The parsed plan.</param>
    /// <returns>The plan to build the report from.</returns>
    internal static TerraformPlan Share(TerraformPlan plan)
    {
        var priorMarks = SensitivePriorMarks.Read(plan.PriorState);
        var drift = plan.ResourceDrift?.Select(resource => SensitivePriorMarks.AddTo(resource, priorMarks, isDrift: true)).ToList();
        var driftByAddress = (drift ?? [])
            .Select((resource, index) => (Key: (resource.Address, resource.Deposed), index))
            .ToLookup(entry => entry.Key, entry => entry.index);
        var changes = plan.ResourceChanges.Select(resource => SensitivePriorMarks.AddTo(resource, priorMarks, isDrift: false)).ToList();
        for (var index = 0; index < changes.Count; index++)
        {
            var resource = changes[index];
            var driftIndices = driftByAddress[(resource.Address, resource.Deposed)]
                .Concat(resource.PreviousAddress is null ? [] : driftByAddress[(resource.PreviousAddress, resource.Deposed)])
                .Distinct()
                .ToList();
            foreach (var driftIndex in driftIndices)
            {
                var (sharedDrift, sharedChange) = Share(drift![driftIndex].Change, changes[index].Change, resource.Type);
                drift[driftIndex] = drift[driftIndex] with { Change = sharedDrift };
                changes[index] = changes[index] with { Change = sharedChange };
            }

            if (driftIndices.Count == 0)
            {
                changes[index] = resource with { Change = Share(resource.Change, resource.Type) };
            }
        }

        // Drift without a planned change was not reached above. Doing it twice changes nothing.
        drift = drift?.ConvertAll(resource => resource with { Change = Share(resource.Change, resource.Type) });
        return plan with
        {
            ResourceChanges = changes,
            ResourceDrift = drift,
            PriorState = SensitivePriorState.Share(plan.PriorState, changes, drift ?? [])
        };
    }

    /// <summary>
    /// Shares the marks between the two states of one change.
    /// </summary>
    private static Change Share(Change change, string? resourceType)
    {
        if (!HasMarks(change))
        {
            return change;
        }

        var states = new[] { SensitiveState.Before(change, resourceType), SensitiveState.After(change, resourceType) };
        SensitiveState.HideOldValues(states);
        return Apply(change, states[0], states[1]);
    }

    /// <summary>
    /// Shares the marks between the states of a drift and the planned change that starts where the drift ended.
    /// </summary>
    private static (Change Drift, Change Planned) Share(Change drift, Change planned, string? resourceType)
    {
        if (!HasMarks(drift) && !HasMarks(planned))
        {
            return (drift, planned);
        }

        var states = new[] { SensitiveState.Before(drift, resourceType), SensitiveState.After(drift, resourceType), SensitiveState.Before(planned, resourceType), SensitiveState.After(planned, resourceType) };
        SensitiveState.HideOldValues(states);

        // The end of the drift is the start of the planned change, so their marks count for each other.
        states[1].HideIn(states[2]);
        return (Apply(drift, states[0], states[1]), Apply(planned, states[2], states[3]));
    }

    /// <summary>
    /// Returns the change with its two states and their marks. Unchanged marks keep their original structure.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="before">The state before the change.</param>
    /// <param name="after">The state after the change.</param>
    /// <returns>The change with the marks.</returns>
    internal static Change Apply(Change change, SensitiveState before, SensitiveState after)
    {
        var (beforeValue, beforeMarks) = before.Result();
        var (afterValue, afterMarks) = after.Result();
        return change with { Before = beforeValue, BeforeSensitive = beforeMarks, After = afterValue, AfterSensitive = afterMarks };
    }

    /// <summary>
    /// Returns whether either state of a change has a sensitive value.
    /// </summary>
    private static bool HasMarks(Change change)
        => new[] { change.BeforeSensitive, change.AfterSensitive }.OfType<JsonElement>().Any(SensitiveStateMasker.HasTrueMark);
}
