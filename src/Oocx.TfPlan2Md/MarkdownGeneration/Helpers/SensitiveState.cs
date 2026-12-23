using System;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// One state of a resource and its marks, for <see cref="SensitivePlanMarks"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal sealed class SensitiveState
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
    /// Initializes a new instance of the <see cref="SensitiveState"/> class.
    /// </summary>
    private SensitiveState(object? value, object? marks)
    {
        _value = value;
        _original = marks;
        _marks = SensitiveMarkJson.Read(marks);
        _originalCount = _marks.CountMarks();
    }

    /// <summary>Reads the before state of a change.</summary>
    /// <param name="change">The change.</param>
    /// <returns>The state.</returns>
    internal static SensitiveState Before(Change change) => new(change.Before, change.BeforeSensitive);

    /// <summary>Reads the after state of a change.</summary>
    /// <param name="change">The change.</param>
    /// <returns>The state.</returns>
    internal static SensitiveState After(Change change) => new(change.After, change.AfterSensitive);

    /// <summary>Gets a value indicating whether the resource exists in this state.</summary>
    internal bool Exists => _value is JsonElement { ValueKind: JsonValueKind.Object };

    /// <summary>Gets the attributes of the resource; undefined when it does not exist in this state.</summary>
    internal JsonElement Value => Exists ? (JsonElement)_value! : default;

    /// <summary>Gets the marks of the attributes.</summary>
    internal SensitiveMarkNode Marks => _marks;

    /// <summary>Shares the marks of two states with each other.</summary>
    /// <param name="other">The other state.</param>
    internal void ShareWith(SensitiveState other)
    {
        if (_value is JsonElement value && other._value is JsonElement otherValue)
        {
            SensitiveMarkSharing.Share(value, _marks, otherValue, other._marks);
        }
    }

    /// <summary>Returns the marks to use, which are the original ones when none was added.</summary>
    /// <returns>The marks.</returns>
    internal object? ResultingMarks() => _marks.CountMarks() == _originalCount ? _original : SensitiveMarkJson.ToJson(_marks);

    /// <summary>
    /// Shares the marks between all states that exist, so a mark reaches every state.
    /// </summary>
    /// <param name="states">The states in the order of time.</param>
    internal static void ShareAlong(SensitiveState[] states)
    {
        // A resource that was deleted and is created again has no state in between; the marks must still cross that gap.
        var existing = Array.FindAll(states, state => state.Exists);
        for (var index = 1; index < existing.Length; index++)
        {
            existing[index - 1].ShareWith(existing[index]);
        }

        // A block can also be missing in the states in between, so with more than two states every pair is shared.
        for (var distance = existing.Length - 1; existing.Length > 2 && distance > 0; distance--)
        {
            for (var index = 0; index + distance < existing.Length; index++)
            {
                existing[index].ShareWith(existing[index + distance]);
            }
        }
    }
}
