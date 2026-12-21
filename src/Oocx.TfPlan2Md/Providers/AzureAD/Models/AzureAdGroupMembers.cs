using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Models;

/// <summary>
/// The member changes of an <c>azuread_group</c>: the elements of its inline <c>members</c> list together with the
/// <c>azuread_group_member</c> resources merged into it.
/// </summary>
/// <remarks>
/// Format-neutral. Values come from the masked attribute rows, so a sensitive member is never in the model as text. The
/// inline row is claimed only when the members show all of it (ADR-013): a masked, large, wholly unknown or merely
/// reordered list stays in the attribute table, and so does a changed list with an element known only after apply, whose
/// elements cannot be compared.
/// Related features: docs/features/036-azuread-resources-enhancements, docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
/// <param name="Members">The member changes: inline ones first, then the separate resources.</param>
/// <param name="Claimed">The attribute rows of the group that the members show in full.</param>
/// <param name="HiddenUnchanged">The number of unchanged inline members left out.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads the members from the rows, the merged resources and the masked state (docs/features/171-html-output/).")]
internal sealed record AzureAdGroupMembers(
    IReadOnlyList<AzureAdGroupMember> Members,
    IReadOnlyList<AttributeChangeModel> Claimed,
    int HiddenUnchanged)
{
    /// <summary>The inline member list.</summary>
    internal const string MembersAttribute = "members";

    /// <summary>The member of a separate membership resource.</summary>
    internal const string MemberAttribute = "member_object_id";

    /// <summary>The separate membership resource type.</summary>
    private const string MemberResourceType = "azuread_group_member";

    /// <summary>
    /// Reads the member changes of a group.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="showUnchanged">Whether unchanged members are listed.</param>
    /// <returns>The member changes.</returns>
    internal static AzureAdGroupMembers Create(ResourceChangeModel group, bool showUnchanged)
    {
        ArgumentNullException.ThrowIfNull(group);
        var members = new List<AzureAdGroupMember>();
        var claimed = new List<AttributeChangeModel>();
        var hidden = 0;
        var row = group.MergedInlineAttributeChanges.Concat(group.AttributeChanges)
            .FirstOrDefault(candidate => string.Equals(candidate.Name, MembersAttribute, StringComparison.Ordinal));
        if (row is not null && Inline(group.Action, row) is { Count: > 0 } inline)
        {
            var listed = inline.Where(member => showUnchanged || member.Change != ElementRowChange.Unchanged).ToList();
            hidden = inline.Count - listed.Count;
            members.AddRange(listed);
            claimed.Add(row);
        }

        members.AddRange(group.MergedChildResources
            .Where(child => string.Equals(child.Type, MemberResourceType, StringComparison.Ordinal))
            .Select(Separate)
            .OfType<AzureAdGroupMember>()
            .Where(member => showUnchanged || member.Change != ElementRowChange.Unchanged));
        return new AzureAdGroupMembers(members, claimed, hidden);
    }

    /// <summary>
    /// Reads the elements of the inline list.
    /// </summary>
    /// <param name="action">The group's action.</param>
    /// <param name="row">The row of the list.</param>
    /// <returns>The members, or <c>null</c> when the row cannot be shown element by element.</returns>
    private static List<AzureAdGroupMember>? Inline(string action, AttributeChangeModel row)
    {
        if (row is not { IsSensitive: false, IsLarge: false, Collection: { OrderChanged: false } collection }
            || collection.BeforeState is CollectionState.Masked or CollectionState.Unknown
            || collection.AfterState is CollectionState.Masked or CollectionState.Unknown
            // With an unknown element nothing is compared: removed members would drop out and added ones read as unchanged.
            || (collection.IsUnresolved && action != TerraformActions.Create)
            || collection.Before.Concat(collection.After).Any(element => element.IsMasked))
        {
            return null;
        }

        if (action is TerraformActions.Delete or TerraformActions.Forget)
        {
            return [.. collection.Before.Select(element => Member(ElementRowChange.Removed, element.Value, null))];
        }

        var removed = collection.Before.Where(element => element.Status == CollectionElementStatus.Removed)
            .Select(element => Member(ElementRowChange.Removed, element.Value, null));
        var current = collection.After.Select(element => element.Status switch
        {
            CollectionElementStatus.Added => Member(ElementRowChange.Added, null, element.Value),
            CollectionElementStatus.Unknown => Member(ElementRowChange.Added, null, element.Value ?? "(known after apply)"),
            _ when action == TerraformActions.Create => Member(ElementRowChange.Added, null, element.Value),
            _ => Member(ElementRowChange.Unchanged, null, element.Value),
        });
        return [.. removed, .. current];

        static AzureAdGroupMember Member(ElementRowChange change, string? before, string? after) => new(change, before, after, ChildAddress: null);
    }

    /// <summary>
    /// Reads the member of a separate membership resource.
    /// </summary>
    /// <param name="child">The membership resource.</param>
    /// <returns>The member, or <c>null</c> when the resource names none.</returns>
    private static AzureAdGroupMember? Separate(ResourceChangeModel child)
    {
        var row = child.AttributeChanges.FirstOrDefault(candidate => string.Equals(candidate.Name, MemberAttribute, StringComparison.Ordinal));
        var (change, hasBefore, hasAfter) = child.Action switch
        {
            TerraformActions.Create => (ElementRowChange.Added, false, true),
            TerraformActions.Delete or TerraformActions.Forget => (ElementRowChange.Removed, true, false),
            TerraformActions.Update or TerraformActions.Replace => (ElementRowChange.Changed, true, true),
            _ => (ElementRowChange.Unchanged, false, true),
        };
        var before = hasBefore ? Value(child.MaskedBeforeJson, row, row?.Before) : null;
        var after = hasAfter ? Value(child.MaskedAfterJson, row, row?.After) ?? Unknown(child) : null;
        if (before is null && after is null)
        {
            return null;
        }

        return new AzureAdGroupMember(change, before, after, child.Address);
    }

    /// <summary>
    /// Returns the label of a member that Terraform only knows after apply and that has no attribute row, with the
    /// reference of the configuration when there is one.
    /// </summary>
    /// <param name="child">The membership resource.</param>
    /// <returns>The label, or <c>null</c> when the member is not unknown.</returns>
    private static string? Unknown(ResourceChangeModel child)
    {
        if (child.ResourceChange?.Change.AfterUnknown is not JsonElement { ValueKind: JsonValueKind.Object } unknown
            || !unknown.TryGetProperty(MemberAttribute, out var member)
            || member.ValueKind != JsonValueKind.True)
        {
            return null;
        }

        var reference = child.ConfigurationReferences.TryGetValue(MemberAttribute, out var references)
            ? ReferenceSelector.SelectBestReference(references)
            : null;
        return string.IsNullOrWhiteSpace(reference) ? "(known after apply)" : $"(known after apply: {reference})";
    }

    /// <summary>
    /// Returns a member value: the placeholder of a sensitive row, the row's text, or else the value of the masked state.
    /// </summary>
    /// <param name="state">The masked state.</param>
    /// <param name="row">The row, or <c>null</c>.</param>
    /// <param name="text">The row's value on this side.</param>
    /// <returns>The value, or <c>null</c>.</returns>
    private static string? Value(object? state, AttributeChangeModel? row, string? text)
    {
        if (row?.IsSensitive == true)
        {
            return SensitiveValueTokens.Placeholder;
        }

        var value = text;
        if (string.IsNullOrEmpty(value) && ElementTableBuilder.Navigate(state, MemberAttribute) is { } node)
        {
            value = ElementTableBuilder.Scalar(node);
        }

        return string.IsNullOrEmpty(value) ? null : value;
    }
}

/// <summary>
/// One member change.
/// </summary>
/// <param name="Change">What happens to the membership.</param>
/// <param name="Before">The member before, or <c>null</c>.</param>
/// <param name="After">The member after, or <c>null</c>.</param>
/// <param name="ChildAddress">The membership resource, or <c>null</c> for an element of the inline list.</param>
internal sealed record AzureAdGroupMember(
    ElementRowChange Change,
    string? Before,
    string? After,
    string? ChildAddress);
