using System;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM;

/// <summary>
/// Formats Azure role definition attributes with mapped role names.
/// </summary>
/// <remarks>
/// Related feature: docs/features/063-azure-display-enhancements/specification.md.
/// </remarks>
internal sealed class RoleDefinitionFormatter : IValueFormatter
{
    /// <summary>
    /// Resolver used to format Azure role definition identifiers for the current run.
    /// </summary>
    private readonly IRoleDefinitionResolver _roleDefinitionResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleDefinitionFormatter"/> class.
    /// </summary>
    /// <param name="roleDefinitionResolver">Optional run-scoped resolver for role definitions.</param>
    internal RoleDefinitionFormatter(IRoleDefinitionResolver? roleDefinitionResolver = null)
    {
        _roleDefinitionResolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
    }

    /// <summary>
    /// Attempts to format role definition values into a human-readable form.
    /// </summary>
    /// <param name="context">The resolution context to evaluate.</param>
    /// <returns>A formatted role string when handled; otherwise null.</returns>
    public DisplayValue? TryFormat(ServiceResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(context.Value))
        {
            return null;
        }

        var roleInfo = _roleDefinitionResolver.GetRoleDefinition(context.Value, null);
        if (string.IsNullOrWhiteSpace(roleInfo.FullName))
        {
            return null;
        }

        // Name only with a legend row when identity resolution is on (feature 147, decision R3).
        if (roleInfo.Source is not null
            && context.Identity?.NameDisplay(MarkdownGeneration.Identity.IdentityIcons.Role, roleInfo.Name, roleInfo.Id, roleInfo.Source) is { } resolved)
        {
            return resolved;
        }

        var roleText = $"🛡️{MarkdownHelpers.NonBreakingSpace}{roleInfo.FullName}";
        return DisplayValue.Code(roleText);
    }
}
