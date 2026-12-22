using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.Identity;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Applies summary overrides for AzureRM PIM eligible role assignments.
/// Related feature: docs/features/063-azure-display-enhancements/specification.md.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Builds one line from the role, scope and principal of a resource as display parts (docs/features/171-html-output/).")]
internal sealed class PimEligibleRoleAssignmentFactory : IResourceViewModelFactory
{
    /// <summary>
    /// Terraform resource type handled by this factory.
    /// </summary>
    private const string ResourceType = "azurerm_pim_eligible_role_assignment";

    /// <summary>
    /// Mapper used for resolving principal display names.
    /// </summary>
    private readonly IPrincipalMapper _principalMapper;

    /// <summary>
    /// Resolver used to format Azure role definition names for the current run.
    /// </summary>
    private readonly IRoleDefinitionResolver _roleDefinitionResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="PimEligibleRoleAssignmentFactory"/> class.
    /// </summary>
    /// <param name="principalMapper">Mapper used for principal name resolution.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for role definition names.</param>
    internal PimEligibleRoleAssignmentFactory(
        IPrincipalMapper principalMapper,
        IRoleDefinitionResolver? roleDefinitionResolver = null)
    {
        ArgumentNullException.ThrowIfNull(principalMapper);
        _principalMapper = principalMapper;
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

        var principalId = JsonFlattener.GetValue(flatState, AzureRoleAssignmentAttributes.PrincipalId);
        var principalType = JsonFlattener.GetValue(flatState, AzureRoleAssignmentAttributes.PrincipalType);
        if (string.IsNullOrWhiteSpace(principalType)
            && !string.IsNullOrWhiteSpace(principalId)
            && _principalMapper.TryGetPrincipalType(principalId, out var inferredType)
            && !string.IsNullOrWhiteSpace(inferredType))
        {
            principalType = inferredType;
        }

        var principalName = !string.IsNullOrWhiteSpace(principalId)
            ? _principalMapper.GetName(principalId, principalType, context.ResourceChange.Address) ?? principalId
            : string.Empty;

        if (string.IsNullOrWhiteSpace(roleName) || string.IsNullOrWhiteSpace(principalName))
        {
            return;
        }

        var roleAttributeName = !string.IsNullOrWhiteSpace(roleInfo.Name)
            ? AzureRoleAssignmentAttributes.RoleDefinitionName
            : AzureRoleAssignmentAttributes.RoleDefinitionId;
        var roleSummary = FormatAttributeValueTable(roleAttributeName, roleName, null);
        var roleDetails = SummaryDisplay(roleAttributeName, roleName).WithIdentity(AzureSummaryIdentities.ForRole(context, roleInfo));
        var principalSummary = FormatCodeTable(IdentityServices.Label(GetPrincipalIcon(principalType), principalName));
        var principalDetails = BuildPrincipalDetails(context, principalId, principalType, principalName);

        context.Model.Summary = $"Assign {roleSummary} to {principalSummary}";
        ResourceSummaryHtmlBuilder.Apply(context.Model, DisplayValue.Join(" to ", roleDetails, principalDetails)!.Surround("Assign "));
    }

    /// <summary>
    /// Formats the principal of the summary line with the name that the <c>principal_id</c> cell shows.
    /// </summary>
    /// <param name="context">The factory context.</param>
    /// <param name="principalId">The principal ID, or <c>null</c>.</param>
    /// <param name="principalType">The principal type of the resource or the mapping file, or <c>null</c>.</param>
    /// <param name="principalName">The mapped name, or the raw ID.</param>
    /// <returns>The principal for the summary line.</returns>
    private DisplayValue BuildPrincipalDetails(ApplyViewModelContext context, string? principalId, string? principalType, string principalName)
    {
        var typeIcon = GetPrincipalIcon(principalType);
        if (AzureSummaryIdentities.ForPrincipal(context.ValueFormatterRegistry?.Identity, _principalMapper, principalId) is { } reference)
        {
            return DisplayValue.Code(IdentityServices.Label(AzureSummaryIdentities.KindIcon(_principalMapper, principalId!, typeIcon), principalName)).WithIdentity(reference);
        }

        // An ID that the mapping file does not name shows the name of its table cell, for example from the plan.
        return SummaryLineIdentity.TryFormat(context.Model, AzureRoleAssignmentAttributes.PrincipalId, principalId)
            ?? DisplayValue.Code(IdentityServices.Label(typeIcon, principalName))
                .WithIdentity(SummaryLineIdentity.Ambiguity(context.Model, AzureRoleAssignmentAttributes.PrincipalId, principalId));
    }
}
