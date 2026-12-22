using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Applies <see cref="SensitiveMarkSharing"/> to every resource of a plan. The drift of a resource and its planned change
/// describe the same resource at three points in time, so they share their marks too: a value hidden in the planned
/// change must not be shown in the drift section.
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
        var drift = plan.ResourceDrift?.ToList();
        var driftByAddress = (drift ?? [])
            .Select((resource, index) => (Key: (resource.Address, resource.Deposed), index))
            .ToLookup(entry => entry.Key, entry => entry.index);
        var changes = plan.ResourceChanges.ToList();
        for (var index = 0; index < changes.Count; index++)
        {
            var resource = changes[index];
            var driftIndices = driftByAddress[(resource.Address, resource.Deposed)]
                .Concat(resource.PreviousAddress is null ? [] : driftByAddress[(resource.PreviousAddress, resource.Deposed)])
                .Distinct()
                .ToList();
            foreach (var driftIndex in driftIndices)
            {
                var (sharedDrift, sharedChange) = Share(drift![driftIndex].Change, changes[index].Change);
                drift[driftIndex] = drift[driftIndex] with { Change = sharedDrift };
                changes[index] = changes[index] with { Change = sharedChange };
            }

            if (driftIndices.Count == 0)
            {
                changes[index] = resource with { Change = Share(resource.Change) };
            }
        }

        // Drift without a planned change was not reached above. Sharing twice changes nothing.
        drift = drift?.ConvertAll(resource => resource with { Change = Share(resource.Change) });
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
    private static Change Share(Change change)
    {
        if (!HasMarks(change))
        {
            return change;
        }

        var states = new[] { State.Before(change), State.After(change) };
        ShareAlong(states);
        return Apply(change, states[0], states[1]);
    }

    /// <summary>
    /// Shares the marks between the states of a drift and the planned change that starts where the drift ended.
    /// </summary>
    private static (Change Drift, Change Planned) Share(Change drift, Change planned)
    {
        if (!HasMarks(drift) && !HasMarks(planned))
        {
            return (drift, planned);
        }

        var states = new[] { State.Before(drift), State.After(drift), State.Before(planned), State.After(planned) };
        ShareAlong(states);
        return (Apply(drift, states[0], states[1]), Apply(planned, states[2], states[3]));
    }

    /// <summary>
    /// Shares the marks between neighbouring states, forwards and then backwards, so a mark reaches every state.
    /// </summary>
    private static void ShareAlong(State[] states)
    {
        // A resource that was deleted and is created again has no state in between; the marks must still cross that gap.
        var existing = Array.FindAll(states, state => state.Exists);
        for (var index = 1; index < existing.Length; index++)
        {
            existing[index - 1].ShareWith(existing[index]);
        }

        for (var index = existing.Length - 2; index > 0; index--)
        {
            existing[index - 1].ShareWith(existing[index]);
        }
    }

    /// <summary>
    /// Returns the change with the marks of its two states. Unchanged marks keep their original structure.
    /// </summary>
    private static Change Apply(Change change, State before, State after)
        => change with { BeforeSensitive = before.ResultingMarks(), AfterSensitive = after.ResultingMarks() };

    /// <summary>
    /// Returns whether either state of a change has a sensitive value.
    /// </summary>
    private static bool HasMarks(Change change)
        => new[] { change.BeforeSensitive, change.AfterSensitive }.OfType<JsonElement>().Any(SensitiveStateMasker.HasTrueMark);

    /// <summary>
    /// One state of a resource and its marks.
    /// </summary>
    private sealed class State
    {
        /// <summary>The state.</summary>
        private readonly object? _value;

        /// <summary>The marks as they are in the plan.</summary>
        private readonly object? _original;

        /// <summary>The marks, with those of the other states added.</summary>
        private readonly SensitiveMarkNode _marks;

        /// <summary>The number of marks in the plan.</summary>
        private readonly int _originalCount;

        /// <summary>
        /// Initializes a new instance of the <see cref="State"/> class.
        /// </summary>
        private State(object? value, object? marks)
        {
            _value = value;
            _original = marks;
            _marks = SensitiveMarkJson.Read(marks);
            _originalCount = _marks.CountMarks();
        }

        /// <summary>Reads the before state of a change.</summary>
        internal static State Before(Change change) => new(change.Before, change.BeforeSensitive);

        /// <summary>Reads the after state of a change.</summary>
        internal static State After(Change change) => new(change.After, change.AfterSensitive);

        /// <summary>Gets a value indicating whether the resource exists in this state.</summary>
        internal bool Exists => _value is JsonElement { ValueKind: JsonValueKind.Object };

        /// <summary>Shares the marks of two states with each other.</summary>
        internal void ShareWith(State other)
        {
            if (_value is JsonElement value && other._value is JsonElement otherValue)
            {
                SensitiveMarkSharing.Share(value, _marks, otherValue, other._marks);
            }
        }

        /// <summary>Returns the marks to use, which are the original ones when none was added.</summary>
        internal object? ResultingMarks() => _marks.CountMarks() == _originalCount ? _original : SensitiveMarkJson.ToJson(_marks);
    }
}
