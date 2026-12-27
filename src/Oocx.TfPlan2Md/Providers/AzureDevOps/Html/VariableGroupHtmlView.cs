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
/// The HTML view of an <c>azuredevops_variable_group</c>: one variables table matched by name, and the Key Vault table.
/// </summary>
/// <remarks>Related features: docs/features/027-azdo-variable-group-template, docs/features/171-html-output/architecture.md (§3.7 step 4).</remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral variable model, the element table and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class VariableGroupHtmlView : IHtmlResourceView
{
    /// <summary>The attribute path that formats variable names, which carry no icon here, as in markdown.</summary>
    private const string NameAttribute = "variable_name";

    /// <inheritdoc />
    public string ResourceType => "azuredevops_variable_group";

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        var keyVault = ElementTableBuilder.Build(
            change,
            "key_vault",
            parentPath: null,
            [new("Service endpoint", ["service_endpoint_id"]), new("Search depth", ["search_depth"])],
            otherHeader: RuleTableLayout.OtherAttributes);
        var variables = AzureDevOpsVariableTable.ForVariableGroup(change)?.Table;
        var claimed = new HashSet<AttributeChangeModel>(
            new[] { keyVault, variables }.OfType<ElementTable>().SelectMany(table => table.Claimed),
            ReferenceEqualityComparer.Instance);
        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            WriteAfterTable = report =>
            {
                if (keyVault is not null)
                {
                    ElementTableView.Write(report, change, keyVault, "Key Vault", "Name");
                }

                if (variables is not null)
                {
                    ElementTableView.Write(report, change, variables, "Variables", "Name", nameAttribute: NameAttribute);
                }
            },
        };
    }
}
