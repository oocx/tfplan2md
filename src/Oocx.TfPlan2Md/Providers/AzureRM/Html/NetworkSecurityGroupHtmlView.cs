using System;
using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The HTML view of an <c>azurerm_network_security_group</c>: its inline security rules as a rule table below the
/// attribute table, like the markdown view.
/// </summary>
/// <remarks>
/// When separate <c>azurerm_network_security_rule</c> resources are merged into the group, the markdown view is the
/// generic view with their child table, and so is this one (the generic card writes the child table). The view claims
/// the rule rows its columns show; rule attributes without a column stay in the generic attribute table (ADR-013).
/// Related feature: docs/features/012 (NSG rules), docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
/// <param name="plans">The security groups of the plan, for the traffic matrix.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral NSG model, the element table and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class NetworkSecurityGroupHtmlView(Traffic.TrafficPlans plans) : IHtmlResourceView
{
    /// <inheritdoc />
    public string ResourceType => "azurerm_network_security_group";

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        if (change.ResourceChange is null)
        {
            return null;
        }

        var writeMatrix = TrafficMatrixView.Prepare(context, plans, change);
        if (NetworkSecurityGroupStructure.MergedSecurityRulesGroup(change) is not null)
        {
            return new HtmlResourceViewParts { WriteBeforeTable = writeMatrix };
        }

        if (ElementTableBuilder.BuildByName(change, NetworkSecurityGroupStructure.RuleList, NetworkSecurityGroupStructure.Columns, RuleTableLayout.OtherAttributes) is not { } table)
        {
            return writeMatrix is null ? null : new HtmlResourceViewParts { WriteBeforeTable = writeMatrix };
        }

        return new HtmlResourceViewParts
        {
            WriteBeforeTable = writeMatrix,
            Claimed = table.Claimed,
            WriteAfterTable = report => WriteRules(report, change, table),
        };
    }

    /// <summary>
    /// Writes the rule table, or a note when no rule changed and unchanged rules are not shown.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The security group.</param>
    /// <param name="table">The rule table.</param>
    private static void WriteRules(HtmlReportContext context, ResourceChangeModel change, ElementTable table)
    {
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        if (twoSided && table.Visible(context.Model.ShowUnchangedValues).Count == 0)
        {
            var count = table.Rows.Count;
            context.Writer.Start("p", "note").Attribute("role", "note")
                .Text($"{NetworkSecurityGroupStructure.SecurityRulesLabel}: {count.ToString(CultureInfo.InvariantCulture)} {(count == 1 ? "security rule" : "security rules")} unchanged.")
                .End();
            return;
        }

        ElementTableView.Write(context, change, table, NetworkSecurityGroupStructure.SecurityRulesLabel, "Name", alwaysShowChange: true);
    }
}
