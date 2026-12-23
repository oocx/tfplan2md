using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Collects the marks that belong to a resource in the prior state, for <see cref="SensitivePriorState"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveMarksByAddress
{
    /// <summary>
    /// Collects the marks of all changed and drifted resources.
    /// </summary>
    /// <param name="changes">The planned changes, with shared marks.</param>
    /// <param name="drift">The drifted resources, with shared marks.</param>
    /// <returns>The marks by resource address. Resources without marks are left out.</returns>
    internal static Dictionary<string, SensitiveMarkNode> Collect(IReadOnlyList<ResourceChange> changes, IReadOnlyList<ResourceChange> drift)
    {
        var marks = new Dictionary<string, SensitiveMarkNode>(System.StringComparer.Ordinal);
        AddMarks(marks, changes, change => change.BeforeSensitive);
        AddMarks(marks, drift, change => change.AfterSensitive);
        return marks;
    }

    /// <summary>
    /// Collects the marks of one state of each resource. Deposed objects are left out, because they are separate objects.
    /// </summary>
    private static void AddMarks(
        Dictionary<string, SensitiveMarkNode> marks,
        IReadOnlyList<ResourceChange> resources,
        System.Func<Change, object?> marksOf)
    {
        foreach (var resource in resources)
        {
            var node = SensitiveMarkJson.Read(marksOf(resource.Change));
            if (!string.IsNullOrEmpty(resource.Deposed) || !node.HasMarks)
            {
                continue;
            }

            // The prior state can still have the resource at the address it had before a move.
            foreach (var address in new[] { resource.Address, resource.PreviousAddress }.OfType<string>())
            {
                AddTo(marks, address, node);
            }
        }
    }

    /// <summary>
    /// Adds the marks of one resource.
    /// </summary>
    private static void AddTo(Dictionary<string, SensitiveMarkNode> marks, string address, SensitiveMarkNode node)
    {
        if (marks.TryGetValue(address, out var existing) && !ReferenceEquals(existing, node))
        {
            SensitiveMarkJson.ReadInto(existing, SensitiveMarkJson.ToJson(node));
        }
        else
        {
            marks[address] = node;
        }
    }
}
