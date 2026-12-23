using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzApi.Helpers;

/// <summary>
/// Reads the ABAC condition from the body of an <c>azapi_resource</c> whose type is a role
/// assignment or a PIM schedule request (spec S2, S3).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
/// </summary>
internal static class AzApiRoleAssignmentConditionInput
{
    /// <summary>Flattened body path of the condition.</summary>
    private const string ConditionPath = "properties.condition";

    /// <summary>Flattened body path of the condition version.</summary>
    private const string ConditionVersionPath = "properties.conditionVersion";

    /// <summary>Name of the body attribute.</summary>
    private const string BodyAttribute = "body";

    /// <summary>Resource types whose body condition is shown in the section, matched without API version.</summary>
    private static readonly string[] ConditionTypes =
    [
        "Microsoft.Authorization/roleAssignments",
        "Microsoft.Authorization/roleEligibilityScheduleRequests",
        "Microsoft.Authorization/roleAssignmentScheduleRequests",
    ];

    /// <summary>
    /// Gets the body paths that the condition section shows, so the body table leaves them out (P1, P5).
    /// </summary>
    internal static IReadOnlySet<string> ExcludedPaths { get; } = new HashSet<string>(StringComparer.Ordinal) { ConditionPath, ConditionVersionPath };

    /// <summary>
    /// Creates the condition input when the resource type carries a role assignment condition.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="type">The AzAPI type, such as <c>Microsoft.Authorization/roleAssignments@2022-04-01</c>.</param>
    /// <returns>The input, or <c>null</c> for any other type.</returns>
    internal static ConditionInput? TryCreate(ResourceChangeModel change, string? type)
    {
        var typeName = type?.Split('@')[0];
        if (typeName is null || !ConditionTypes.Contains(typeName, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        return new ConditionInput(
            ReadSide(change.BeforeJson, change.BeforeSensitive, unknown: false),
            ReadSide(change.AfterJson, change.AfterSensitive, IsUnknown(change.AfterUnknown)),
            change.Action,
            change.Address);
    }

    /// <summary>
    /// Creates the condition input with every sensitivity mark that covers the condition or its version, a mark on the
    /// whole resource included. The markdown report uses <see cref="TryCreate"/>, whose text must not change on the 2.x
    /// branch.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="type">The AzAPI type.</param>
    /// <returns>The input, or <c>null</c> for any other type.</returns>
    internal static ConditionInput? TryCreateMasked(ResourceChangeModel change, string? type)
    {
        if (TryCreate(change, type) is not { } input)
        {
            return null;
        }

        return input with { Before = Mark(input.Before, change.BeforeSensitive), After = Mark(input.After, change.AfterSensitive) };

        static ConditionSide Mark(ConditionSide side, object? sensitive)
        {
            var paths = AzApiSensitivityHelper.Flatten(AzApiMetadataExtractor.AttributeSensitivity(sensitive, BodyAttribute));
            return side with
            {
                IsSensitive = side.IsSensitive || AzApiSensitivityHelper.IsPathSensitive(ConditionPath, paths),
                IsVersionSensitive = side.IsVersionSensitive || AzApiSensitivityHelper.IsPathSensitive(ConditionVersionPath, paths),
            };
        }
    }

    /// <summary>
    /// Reads one side from the body, which may be an object or a JSON string.
    /// </summary>
    /// <param name="state">The before or after state.</param>
    /// <param name="sensitive">The sensitivity tree of that side.</param>
    /// <param name="unknown">Whether the condition is known only after apply.</param>
    /// <returns>The side.</returns>
    private static ConditionSide ReadSide(object? state, object? sensitive, bool unknown)
    {
        AzApiMetadataExtractor.TryGetProperty(state, BodyAttribute, out var body);
        var values = AzApiBodyFlattener.FlattenToDictionary(body);
        var sensitivePaths = AzApiSensitivityHelper.Flatten(AzApiMetadataExtractor.AttributeSensitivity(sensitive, BodyAttribute));

        return new ConditionSide(
            values.GetValueOrDefault(ConditionPath)?.ToString(),
            values.GetValueOrDefault(ConditionVersionPath)?.ToString(),
            AzApiSensitivityHelper.IsPathSensitive(ConditionPath, sensitivePaths),
            unknown,
            AzApiSensitivityHelper.IsPathSensitive(ConditionVersionPath, sensitivePaths));
    }

    /// <summary>
    /// Checks for an explicit unknown marker on the body condition.
    /// </summary>
    /// <param name="afterUnknown">The <c>after_unknown</c> tree.</param>
    /// <returns>Whether the condition is marked unknown.</returns>
    private static bool IsUnknown(object? afterUnknown)
        => AfterUnknownHelper.TryGetNode(afterUnknown, BodyAttribute + "." + ConditionPath)?.ValueKind == JsonValueKind.True;
}
