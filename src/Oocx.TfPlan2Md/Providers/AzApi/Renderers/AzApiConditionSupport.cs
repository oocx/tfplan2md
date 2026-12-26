using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzApi.Renderers;

/// <summary>
/// Isolates optional ABAC role-assignment condition construction and rendering for <see cref="AzApiResourceRenderer"/>
/// so composition classes remain below Roslyn coupling thresholds.
/// </summary>
internal static class AzApiConditionSupport
{
    /// <summary>
    /// Builds an optional ABAC condition section for <c>azapi_resource</c> role assignments or role eligibility requests.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="resourceType">Normalized AzAPI resource type identifier from metadata.</param>
    /// <param name="context">Render context.</param>
    /// <param name="roleResolver">Resolver for Azure role definitions.</param>
    /// <param name="principalMapper">Mapper for Azure AD principals.</param>
    /// <returns>The condition section view model when the resource defines a condition; otherwise <c>null</c>.</returns>
    internal static ConditionSectionModel? TryBuildConditionSection(
        ResourceChangeModel change,
        string? resourceType,
        IRenderContext context,
        IRoleDefinitionResolver roleResolver,
        IPrincipalMapper principalMapper)
    {
        var conditionInput = AzApiRoleAssignmentConditionInput.TryCreate(change, resourceType);
        return conditionInput?.HasCondition == true
            ? ConditionSectionBuilder.Build(conditionInput, context, roleResolver, principalMapper)
            : null;
    }

    /// <summary>
    /// Renders an optional ABAC condition section with a leading blank line when non-null.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="conditionSection">Condition section view model, or <c>null</c>.</param>
    /// <param name="context">Render context.</param>
    internal static void RenderOptionalConditionSection(
        MarkdownWriter writer,
        ConditionSectionModel? conditionSection,
        IRenderContext context)
    {
        if (conditionSection is null)
        {
            return;
        }

        writer.BlankLine();
        ConditionSectionRenderer.Render(writer, conditionSection, context);
    }

    /// <summary>
    /// Returns the excluded body paths for role-assignment condition blocks so <c>RenderBody</c> skips duplicated properties.
    /// </summary>
    /// <param name="conditionSection">Active condition section, if present.</param>
    /// <returns>Set of excluded paths or <c>null</c>.</returns>
    internal static IReadOnlySet<string>? GetExcludedBodyPaths(ConditionSectionModel? conditionSection)
        => conditionSection is null ? null : AzApiRoleAssignmentConditionInput.ExcludedPaths;
}
