using System.Collections.Generic;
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
        var ambiguous = AmbiguousIds(members);
        MemberTableView.Write(
            context,
            change,
            new MemberTableView.Content("Members", "Member", AzureAdGroupMembers.MembersAttribute, members.Members, members.Claimed, members.HiddenUnchanged, ShowManagedBy: true),
            (id, edit) => WriteValue(context, change, id, edit, ambiguous));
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
