using System;
using System.Collections.Generic;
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

    /// <summary>The attributes whose JSON text is shown value by value.</summary>
    private readonly IReadOnlyList<string> _keptTexts;

    /// <summary>
    /// Initializes a new instance of the <see cref="SensitiveState"/> class.
    /// </summary>
    private SensitiveState(object? value, object? marks, string? resourceType)
    {
        _keptTexts = SensitiveJsonText.AttributesOf(resourceType);
        _value = value;
        _original = marks;
        _marks = SensitiveMarkJson.Read(marks);
        _originalCount = _marks.CountMarks();
    }

    /// <summary>Reads the before state of a change.</summary>
    /// <param name="change">The change.</param>
    /// <param name="resourceType">The type of the resource.</param>
    /// <returns>The state.</returns>
    internal static SensitiveState Before(Change change, string? resourceType) => new(change.Before, change.BeforeSensitive, resourceType);

    /// <summary>Reads the after state of a change.</summary>
    /// <param name="change">The change.</param>
    /// <param name="resourceType">The type of the resource.</param>
    /// <returns>The state.</returns>
    internal static SensitiveState After(Change change, string? resourceType) => new(change.After, change.AfterSensitive, resourceType);

    /// <summary>Gets a value indicating whether the resource exists in this state.</summary>
    internal bool Exists => _value is JsonElement { ValueKind: JsonValueKind.Object };

    /// <summary>Gets the attributes of the resource; undefined when it does not exist in this state.</summary>
    internal JsonElement Value => Exists ? (JsonElement)_value! : default;

    /// <summary>Gets the marks of the attributes.</summary>
    internal SensitiveMarkNode Marks => _marks;

    /// <summary>Hides the values of an older state that this state marks as sensitive.</summary>
    /// <param name="older">The older state.</param>
    internal void HideIn(SensitiveState older)
    {
        if (_value is JsonElement value && older._value is JsonElement olderValue)
        {
            SensitiveSameValue.Hide(value, _marks, olderValue, older._marks);
        }
    }

    /// <summary>
    /// Returns the state and the marks to use, which are the original ones when nothing was added. Values that are hidden
    /// inside a text are replaced in it.
    /// </summary>
    /// <returns>The state and its marks.</returns>
    internal (object? Value, object? Marks) Result()
    {
        var value = _value;
        if (value is JsonElement state && _marks.HasMarksInText(state))
        {
            using var document = JsonDocument.Parse(SensitiveTextMask.MaskState(state.GetRawText(), _marks, _keptTexts));
            value = document.RootElement.Clone();
        }

        return (value, _marks.CountMarks() == _originalCount ? _original : SensitiveMarkJson.ToJson(_marks));
    }

    /// <summary>
    /// Hides in every state the values that a newer state marks as sensitive.
    /// </summary>
    /// <param name="states">The states in the order of time.</param>
    internal static void HideOldValues(SensitiveState[] states)
    {
        var existing = Array.FindAll(states, state => state.Exists);
        for (var newer = existing.Length - 1; newer > 0; newer--)
        {
            for (var older = 0; older < newer; older++)
            {
                existing[newer].HideIn(existing[older]);
            }
        }
    }
}
