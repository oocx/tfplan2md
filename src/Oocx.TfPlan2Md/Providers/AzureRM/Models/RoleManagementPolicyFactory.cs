using System;
using System.Collections.Generic;
using System.Text;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Applies summary overrides for AzureRM role management policies.
/// Related feature: docs/features/063-azure-display-enhancements/specification.md.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Builds one line from the role, scope and principal of a resource as display parts (docs/features/171-html-output/).")]
internal sealed class RoleManagementPolicyFactory : IResourceViewModelFactory
{
    /// <summary>
    /// Terraform resource type handled by this factory.
    /// </summary>
    private const string ResourceType = "azurerm_role_management_policy";

    /// <summary>
    /// Attribute name for scope values.
    /// </summary>
    private const string ScopeAttribute = "scope";

    /// <summary>
    /// Formatter used to enrich scope display names.
    /// </summary>
    private readonly EnrichedAzureScopeFormatter? _scopeFormatter;

    /// <summary>
    /// Resolver used to format Azure role definition names for the current run.
    /// </summary>
    private readonly IRoleDefinitionResolver _roleDefinitionResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleManagementPolicyFactory"/> class.
    /// </summary>
    /// <param name="scopeFormatter">Optional scope formatter for display name enrichment.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for role definition names.</param>
    internal RoleManagementPolicyFactory(
        EnrichedAzureScopeFormatter? scopeFormatter,
        IRoleDefinitionResolver? roleDefinitionResolver = null)
    {
        _scopeFormatter = scopeFormatter;
        _roleDefinitionResolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
    }

    /// <inheritdoc />
    public void ApplyViewModel(ApplyViewModelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!string.Equals(context.Model.Type, ResourceType, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var state = ResourceChangeHelpers.ResolveVisibleState(context.Model, context.Action);
        var flatState = JsonFlattener.ConvertToFlatDictionary(state);

        var roleInfo = _roleDefinitionResolver.GetRoleDefinition(
            JsonFlattener.GetValue(flatState, AzureRoleAssignmentAttributes.RoleDefinitionId),
            JsonFlattener.GetValue(flatState, AzureRoleAssignmentAttributes.RoleDefinitionName),
            context.ResourceChange.Address);
        var roleName = !string.IsNullOrWhiteSpace(roleInfo.Name)
            ? roleInfo.Name
            : roleInfo.Id;
        var roleSummary = FormatAttributeValueTable(AzureRoleAssignmentAttributes.RoleDefinitionName, roleName, null);
        var roleDetails = SummaryDisplay(AzureRoleAssignmentAttributes.RoleDefinitionName, roleName)
            .WithIdentity(AzureSummaryIdentities.ForRole(context, roleInfo));
        var scopeDetails = FormatScope(JsonFlattener.GetValue(flatState, ScopeAttribute), context.ResourceChange.Address);

        if (string.IsNullOrWhiteSpace(roleName) || scopeDetails is not { IsBlank: false })
        {
            return;
        }

        context.Model.Summary = $"{roleSummary} in {DisplayValueMarkdown.TableCell(scopeDetails, context.ValueFormatterRegistry?.Identity?.Markers)}";
        ResourceSummaryHtmlBuilder.Apply(context.Model, DisplayValue.Join(" in ", roleDetails, scopeDetails));
    }

    /// <summary>
    /// Formats a scope using enrichment when available.
    /// </summary>
    /// <param name="scope">The raw scope value.</param>
    /// <param name="resourceAddress">The Terraform resource address referencing the scope.</param>
    /// <returns>The scope, or <c>null</c> when the resource has none.</returns>
    private DisplayValue? FormatScope(string? scope, string resourceAddress)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            return null;
        }

        return _scopeFormatter is null ? AzureScopeParser.ParseScopeDisplay(scope) : _scopeFormatter.FormatScope(scope, resourceAddress);
    }
}
