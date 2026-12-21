using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Providers.AzApi.Models;
using Oocx.TfPlan2Md.Providers.Shared.Html;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzApi.Html;

/// <summary>
/// The HTML view of an AzAPI resource: its type with the API version, documentation link, name, parent and location first,
/// then the generic table with the other attributes and the changed metadata, then the request body, the ABAC condition
/// of a role assignment and the output values.
/// </summary>
/// <remarks>
/// Every part reads a format-neutral model (<see cref="AzApiFacts"/>, <see cref="AzApiPayload"/>,
/// <see cref="ConditionSectionModel"/>) and claims only the rows it shows (ADR-013). A warning about the condition opens
/// the card.
/// Related features: docs/features/028-azapi-resource-template, 033-azure-api-doc-mapping, 034-azapi-attribute-grouping,
/// 111-azapi-output-values, 159-abac-condition-display, docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
/// <param name="resourceType">The Terraform resource type.</param>
/// <param name="facts">The attributes shown as facts above the table.</param>
/// <param name="payloads">The JSON payload attributes with their headings, in display order.</param>
/// <param name="roleResolver">Resolves role IDs in conditions.</param>
/// <param name="principalMapper">Resolves principal IDs in conditions.</param>
/// <param name="scopeFormatter">The scope formatter, whose identity rules the condition uses.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral AzAPI and condition models with the shared HTML views (docs/features/171-html-output/).")]
internal sealed class AzApiHtmlView(
    string resourceType,
    IReadOnlyList<(string Attribute, string Label)> facts,
    IReadOnlyList<(string Attribute, string Heading)> payloads,
    IRoleDefinitionResolver roleResolver,
    IPrincipalMapper principalMapper,
    EnrichedAzureScopeFormatter? scopeFormatter) : IHtmlResourceView
{
    /// <summary>The request body.</summary>
    private const string Body = "body";

    /// <summary>The response values.</summary>
    private const string Output = "output";

    /// <summary>The payloads of a managed resource.</summary>
    private static readonly (string Attribute, string Heading)[] ResourcePayloads =
    [
        (Body, "Body"),
        (AzApiSecretPolicy.SensitiveBody, "Sensitive body"),
        (Output, "Output values"),
        (AzApiSecretPolicy.SensitiveOutput, "Sensitive output values"),
    ];

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <summary>
    /// Creates the views of the AzAPI resource types that have a markdown renderer.
    /// </summary>
    /// <param name="roleResolver">Resolves role IDs in conditions.</param>
    /// <param name="principalMapper">Resolves principal IDs in conditions.</param>
    /// <param name="scopeFormatter">The scope formatter, or <c>null</c>.</param>
    /// <returns>The views.</returns>
    internal static IReadOnlyList<IHtmlResourceView> CreateAll(IRoleDefinitionResolver roleResolver, IPrincipalMapper principalMapper, EnrichedAzureScopeFormatter? scopeFormatter) =>
    [
        new AzApiHtmlView("azapi_resource", [("type", "Type"), ("name", "Name"), ("parent_id", "Parent"), ("location", "Location")], ResourcePayloads, roleResolver, principalMapper, scopeFormatter),
        new AzApiHtmlView("azapi_update_resource", [("type", "Type"), ("resource_id", "Resource")], ResourcePayloads, roleResolver, principalMapper, scopeFormatter),
        new AzApiHtmlView("azapi_output_values", [], [(Output, "Output values")], roleResolver, principalMapper, scopeFormatter),
    ];

    /// <inheritdoc />
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral AzAPI and condition models with the shared HTML views.")]
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        var expanded = AzApiJsonTextExpander.Expand(change, [.. payloads.Select(payload => payload.Attribute)], context.Model.IgnoreAzureIdCaseChanges, context.Model.ShowUnchangedValues);
        if (!ReferenceEquals(expanded, change))
        {
            context.RegisterExpanded(change, expanded);
        }

        var type = facts.Count > 0 ? AzApiMetadataExtractor.Extract(change).Type : null;
        var condition = Condition(context, change, type);
        var sections = payloads.Select(payload => (payload.Heading, Payload: AzApiPayloadBuilder.Build(
            expanded,
            change,
            payload.Attribute,
            allowTables: payload.Attribute is Body or Output,
            shownElsewhere: payload.Attribute == Body && condition is not null ? AzApiRoleAssignmentConditionInput.ExcludedPaths : null))).ToList();
        var shownFacts = AzApiFacts.Create(change, facts);
        var claimed = new HashSet<AttributeChangeModel>(sections.SelectMany(section => section.Payload.Claimed), ReferenceEqualityComparer.Instance);
        claimed.UnionWith(shownFacts.Fields.Select(fact => fact.Row).OfType<AttributeChangeModel>());

        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            Open = condition?.HasWarnings == true ? true : null,
            WriteBeforeTable = report => AzApiFactsHtmlView.Write(report, change, shownFacts, AzureApiDocumentationMapper.GetDocumentationUrl(type)),
            WriteAfterTable = report =>
            {
                foreach (var (heading, payload) in sections)
                {
                    AzApiPayloadHtmlView.Write(report, payload, heading, hasOtherSection: payload.Attribute == Body && condition is not null);
                    if (payload.Attribute == Body && condition is not null)
                    {
                        ConditionSectionHtmlView.Write(report, expanded, condition, ConditionRows(expanded));
                    }
                }
            },
        };
    }

    /// <summary>
    /// Returns the body rows that the condition section shows.
    /// </summary>
    /// <param name="change">The resource with its payloads expanded.</param>
    /// <returns>The rows of the condition and its version.</returns>
    private static IEnumerable<AttributeChangeModel> ConditionRows(ResourceChangeModel change)
        => change.AttributeChanges.Where(row => AzApiRoleAssignmentConditionInput.ExcludedPaths.Any(path => string.Equals(row.Name, Body + "." + path, StringComparison.Ordinal)));

    /// <summary>
    /// Builds the condition section of a role assignment body.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="type">The AzAPI type.</param>
    /// <returns>The section, or <c>null</c> when the resource has no condition to show.</returns>
    private ConditionSectionModel? Condition(HtmlReportContext context, ResourceChangeModel change, string? type)
    {
        var input = AzApiRoleAssignmentConditionInput.TryCreateMasked(change, type);
        var options = new ConditionSectionOptions(context.Model.ShowSensitive, context.Model.ShowUnchangedValues, scopeFormatter?.Identity);
        return input?.HasCondition == true ? ConditionSectionBuilder.Build(input, options, roleResolver, principalMapper) : null;
    }
}
