namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// One side of a condition change, extracted by a provider from its own attribute names, so this
/// namespace stays free of Terraform resource and attribute names.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 6).
/// </summary>
/// <param name="Text">The condition text, or <c>null</c> when absent.</param>
/// <param name="Version">The condition version, or <c>null</c> when absent.</param>
/// <param name="IsSensitive">Whether Terraform marks the condition as sensitive on this side.</param>
/// <param name="IsUnknown">Whether the condition is known only after apply (after side only).</param>
/// <param name="IsVersionSensitive">Whether Terraform marks the condition version as sensitive on this side.</param>
internal sealed record ConditionSide(string? Text, string? Version, bool IsSensitive, bool IsUnknown, bool IsVersionSensitive = false)
{
    /// <summary>Gets a side without a condition.</summary>
    internal static ConditionSide Absent { get; } = new(null, null, IsSensitive: false, IsUnknown: false);

    /// <summary>Gets a value indicating whether the side has condition text other than whitespace.</summary>
    internal bool HasText => !string.IsNullOrWhiteSpace(Text);
}

/// <summary>
/// The condition of one resource change.
/// </summary>
/// <param name="Before">The before side.</param>
/// <param name="After">The after side.</param>
/// <param name="Action">The Terraform action of the resource.</param>
/// <param name="ResourceAddress">The resource address, for <c>--debug</c> diagnostics (R7).</param>
internal sealed record ConditionInput(ConditionSide Before, ConditionSide After, string Action, string ResourceAddress)
{
    /// <summary>
    /// Gets a value indicating whether either side has a condition, so the provider hands the
    /// condition to the section and leaves it out of its own tables (P1).
    /// </summary>
    internal bool HasCondition => Before.HasText || After.HasText || After.IsUnknown;
}
