using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// The part of <see cref="SensitiveMarkSharing"/> for list elements of which nothing says which ones belong together, for
/// example a block without a name that moved and changed at the same time.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveMarkSpreading
{
    /// <summary>
    /// Marks an attribute in every element when one element marks it. This can hide a public value of another element, but
    /// showing the wrong one could reveal a secret.
    /// </summary>
    /// <param name="elements">The elements of both states.</param>
    internal static void Spread(List<SensitiveListElement> elements)
    {
        var paths = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (var element in elements)
        {
            Visit(element.Value, element.Marks, RootOf(element), (path, marks) =>
            {
                if (marks.IsMarked)
                {
                    paths.Add(path);
                }
            });
        }

        foreach (var element in elements)
        {
            Visit(element.Value, element.Marks, RootOf(element), (path, marks) =>
            {
                if (paths.Contains(path))
                {
                    marks.Mark();
                }
            });
        }
    }

    /// <summary>
    /// Returns the start of an element's paths, which keeps the mark of a single value apart from that of a whole block.
    /// </summary>
    private static string RootOf(SensitiveListElement element)
        => element.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array ? "block" : "value";

    /// <summary>
    /// Calls an action for a value and everything in it, with the path without indices. Plain list entries are left out,
    /// see <see cref="SensitiveMarkSharing"/>.
    /// </summary>
    private static void Visit(JsonElement value, SensitiveMarkNode marks, string path, System.Action<string, SensitiveMarkNode> action)
    {
        action(path, marks);
        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                Visit(property.Value, marks.Property(property.Name), $"{path}.{property.Name}", action);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array && !SensitiveListElement.IsPlainList(value))
        {
            foreach (var (item, index) in value.EnumerateArray().Select((item, index) => (item, index)))
            {
                Visit(item, marks.Item(index), $"{path}[]", action);
            }
        }
    }
}
