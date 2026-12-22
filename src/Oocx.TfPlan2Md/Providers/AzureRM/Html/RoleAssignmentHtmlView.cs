using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Providers.Shared.Html;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The HTML view of an <c>azurerm_role_assignment</c>, like the markdown view: the description as a paragraph, the
/// attribute table with scope, role and principal first, and the ABAC condition section below it, which opens the
/// resource when it warns (W6).
/// </summary>
/// <remarks>
/// <see cref="ConditionSectionHtmlView"/> writes the condition section. The view claims the
/// condition rows, which the section shows in full (the raw condition), and a description row it shows as a paragraph;
/// a changed description stays a diff row (ADR-013), without the paragraph markdown adds: the row shows both texts.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral condition model, the role assignment attributes and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class RoleAssignmentHtmlView(IRoleDefinitionResolver roleResolver, IPrincipalMapper principalMapper, EnrichedAzureScopeFormatter? scopeFormatter) : IHtmlResourceView
{
    /// <summary>The description attribute.</summary>
    private const string DescriptionAttribute = "description";

    /// <inheritdoc />
    public string ResourceType => "azurerm_role_assignment";

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        if (change.ResourceChange is null)
        {
            return null;
        }

        var input = RoleAssignmentConditionInput.Create(change);
        var options = new ConditionSectionOptions(context.Model.ShowSensitive, context.Model.ShowUnchangedValues, scopeFormatter?.Identity);
        var section = input.HasCondition ? ConditionSectionBuilder.Build(input, options, roleResolver, principalMapper) : null;
        var conditionRows = section is null
            ? []
            : change.AttributeChanges.Where(row => row.Name is AzureRoleAssignmentAttributes.Condition or AzureRoleAssignmentAttributes.ConditionVersion);
        var claimed = new HashSet<AttributeChangeModel>(conditionRows, ReferenceEqualityComparer.Instance);

        var description = Description(context, change, claimed);
        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            RowOrder = RoleAssignmentViewModelFactory.DesiredOrder,
            RowDisplay = (row, before) => PrincipalDisplay(change, row, before),
            Open = section?.HasWarnings == true ? true : null,
            WriteBeforeTable = description is null ? null : report => WriteDescription(report, change, description, claimed),
            WriteAfterTable = section is null ? null : report => ConditionSectionHtmlView.Write(report, change, section, claimed.Where(row => row.Name is AzureRoleAssignmentAttributes.Condition or AzureRoleAssignmentAttributes.ConditionVersion)),
        };
    }

    /// <summary>
    /// Formats the principal ID row of a principal without a mapped name, which reads as its ID and type.
    /// </summary>
    /// <param name="change">The role assignment.</param>
    /// <param name="row">The row.</param>
    /// <param name="before">Whether the value before the change is shown.</param>
    /// <returns>The display value, or <c>null</c> for the shared formatting.</returns>
    private DisplayValue? PrincipalDisplay(ResourceChangeModel change, AttributeChangeModel row, bool before)
    {
        if (!string.Equals(row.Name, AzureRoleAssignmentAttributes.PrincipalId, StringComparison.Ordinal))
        {
            return null;
        }

        var state = before ? change.MaskedBeforeJson : change.MaskedAfterJson;
        return RoleAssignmentViewModelFactory.UnmappedPrincipalDisplay(state, principalMapper, change.Address);
    }

    /// <summary>
    /// Returns the description the paragraph shows, and claims its row: a small, unmasked description that this change
    /// does not change. A changed one stays a diff row of the attribute table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The role assignment.</param>
    /// <param name="claimed">The claimed rows.</param>
    /// <returns>The description, or <c>null</c> for no paragraph.</returns>
    private static string? Description(HtmlReportContext context, ResourceChangeModel change, HashSet<AttributeChangeModel> claimed)
    {
        var useBefore = change.Action is TerraformActions.Delete or TerraformActions.Forget;
        var row = change.AttributeChanges.FirstOrDefault(row => string.Equals(row.Name, DescriptionAttribute, StringComparison.Ordinal));
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        if (row is not null && (row.IsLarge || context.Values.IsMasked(change, row)
            || (twoSided && !row.IsUnchanged && !string.Equals(row.Before, row.After, StringComparison.Ordinal))))
        {
            return null;
        }

        var state = useBefore ? change.MaskedBeforeJson : change.MaskedAfterJson;
        var value = ElementTableBuilder.Navigate(state, DescriptionAttribute)?.ValueKind == System.Text.Json.JsonValueKind.String
            ? ElementTableBuilder.Navigate(state, DescriptionAttribute)!.Value.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(value) || ElementTableBuilder.IsMasked(value))
        {
            return null;
        }

        if (row is not null)
        {
            claimed.Add(row);
        }

        return value;
    }

    /// <summary>
    /// Writes the description paragraph with the markers of its row.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The role assignment.</param>
    /// <param name="description">The description.</param>
    /// <param name="claimed">The claimed rows.</param>
    private static void WriteDescription(HtmlReportContext context, ResourceChangeModel change, string description, HashSet<AttributeChangeModel> claimed)
    {
        context.Writer.Start("p", "description").Text(description);
        ElementTableView.WriteMarkers(context, change, claimed.Where(row => string.Equals(row.Name, DescriptionAttribute, StringComparison.Ordinal)));
        context.Writer.End();
    }
}
