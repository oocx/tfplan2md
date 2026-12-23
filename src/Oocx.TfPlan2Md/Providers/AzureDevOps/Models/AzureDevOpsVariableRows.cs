using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Reads the attribute rows and the unknown marks of the variable lists for <see cref="AzureDevOpsVariableTable"/>.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Moved from AzureDevOpsVariableTable: joins the attribute rows, the named elements and the plan state (docs/features/171-html-output/).")]
internal static class AzureDevOpsVariableRows
{
    /// <summary>
    /// Returns whether the lists are readable: a list, or a variable name, that is known only after apply cannot be
    /// matched by name, and the table would then report variables as removed.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="lists">The names of the variable lists.</param>
    /// <returns>Whether every variable can be matched by name.</returns>
    internal static bool IsReadable(ResourceChangeModel change, IReadOnlyList<string> lists)
    {
        if (change.ResourceChange!.Change.AfterUnknown is not JsonElement { ValueKind: JsonValueKind.Object } unknown)
        {
            return change.ResourceChange.Change.AfterUnknown is not JsonElement { ValueKind: JsonValueKind.True };
        }

        return !lists.Any(list => unknown.TryGetProperty(list, out var marks)
            && (marks.ValueKind == JsonValueKind.True
                || (marks.ValueKind == JsonValueKind.Array && marks.EnumerateArray().Any(element =>
                    element.ValueKind == JsonValueKind.True
                    || (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.True)))));
    }

    /// <summary>
    /// Returns whether a variable with one of the names has a value that is known only after apply. The marks of the plan
    /// tell which one; the rows do not, because a secret variable hides the rows of all variables with its name.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="lists">The names of the variable lists.</param>
    /// <param name="names">The variable names.</param>
    /// <returns>Whether there is such a value.</returns>
    internal static bool HasUnknownValue(ResourceChangeModel change, IReadOnlyList<string> lists, HashSet<string> names)
        => names.Count > 0
            && change.ResourceChange!.Change is { AfterUnknown: JsonElement { ValueKind: JsonValueKind.Object } unknown } raw
            && lists.Any(list => unknown.TryGetProperty(list, out var marks)
                && marks.ValueKind == JsonValueKind.Array
                && marks.EnumerateArray()
                    .Select((mark, index) => (mark, Name: NameAt(raw.After, list, index)))
                    .Any(item => item.Name is not null && names.Contains(item.Name) && HasTrue(item.mark)));

    /// <summary>
    /// Assigns the attribute rows of the variable lists to variable names. A row of the whole list, or of an element
    /// without a readable name, is assigned to none and stays in the generic table.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="lists">The names of the variable lists.</param>
    /// <returns>The rows of each variable name.</returns>
    internal static Dictionary<string, List<(AttributeChangeModel Row, string Field)>> Map(ResourceChangeModel change, IReadOnlyList<string> lists)
    {
        var mapped = new Dictionary<string, List<(AttributeChangeModel Row, string Field)>>(StringComparer.OrdinalIgnoreCase);
        var named = change.NamedElements.Where(element => lists.Contains(element.ListName)).ToDictionary(element => element.Path, element => element.Name, StringComparer.Ordinal);
        foreach (var row in change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Distinct(ReferenceEqualityComparer.Instance).Cast<AttributeChangeModel>())
        {
            string? name = null;
            var field = string.Empty;
            if (row.ElementPath is { } path && named.TryGetValue(path, out var elementName))
            {
                (name, field) = (elementName, row.RelativeName);
            }
            else if (lists.FirstOrDefault(list => row.Name.StartsWith(list + "[", StringComparison.Ordinal)) is { } list
                && row.Name.IndexOf("].", list.Length, StringComparison.Ordinal) is var end and > 0
                && int.TryParse(row.Name.AsSpan(list.Length + 1, end - list.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                (name, field) = (NameAt(change.AfterJson, list, index) ?? NameAt(change.BeforeJson, list, index), row.Name[(end + 2)..]);
            }

            if (name is null)
            {
                continue;
            }

            if (!mapped.TryGetValue(name, out var rows))
            {
                mapped[name] = rows = [];
            }

            rows.Add((row, field));
        }

        return mapped;
    }

    /// <summary>Returns whether a mark, or a mark below it, is set.</summary>
    private static bool HasTrue(JsonElement mark) => mark.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Object => mark.EnumerateObject().Any(property => HasTrue(property.Value)),
        JsonValueKind.Array => mark.EnumerateArray().Any(HasTrue),
        _ => false,
    };

    /// <summary>Returns the name of the variable at a position of a list.</summary>
    private static string? NameAt(object? state, string list, int index)
        => ElementState.Navigate(state, list) is { ValueKind: JsonValueKind.Array } array
            && index < array.GetArrayLength()
            && array[index].ValueKind == JsonValueKind.Object
            && array[index].TryGetProperty("name", out var name)
            && name.ValueKind == JsonValueKind.String
                ? name.GetString()
                : null;
}
