using System.Globalization;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// The member table of a group or team: a change icon, the member and what manages it.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/architecture.md (§3.3).</remarks>
internal static class MemberTableView
{
    /// <summary>Gets the content of one member table.</summary>
    /// <param name="Caption">The caption, such as <c>Members</c>.</param>
    /// <param name="NameHeader">The header of the member column.</param>
    /// <param name="ListName">The inline list that manages a member without a membership resource.</param>
    /// <param name="Members">The members.</param>
    /// <param name="Claimed">The attribute rows the table shows, whose markers the caption carries.</param>
    /// <param name="HiddenUnchanged">The number of unchanged members left out.</param>
    /// <param name="ShowManagedBy">Whether to write what manages each member.</param>
    internal sealed record Content(
        string Caption,
        string NameHeader,
        string ListName,
        IReadOnlyList<MemberEntry> Members,
        IReadOnlyList<AttributeChangeModel> Claimed,
        int HiddenUnchanged,
        bool ShowManagedBy);

    /// <summary>
    /// Writes a member table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The group or team.</param>
    /// <param name="content">What the table holds.</param>
    /// <param name="writeValue">Writes one member value, wrapped in <c>del</c> or <c>ins</c> when given.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, Content content, Action<string, string?> writeValue)
    {
        var html = context.Writer;
        html.Start("section", "member-table").Attribute("aria-label", content.Caption + " of " + change.Address);
        html.Start("table").Start("caption").Text(content.Caption);
        // The claimed list's findings and replacement marker; a membership resource shows its own on its card.
        ElementTableView.WriteMarkers(context, change, content.Claimed);
        html.End();
        html.Start("thead").Start("tr");
        html.Start("th").Attribute("scope", "col").Start("span").Attribute("data-hidden").Text("Change").End().End();
        html.Start("th").Attribute("scope", "col").Text(content.NameHeader).End();
        if (content.ShowManagedBy)
        {
            html.Start("th").Attribute("scope", "col").Text("Managed by").End();
        }

        html.End().End();
        html.Start("tbody");
        // A created or destroyed group has one side only, so its members need no edit marks, like its attributes.
        var oneSided = change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget;
        foreach (var member in content.Members)
        {
            var name = ElementTableView.ChangeAttribute(member.Change);
            html.Start("tr").Attribute("data-change", name);
            html.Start("td").Start("span").Attribute("role", "img").Attribute("aria-label", name).Attribute("title", name)
                .Text(ElementTableView.ChangeIcon(member.Change)).End().End();
            html.Start("th").Attribute("scope", "row");
            if (oneSided || member.Change == ElementRowChange.Unchanged || string.Equals(member.Before, member.After, StringComparison.Ordinal))
            {
                writeValue(member.After ?? member.Before!, null);
            }
            else
            {
                if (member.Before is { } before)
                {
                    writeValue(before, "del");
                }

                if (member.After is { } after)
                {
                    html.Text(member.Before is null ? string.Empty : " ");
                    writeValue(after, "ins");
                }
            }

            html.End();
            if (content.ShowManagedBy)
            {
                var manager = member.ChildAddress ?? content.ListName;
                // The address may wrap. StartCode already marks one with a very long word, so it is not marked twice.
                html.Start("td").StartCode(manager);
                if (CodeWrap.Of(manager) is null)
                {
                    html.Attribute("data-wrap");
                }

                html.Text(manager).End().End();
            }

            html.End();
        }

        html.End().End();
        if (content.HiddenUnchanged > 0)
        {
            var count = content.HiddenUnchanged;
            var noun = content.Caption.ToLowerInvariant();
            html.Element("p", $"{count.ToString(CultureInfo.InvariantCulture)} unchanged {(count == 1 ? noun[..^1] : noun)} not shown.");
        }

        html.End();
    }
}
