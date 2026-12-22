using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Html;

/// <summary>
/// The HTML view of the Azure DevOps resources that hold members: groups and teams, with every member change in one
/// table whether it comes from the inline list or a membership resource, and the membership resources themselves.
/// </summary>
/// <remarks>
/// Members read as names through the value formatters, with the ID in a popover. A membership resource with a single
/// member keeps the generic card, which already shows it.
/// Related features: docs/features/085-azdo-principal-mapping, docs/features/171-html-output/architecture.md (§3.7 step 4).
/// </remarks>
/// <param name="resourceType">The Terraform resource type.</param>
/// <param name="lists">The member lists of the type.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral member model and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class AzureDevOpsMembersHtmlView(string resourceType, IReadOnlyList<AzureDevOpsMemberList> lists) : IHtmlResourceView
{
    /// <summary>Gets the views of all Azure DevOps types that hold members.</summary>
    /// <returns>The views.</returns>
    internal static IEnumerable<IHtmlResourceView> CreateAll()
    {
        var members = new AzureDevOpsMemberList("members", null, []);
        var administrators = new AzureDevOpsMemberList("administrators", null, []);
        yield return new AzureDevOpsMembersHtmlView(
            "azuredevops_group",
            [members with { ChildType = "azuredevops_group_membership", ChildAttributes = ["members", "member", "descriptor"] }]);
        yield return new AzureDevOpsMembersHtmlView(
            "azuredevops_team",
            [
                members with { ChildType = "azuredevops_team_members", ChildAttributes = ["members", "member", "descriptor"] },
                administrators with { ChildType = "azuredevops_team_administrators", ChildAttributes = ["administrators", "administrator", "descriptor"] },
            ]);
        yield return new AzureDevOpsMembersHtmlView("azuredevops_group_membership", [members]);
        yield return new AzureDevOpsMembersHtmlView("azuredevops_team_members", [members]);
        yield return new AzureDevOpsMembersHtmlView("azuredevops_team_administrators", [administrators]);
    }

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        var tables = lists
            .Select(list => (List: list, Content: AzureDevOpsMembers.Create(change, list, context.Model.ShowUnchangedValues)))
            .Where(table => table.Content.Members.Count > 0)
            .ToList();
        return tables.Count == 0
            ? new HtmlResourceViewParts()
            : new HtmlResourceViewParts
            {
                Claimed = new HashSet<AttributeChangeModel>(tables.SelectMany(table => table.Content.Claimed), ReferenceEqualityComparer.Instance),
                WriteAfterTable = report =>
                {
                    foreach (var (list, content) in tables)
                    {
                        Write(report, change, list, content);
                    }
                },
            };
    }

    /// <summary>
    /// Writes one member table; the column of what manages a member only when a membership resource is merged in.
    /// </summary>
    private static void Write(HtmlReportContext context, ResourceChangeModel change, AzureDevOpsMemberList list, AzureDevOpsMembers content)
    {
        var (caption, header) = list.ListName == "members" ? ("Members", "Member") : ("Administrators", "Administrator");
        MemberTableView.Write(
            context,
            change,
            new MemberTableView.Content(
                caption,
                header,
                list.ListName,
                content.Members,
                content.Claimed,
                content.HiddenUnchanged,
                ShowManagedBy: content.Members.Any(member => member.ChildAddress is not null)),
            (value, edit) => WriteMember(context, change, list.ListName, value, edit));
    }

    /// <summary>
    /// Writes a member: by name where a formatter resolves it, otherwise a long descriptor as a shortened chip.
    /// </summary>
    private static void WriteMember(HtmlReportContext context, ResourceChangeModel change, string attribute, string value, string? edit)
    {
        if (ElementTableBuilder.IsMasked(value)
            || KnownAfterApplyChip.Is(value)
            || context.Values.Format(change, attribute, value) is not null
            || !context.Popovers.TryWriteShortened(context.Writer, value, edit))
        {
            ElementTableView.WriteItem(context, change, attribute, value, edit);
        }
    }
}
