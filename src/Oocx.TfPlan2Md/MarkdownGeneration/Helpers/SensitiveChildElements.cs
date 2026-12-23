using System;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Shares the marks between one child resource and the blocks or members of its parent that are the same child, for
/// <see cref="SensitiveChildMarks"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveChildElements
{
    /// <summary>
    /// Hides the values of a child in one resource that the other resource marks in the same or a newer state.
    /// </summary>
    /// <param name="parent">The parent.</param>
    /// <param name="child">The child resource.</param>
    /// <param name="relationship">How the two belong together.</param>
    internal static void Share(SensitiveChildResource parent, SensitiveChildResource child, ParentChildRelationship relationship)
    {
        foreach (var parentState in parent.States)
        {
            foreach (var childState in child.States)
            {
                var isChildNewer = child.IsAfter(childState) && !parent.IsAfter(parentState);
                var isParentNewer = parent.IsAfter(parentState) && !child.IsAfter(childState);
                ShareElements(parentState, childState, relationship, toParent: !isParentNewer, toChild: !isChildNewer);
            }
        }
    }

    /// <summary>
    /// Finds the blocks or members of the parent that are the child and hides their values.
    /// </summary>
    private static void ShareElements(SensitiveState parent, SensitiveState child, ParentChildRelationship relationship, bool toParent, bool toChild)
    {
        if (!parent.Value.TryGetProperty(relationship.InlineAttributeName!, out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var listMarks = parent.Marks.IsMarked ? parent.Marks : parent.Marks.Property(relationship.InlineAttributeName!);
        var name = SensitiveChildResource.Text(child.Value, "name");
        var index = 0;
        foreach (var element in list.EnumerateArray())
        {
            var marks = listMarks.Item(index++);
            var isMarked = listMarks.IsMarked || marks.IsMarked;
            if (element.ValueKind == JsonValueKind.Object && name is not null && SensitiveChildResource.Text(element, "name") == name)
            {
                foreach (var property in element.EnumerateObject().Where(property => child.Value.TryGetProperty(property.Name, out _)))
                {
                    var own = new Side(property.Value, marks.Property(property.Name), isMarked);
                    var other = new Side(child.Value.GetProperty(property.Name), child.Marks.Property(property.Name), child.Marks.IsMarked);
                    ShareValue(own, other, toParent, toChild);
                }
            }
            else if (element.ValueKind == JsonValueKind.String
                && relationship.DriftMatching?.ChildMemberAttribute is { } member
                && child.Value.TryGetProperty(member, out var members))
            {
                ShareMember(new Side(element, marks, isMarked), new Side(members, child.Marks.Property(member), child.Marks.IsMarked), toParent, toChild);
            }
        }
    }

    /// <summary>
    /// Shares the mark of a member with the child resource, which has one member or a list of them. Member ids are compared
    /// without case, as in the drift section.
    /// </summary>
    private static void ShareMember(Side member, Side members, bool toParent, bool toChild)
    {
        var isList = members.Value.ValueKind == JsonValueKind.Array;
        var index = 0;
        foreach (var value in isList ? members.Value.EnumerateArray().ToList() : [members.Value])
        {
            var other = isList ? new Side(value, members.Marks.Item(index++), members.IsMarked || members.Marks.IsMarked) : members;
            if (value.ValueKind == JsonValueKind.String && string.Equals(value.GetString(), member.Value.GetString(), StringComparison.OrdinalIgnoreCase))
            {
                ShareValue(member, other, toParent, toChild);
            }
        }
    }

    /// <summary>
    /// Hides a value in the parent, the child resource or both.
    /// </summary>
    private static void ShareValue(Side parent, Side child, bool toParent, bool toChild)
    {
        if (toParent)
        {
            child.HideIn(parent);
        }

        if (toChild)
        {
            parent.HideIn(child);
        }
    }

    /// <summary>
    /// A value in one of the two resources with its marks.
    /// </summary>
    /// <param name="Value">The value.</param>
    /// <param name="Marks">The marks of the value.</param>
    /// <param name="IsMarked">Whether something around the value is marked.</param>
    private sealed record Side(JsonElement Value, SensitiveMarkNode Marks, bool IsMarked)
    {
        /// <summary>
        /// Hides the value of the other resource where it is the same and marked here.
        /// </summary>
        /// <param name="other">The value in the other resource.</param>
        internal void HideIn(Side other)
        {
            var marks = Marks;
            if (IsMarked)
            {
                marks = new SensitiveMarkNode();
                marks.Mark();
            }

            SensitiveSameValue.Hide(Value, marks, other.Value, other.Marks);
        }
    }
}
