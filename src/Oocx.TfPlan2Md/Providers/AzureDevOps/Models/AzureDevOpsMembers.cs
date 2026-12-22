using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Providers.Shared.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// One member list of an Azure DevOps group, team or membership resource.
/// </summary>
/// <param name="ListName">The inline list, such as <c>members</c>.</param>
/// <param name="ChildType">The membership resource type merged into the parent, or <c>null</c>.</param>
/// <param name="ChildAttributes">The attributes of a membership resource that hold members.</param>
internal sealed record AzureDevOpsMemberList(string ListName, string? ChildType, IReadOnlyList<string> ChildAttributes);

/// <summary>
/// The members (or administrators) of an Azure DevOps group or team: the inline list and the merged membership
/// resources, as the markdown tables show them.
/// </summary>
/// <remarks>
/// The values come from the masked state. Related feature: docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
/// <param name="Members">The members.</param>
/// <param name="Claimed">The attribute rows the table shows in full.</param>
/// <param name="HiddenUnchanged">The number of unchanged members left out.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads the members from the masked state, the rows and the merged resources (docs/features/171-html-output/).")]
internal sealed record AzureDevOpsMembers(
    IReadOnlyList<MemberEntry> Members,
    IReadOnlyList<AttributeChangeModel> Claimed,
    int HiddenUnchanged)
{
    /// <summary>
    /// Reads one member list of a resource.
    /// </summary>
    /// <param name="parent">The group, team or membership resource.</param>
    /// <param name="list">The list to read.</param>
    /// <param name="showUnchanged">Whether unchanged members are listed.</param>
    /// <returns>The members; no inline ones when the list cannot be compared, so its rows stay in the generic table.</returns>
    internal static AzureDevOpsMembers Create(ResourceChangeModel parent, AzureDevOpsMemberList list, bool showUnchanged)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(list);
        var members = new List<MemberEntry>();
        var claimed = new List<AttributeChangeModel>();
        var hidden = 0;
        if (Inline(parent, list.ListName) is { Count: > 0 } inline)
        {
            var listed = inline.Where(member => showUnchanged || member.Change != ElementRowChange.Unchanged).ToList();
            hidden = inline.Count - listed.Count;
            members.AddRange(listed);
            claimed.AddRange(parent.AttributeChanges.Concat(parent.MergedInlineAttributeChanges)
                .Where(row => ElementTableBuilder.BelongsTo(row.Name, list.ListName))
                .Distinct(ReferenceEqualityComparer.Instance)
                .Cast<AttributeChangeModel>());
        }

        members.AddRange(parent.MergedChildResources
            .Where(child => string.Equals(child.Type, list.ChildType, StringComparison.Ordinal))
            .SelectMany(child => Separate(child, list.ChildAttributes))
            .Where(member => showUnchanged || member.Change != ElementRowChange.Unchanged));
        return new AzureDevOpsMembers(members, claimed, hidden);
    }

    /// <summary>
    /// Reads the inline list, or <c>null</c> when it is absent or cannot be compared: a list that is not readable, or a
    /// changed one with an element known only after apply, whose removed members would otherwise drop out.
    /// </summary>
    private static List<MemberEntry>? Inline(ResourceChangeModel parent, string listName)
    {
        var deleted = parent.Action is TerraformActions.Delete or TerraformActions.Forget;
        var created = string.Equals(parent.Action, TerraformActions.Create, StringComparison.Ordinal);
        var unknown = !deleted && UnknownMemberLabel.For(parent, listName) is not null;
        if ((unknown && !created)
            || !TryRead(parent.MaskedBeforeJson, listName, out var before)
            || !TryRead(parent.MaskedAfterJson, listName, out var after))
        {
            return null;
        }

        if (deleted)
        {
            return [.. before.Select(value => new MemberEntry(ElementRowChange.Removed, value, null, ChildAddress: null))];
        }

        var entries = Compare(created ? [] : before, after, childAddress: null);
        if (unknown)
        {
            entries.Add(new MemberEntry(ElementRowChange.Added, null, UnknownMemberLabel.For(parent, listName), ChildAddress: null));
        }

        return entries;
    }

    /// <summary>
    /// Reads the members of a merged membership resource.
    /// </summary>
    private static IEnumerable<MemberEntry> Separate(ResourceChangeModel child, IReadOnlyList<string> attributes)
    {
        foreach (var attribute in attributes)
        {
            var hasBefore = child.Action is not TerraformActions.Create;
            var hasAfter = child.Action is not (TerraformActions.Delete or TerraformActions.Forget);
            List<string> before = [];
            List<string> after = [];
            if ((hasBefore && !TryRead(child.MaskedBeforeJson, attribute, out before))
                || (hasAfter && !TryRead(child.MaskedAfterJson, attribute, out after)))
            {
                continue;
            }

            var unknown = hasAfter ? UnknownMemberLabel.For(child, attribute) : null;
            // With members known only after apply, nothing says which previous ones leave: the child's card shows both sides.
            if (unknown is not null && hasBefore)
            {
                return [];
            }

            if (unknown is not null)
            {
                after.Add(unknown);
            }

            if (before.Count == 0 && after.Count == 0)
            {
                continue;
            }

            return child.Action is TerraformActions.Delete or TerraformActions.Forget
                ? before.Select(value => new MemberEntry(ElementRowChange.Removed, value, null, child.Address))
                : Compare(before, after, child.Address);
        }

        return [];
    }

    /// <summary>
    /// Compares two member lists as sets: removed members first, then the current ones.
    /// </summary>
    private static List<MemberEntry> Compare(List<string> before, List<string> after, string? childAddress)
    {
        var kept = new List<string>(before);
        var current = after.ConvertAll(value => kept.Remove(value)
            ? new MemberEntry(ElementRowChange.Unchanged, null, value, childAddress)
            : new MemberEntry(ElementRowChange.Added, null, value, childAddress));
        return [.. kept.Select(value => new MemberEntry(ElementRowChange.Removed, value, null, childAddress)), .. current];
    }

    /// <summary>
    /// Reads a list, or a single value, of member strings from a state.
    /// </summary>
    /// <returns><c>false</c> when the attribute holds anything else, such as a masked list.</returns>
    private static bool TryRead(object? state, string name, out List<string> values)
    {
        values = [];
        if (ElementTableBuilder.Navigate(state, name) is not { } node || node.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (node.ValueKind == JsonValueKind.String)
        {
            var text = node.GetString()!;
            // A masked value is a token, which the report writes as its placeholder.
            if (text.Length > 0)
            {
                values.Add(text);
            }

            return true;
        }

        if (node.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var element in node.EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            if (element.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            values.Add(element.GetString()!);
        }

        return true;
    }
}
