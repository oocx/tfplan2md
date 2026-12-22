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
/// The HTML view of an <c>azuredevops_build_definition</c>: the variables table, and facts for every trigger, schedule,
/// repository and job that the attribute table does not show as a change.
/// </summary>
/// <remarks>Related features: docs/features/094-build-definition-tables, docs/features/171-html-output/architecture.md (§3.7 step 4).</remarks>
/// <param name="repositoryMapper">The repository mapping, or <c>null</c>.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral build definition models and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class BuildDefinitionHtmlView(AzdoRepositoryMapper? repositoryMapper) : IHtmlResourceView
{
    /// <inheritdoc />
    public string ResourceType => "azuredevops_build_definition";

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        var variables = AzureDevOpsVariableTable.ForBuildDefinition(change)?.Table;
        var blocks = BuildDefinitionBlocks.Create(change);
        var claimed = new HashSet<AttributeChangeModel>(
            blocks.SelectMany(block => block.Rows).Concat(variables?.Claimed ?? Enumerable.Empty<AttributeChangeModel>()),
            ReferenceEqualityComparer.Instance);
        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            WriteAfterTable = report =>
            {
                if (variables is not null)
                {
                    ElementTableView.Write(report, change, variables, "Variables", "Name");
                }

                foreach (var block in blocks)
                {
                    Write(report, change, block);
                }
            },
        };
    }

    /// <summary>
    /// Writes one block instance as facts.
    /// </summary>
    private void Write(HtmlReportContext context, ResourceChangeModel change, BuildDefinitionBlock block)
    {
        var html = context.Writer;
        html.Start("section", "block-facts").Attribute("aria-label", block.Title + " of " + change.Address);
        html.Start("p").Start("strong").Text(block.Title).End();
        ElementTableView.WriteMarkers(context, change, block.Rows);
        html.End();
        html.Start("dl", "rule-header");
        foreach (var field in block.Fields)
        {
            html.Start("div").Element("dt", field.Label).Start("dd");
            html.Start("ul", "collection");
            foreach (var value in field.Values)
            {
                html.Start("li");
                WriteValue(context, change, field.Attribute, value);
                html.End();
            }

            html.End().End().End();
        }

        html.End().End();
    }

    /// <summary>
    /// Writes one value: a repository by its mapped name where the formatters do not resolve it, and a branch with its
    /// icon, as in markdown.
    /// </summary>
    private void WriteValue(HtmlReportContext context, ResourceChangeModel change, string attribute, string value)
    {
        if (ElementTableBuilder.IsMasked(value) || KnownAfterApplyChip.Is(value))
        {
            FactValueView.Write(context, change, attribute, value, row: null);
            return;
        }

        if (attribute == "repo_id" && context.Values.Format(change, attribute, value) is null)
        {
            var name = repositoryMapper?.GetEntityName(value) ?? "\U0001F5C3️\u00A0" + value;
            ValueView.WriteScalar(context.Writer, name, isSensitive: false);
            return;
        }

        if (attribute == "branch_name")
        {
            ValueView.WriteScalar(context.Writer, "⎇\u00A0" + value, isSensitive: false);
            return;
        }

        ElementTableView.WriteItem(context, change, attribute, value, edit: null);
    }
}
