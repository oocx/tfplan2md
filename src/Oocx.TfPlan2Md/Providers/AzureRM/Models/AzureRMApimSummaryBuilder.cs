using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Builds summary HTML strings for API Management subresources.
/// Related feature: docs/features/051-display-enhancements/specification.md.
/// </summary>
internal static class AzureRMApimSummaryBuilder
{
    /// <summary>
    /// Attribute name for API Management name fields.
    /// </summary>
    private const string ApiManagementNameAttribute = "api_management_name";

    /// <summary>
    /// Attribute name for resource group names.
    /// </summary>
    private const string ResourceGroupNameAttribute = "resource_group_name";

    /// <summary>
    /// Sets the summary line of an API Management subresource that has an API Management name.
    /// </summary>
    /// <param name="model">The resource change model to summarize.</param>
    /// <param name="state">The active Terraform state object.</param>
    internal static void ApplySubresourceSummary(ResourceChangeModel model, object? state)
    {
        var flatState = JsonFlattener.ConvertToFlatDictionary(state);
        ResourceSummaryHtmlBuilder.Apply(model, DisplayValue.Join(
            " ",
            DisplayValue.Join(
                " in ",
                DisplayValue.Join(" ", Format(flatState, "name"), Format(flatState, ApiManagementNameAttribute)),
                Format(flatState, ResourceGroupNameAttribute)),
            Format(flatState, "location")));
    }

    /// <summary>
    /// Sets the summary line of an API Management API operation.
    /// </summary>
    /// <param name="model">The resource change model to summarize.</param>
    /// <param name="state">The active Terraform state object.</param>
    internal static void ApplyApiOperationSummary(ResourceChangeModel model, object? state)
    {
        var flatState = JsonFlattener.ConvertToFlatDictionary(state);
        var apiName = Format(flatState, "api_name");
        var operationId = Format(flatState, "operation_id");
        var apiManagement = Format(flatState, ApiManagementNameAttribute);
        var operation = DisplayValue.Join(
            apiName is not null && operationId is not null ? " @ " : " ",
            DisplayValue.Join("/", apiName, operationId),
            apiManagement);

        ResourceSummaryHtmlBuilder.Apply(
            model,
            DisplayValue.Join(" ", operation, Format(flatState, ResourceGroupNameAttribute)?.Surround("in ")),
            Format(flatState, "display_name"));
    }

    /// <summary>
    /// Formats an attribute for the summary line.
    /// </summary>
    /// <param name="flatState">The flattened state.</param>
    /// <param name="attribute">The attribute name.</param>
    /// <returns>The value, or <c>null</c> when the attribute has none.</returns>
    private static DisplayValue? Format(Dictionary<string, string?> flatState, string attribute)
        => flatState.TryGetValue(attribute, out var value) && !string.IsNullOrWhiteSpace(value) ? SummaryDisplay(attribute, value) : null;
}
