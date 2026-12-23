using System;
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
    /// Shares the marks of a parent and a child resource in all their states.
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
                ShareElements(parentState, childState, relationship);
            }
        }
    }

    /// <summary>
    /// Shares the marks of the blocks or members in the parent that are the child.
    /// </summary>
    private static void ShareElements(SensitiveState parent, SensitiveState child, ParentChildRelationship relationship)
    {
        if (!parent.Value.TryGetProperty(relationship.InlineAttributeName!, out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var name = SensitiveChildResource.Text(child.Value, "name");
        var index = 0;
        foreach (var element in list.EnumerateArray())
        {
            var position = index++;
            if (element.ValueKind == JsonValueKind.Object && name is not null && SensitiveChildResource.Text(element, "name") == name)
            {
                ShareBlock(element, parent.Marks.Property(relationship.InlineAttributeName!).Item(position), child);
            }
            else if (element.ValueKind == JsonValueKind.String && relationship.DriftMatching?.ChildMemberAttribute is { } member)
            {
                ShareMember(element, parent.Marks.Property(relationship.InlineAttributeName!).Item(position), child, member);
            }
        }
    }

    /// <summary>
    /// Shares the marks of the attributes that a block and a child resource both have. The attributes are shared one by one,
    /// so a fully marked block does not hide the attribute that connects the resource to its parent.
    /// </summary>
    private static void ShareBlock(JsonElement block, SensitiveMarkNode blockMarks, SensitiveState child)
    {
        foreach (var property in block.EnumerateObject())
        {
            if (child.Value.TryGetProperty(property.Name, out var childValue))
            {
                if (blockMarks.IsMarked)
                {
                    child.Marks.Property(property.Name).Mark();
                }

                SensitiveMarkSharing.Share(property.Value, blockMarks.Property(property.Name), childValue, child.Marks.Property(property.Name));
            }
        }
    }

    /// <summary>
    /// Shares the mark of a member with the same value in the child resource, which has one member or a list of them.
    /// </summary>
    private static void ShareMember(JsonElement value, SensitiveMarkNode marks, SensitiveState child, string attribute)
    {
        if (!child.Value.TryGetProperty(attribute, out var members))
        {
            return;
        }

        var attributeMarks = child.Marks.Property(attribute);
        if (members.ValueKind != JsonValueKind.Array)
        {
            ShareMember(value, marks, members, attributeMarks, isListMarked: false);
            return;
        }

        var index = 0;
        foreach (var member in members.EnumerateArray())
        {
            ShareMember(value, marks, member, attributeMarks.Item(index++), attributeMarks.IsMarked);
        }
    }

    /// <summary>
    /// Shares the marks of two members when they are equal. Member ids are compared without case, as in the drift section.
    /// </summary>
    private static void ShareMember(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks, bool isListMarked)
    {
        if ((leftMarks.IsMarked || rightMarks.IsMarked || isListMarked)
            && right.ValueKind == JsonValueKind.String
            && string.Equals(left.GetString(), right.GetString(), StringComparison.OrdinalIgnoreCase))
        {
            leftMarks.Mark();
            rightMarks.Mark();
        }
    }
}
