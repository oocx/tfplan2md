using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Providers.AzureAD.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Tables;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Html;

/// <summary>
/// The HTML view of an <c>azuread_group</c>: one table with every member change, whether the member is managed by the
/// inline <c>members</c> list or by an <c>azuread_group_member</c> resource.
/// </summary>
/// <remarks>
/// Members read as names: by the identity resolution of the report, else by the principal mapping, as on the summary
/// lines. The membership resources keep their own cards below, so their other attributes and filters stay.
/// Related features: docs/features/036-azuread-resources-enhancements, docs/features/147-guid-display-name-resolution,
/// docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
/// <param name="principalMapper">The principal mapping, or <c>null</c>.</param>
/// <param name="resolvesIdentities">Whether identity resolution is on, so a popover rather than the row shows the ID.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral member model, the principal mapping and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class AzureAdGroupHtmlView(IPrincipalMapper? principalMapper, Func<bool> resolvesIdentities) : IHtmlResourceView
{
    /// <summary>The source shown for a name from the principal mapping.</summary>
    private const string MappingSource = "principal mapping";

    /// <inheritdoc />
    public string ResourceType => "azuread_group";

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        var members = AzureAdGroupMembers.Create(change, context.Model.ShowUnchangedValues);
        return members.Members.Count == 0
            ? new HtmlResourceViewParts()
            : new HtmlResourceViewParts
            {
                Claimed = new HashSet<AttributeChangeModel>(members.Claimed, ReferenceEqualityComparer.Instance),
                WriteAfterTable = report => Write(report, change, members),
            };
    }

    /// <summary>
    /// Writes the member table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The group.</param>
    /// <param name="members">The members.</param>
    private void Write(HtmlReportContext context, ResourceChangeModel change, AzureAdGroupMembers members)
    {
        var html = context.Writer;
        html.Start("section", "member-table").Attribute("aria-label", "Members of " + change.Address);
        html.Start("table").Start("caption").Text("Members");
        // The claimed list's findings and replacement marker; a membership resource shows its own on its card.
        ElementTableView.WriteMarkers(context, change, members.Claimed);
        html.End();
        html.Start("thead").Start("tr");
        html.Start("th").Attribute("scope", "col").Start("span").Attribute("data-hidden").Text("Change").End().End();
        html.Start("th").Attribute("scope", "col").Text("Member").End();
        html.Start("th").Attribute("scope", "col").Text("Managed by").End();
        html.End().End();
        html.Start("tbody");
        var ambiguous = AmbiguousIds(members);
        foreach (var member in members.Members)
        {
            var name = ElementTableView.ChangeAttribute(member.Change);
            html.Start("tr").Attribute("data-change", name);
            html.Start("td").Start("span").Attribute("role", "img").Attribute("aria-label", name).Attribute("title", name)
                .Text(ElementTableView.ChangeIcon(member.Change)).End().End();
            html.Start("th").Attribute("scope", "row");
            WriteMember(context, change, member, ambiguous);
            html.End();
            html.Start("td").StartCode(member.ChildAddress ?? AzureAdGroupMembers.MembersAttribute).Attribute("data-wrap")
                .Text(member.ChildAddress ?? AzureAdGroupMembers.MembersAttribute).End().End();
            html.End();
        }

        html.End().End();
        if (members.HiddenUnchanged > 0)
        {
            var count = members.HiddenUnchanged;
            html.Element("p", $"{count.ToString(CultureInfo.InvariantCulture)} unchanged {(count == 1 ? "member" : "members")} not shown.");
        }

        html.End();
    }

    /// <summary>
    /// Writes the member of a row: the removed and the added one of a membership that changes.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The group.</param>
    /// <param name="member">The member.</param>
    /// <param name="ambiguous">The IDs that share their name with another member.</param>
    private void WriteMember(HtmlReportContext context, ResourceChangeModel change, AzureAdGroupMember member, HashSet<string> ambiguous)
    {
        // A created or destroyed group has one side only, so its members need no edit marks, like its attributes.
        var oneSided = change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget;
        if (oneSided || member.Change == ElementRowChange.Unchanged || string.Equals(member.Before, member.After, StringComparison.Ordinal))
        {
            WriteValue(context, change, member.After ?? member.Before!, edit: null, ambiguous);
            return;
        }

        if (member.Before is { } before)
        {
            WriteValue(context, change, before, "del", ambiguous);
        }

        if (member.After is { } after)
        {
            context.Writer.Text(member.Before is null ? string.Empty : " ");
            WriteValue(context, change, after, "ins", ambiguous);
        }
    }

    /// <summary>
    /// Writes one member: masked, known only after apply, or by name.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The group.</param>
    /// <param name="id">The member value.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <param name="ambiguous">The IDs that share their name with another member, which show their ID.</param>
    private void WriteValue(HtmlReportContext context, ResourceChangeModel change, string id, string? edit, HashSet<string> ambiguous)
    {
        if (ElementTableBuilder.IsMasked(id) || string.Equals(id, SensitiveValueTokens.Placeholder, StringComparison.Ordinal))
        {
            ValueView.WriteScalar(context.Writer, SensitiveValueTokens.Placeholder, isSensitive: true, edit);
            return;
        }

        var display = context.Values.Format(change, AzureAdGroupMembers.MemberAttribute, id);
        if ((display is null || display.Identities.Count == 0) && principalMapper?.GetName(id) is { Length: > 0 } name)
        {
            var label = AzureSummaryMarkers.KindIcon(principalMapper, id, IdentityFallbackIcon) + "\u00A0" + name;
            display = resolvesIdentities() && !ambiguous.Contains(id)
                ? context.Values.Collect(new DisplayValue([new DisplayPart(DisplayPartKind.Code, label)], [new DisplayIdentity(name, id, MappingSource)]))
                : new DisplayValue([new DisplayPart(DisplayPartKind.Code, label), new DisplayPart(DisplayPartKind.Text, " "), new DisplayPart(DisplayPartKind.Code, id)], []);
        }

        ValueView.WriteValue(context.Writer, display, id, isSensitive: false, edit, context.Popovers);
    }

    /// <summary>
    /// Returns the member IDs whose mapped name another ID of the group has too.
    /// </summary>
    /// <param name="members">The members.</param>
    /// <returns>The IDs.</returns>
    private HashSet<string> AmbiguousIds(AzureAdGroupMembers members)
        => members.Members
            .SelectMany(member => new[] { member.Before, member.After })
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .GroupBy(id => principalMapper?.GetName(id) ?? string.Empty, StringComparer.Ordinal)
            .Where(group => group.Key.Length > 0 && group.Count() > 1)
            .SelectMany(group => group)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>The icon of a member whose kind the mapping does not tell.</summary>
    private const string IdentityFallbackIcon = "❓";
}
