using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Reads the ABAC condition of an <c>azurerm_role_assignment</c> change (spec S1).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
/// </summary>
internal static class RoleAssignmentConditionInput
{
    /// <summary>
    /// Creates the condition input for a resource change.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The condition input.</returns>
    internal static ConditionInput Create(ResourceChangeModel change)
        => new(
            ReadSide(change.BeforeJson, change.BeforeSensitive, afterUnknown: null),
            ReadSide(change.AfterJson, change.AfterSensitive, change.AfterUnknown),
            change.Action,
            change.Address);

    /// <summary>
    /// Reads one side. Sensitivity markers share the shape of <c>after_unknown</c> (a boolean or an
    /// object with boolean leaves), so both are read with <see cref="AfterUnknownHelper"/>. Only an
    /// explicit marker on the condition counts as unknown, so a resource whose whole state is
    /// unknown does not get a condition section it may not have.
    /// </summary>
    /// <param name="state">The before or after state.</param>
    /// <param name="sensitive">The sensitivity tree of that side.</param>
    /// <param name="afterUnknown">The <c>after_unknown</c> tree, or <c>null</c> for the before side.</param>
    /// <returns>The side.</returns>
    private static ConditionSide ReadSide(object? state, object? sensitive, object? afterUnknown)
        => new(
            ReadString(state, AzureRoleAssignmentAttributes.Condition),
            ReadString(state, AzureRoleAssignmentAttributes.ConditionVersion),
            IsSensitive(sensitive, AzureRoleAssignmentAttributes.Condition),
            AfterUnknownHelper.TryGetNode(afterUnknown, AzureRoleAssignmentAttributes.Condition)?.ValueKind == JsonValueKind.True,
            IsSensitive(sensitive, AzureRoleAssignmentAttributes.ConditionVersion));

    /// <summary>
    /// Checks whether the whole resource or one attribute is marked sensitive.
    /// </summary>
    /// <param name="sensitive">The sensitivity tree.</param>
    /// <param name="attribute">The attribute: the condition or its version.</param>
    /// <returns>Whether the attribute is sensitive.</returns>
    private static bool IsSensitive(object? sensitive, string attribute)
        => AfterUnknownHelper.IsWholeResourceUnknownAfterApply(sensitive)
            || AfterUnknownHelper.IsAttributeUnknownAfterApply(sensitive, attribute);

    /// <summary>
    /// Reads a string attribute.
    /// </summary>
    /// <param name="state">The state object.</param>
    /// <param name="name">The attribute name.</param>
    /// <returns>The value, or <c>null</c> when absent or not a string.</returns>
    private static string? ReadString(object? state, string name)
        => state is JsonElement { ValueKind: JsonValueKind.Object } element
            && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
}
