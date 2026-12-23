using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Hides an old value that a newer state marks as sensitive.
/// </summary>
/// <remarks>
/// Terraform marks each state on its own, and every view hides the values that their own state marks. Only one case needs
/// more: when a plan adds a mark, the old state still has the same value without a mark. A mark never goes the other way,
/// so a value that is no longer sensitive is visible.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </remarks>
internal static class SensitiveSameValue
{
    /// <summary>
    /// Marks the values of the older state that the newer state marks in the same attribute. List indices do not
    /// matter, because elements can move. A value that the newer state also shows without a mark is public and stays visible.
    /// </summary>
    /// <param name="newer">The newer state, or another copy of the same state.</param>
    /// <param name="newerMarks">The marks of the newer state.</param>
    /// <param name="older">The older state.</param>
    /// <param name="olderMarks">The marks of the older state, to which marks are added.</param>
    /// <param name="jsonTexts">The attributes whose JSON text is compared value by value, see <see cref="SensitiveJsonText"/>.</param>
    internal static void Hide(
        JsonElement newer,
        SensitiveMarkNode newerMarks,
        JsonElement older,
        SensitiveMarkNode olderMarks,
        IReadOnlyList<string>? jsonTexts = null)
    {
        if (!newerMarks.HasMarks)
        {
            return;
        }

        var secrets = new HashSet<string>(StringComparer.Ordinal);
        var visible = new HashSet<string>(StringComparer.Ordinal);
        VisitState(newer, newerMarks, jsonTexts ?? [], (key, _, isMarked) => (isMarked ? secrets : visible).Add(key));
        VisitState(older, olderMarks, jsonTexts ?? [], (key, marks, isMarked) =>
        {
            if (!isMarked && secrets.Contains(key) && !visible.Contains(key))
            {
                marks.Mark();
            }
        });
    }

    /// <summary>
    /// Calls an action for every single value of a state. A JSON text counts as one value and also as the values in it, so
    /// that it can be compared with the same data in another form.
    /// </summary>
    private static void VisitState(
        JsonElement state,
        SensitiveMarkNode marks,
        IReadOnlyList<string> jsonTexts,
        Action<string, SensitiveMarkNode, bool> action)
    {
        Visit(state, marks, string.Empty, isMarked: false, action);
        if (state.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var name in jsonTexts)
        {
            if (state.TryGetProperty(name, out var text) && SensitiveJsonText.TryParse(text) is { } parsed)
            {
                Visit(parsed, marks.Property(name), PropertyPath(string.Empty, name), marks.IsMarked, action);
            }
        }
    }

    /// <summary>
    /// Calls an action for every single value. The path has the length of each name, so that a name with a dot is not mistaken
    /// for a nested attribute.
    /// </summary>
    private static void Visit(
        JsonElement value,
        SensitiveMarkNode marks,
        string path,
        bool isMarked,
        Action<string, SensitiveMarkNode, bool> action)
    {
        isMarked |= marks.IsMarked;
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    Visit(property.Value, marks.Property(property.Name), PropertyPath(path, property.Name), isMarked, action);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in value.EnumerateArray())
                {
                    Visit(item, marks.Item(index++), $"{path}[]", isMarked, action);
                }

                break;
            case JsonValueKind.Number or JsonValueKind.String or JsonValueKind.True or JsonValueKind.False:
                action($"{path}\n{Comparable(value)}", marks, isMarked);
                break;
        }
    }

    /// <summary>
    /// Returns the path of a property.
    /// </summary>
    private static string PropertyPath(string path, string name) => $"{path}.{name.Length}:{name}";

    /// <summary>
    /// Returns a text that is the same for equal values. The raw JSON is not: characters can be escaped, and a number
    /// can have trailing zeros.
    /// </summary>
    private static string Comparable(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.String => $"\"{value.GetString()}\"",
            JsonValueKind.Number when value.TryGetDecimal(out var number) => number.ToString("G29", CultureInfo.InvariantCulture),
            _ => value.GetRawText()
        };
}
