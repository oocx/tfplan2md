namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// What a GUID in a condition is compared with, which decides how it may be resolved (R1–R4).
/// </summary>
internal enum ConditionReferenceKind
{
    /// <summary>
    /// Compared with no known attribute (R4); resolved through the generic identity resolver unless
    /// <c>--no-resolve-guids</c> is set (docs/features/147-guid-display-name-resolution/specification.md).
    /// </summary>
    Other,

    /// <summary>Compared with the role definition ID (R1).</summary>
    Role,

    /// <summary>Compared with the principal ID (R2).</summary>
    Principal,
}

/// <summary>
/// One GUID referenced by a condition.
/// </summary>
/// <param name="Id">The GUID as first written in the condition.</param>
/// <param name="Kind">What the GUID is compared with.</param>
/// <param name="DisplayName">The resolved name with its icon, unescaped, or <c>null</c> when not resolved.</param>
internal sealed record ConditionReference(string Id, ConditionReferenceKind Kind, string? DisplayName);

/// <summary>
/// The GUIDs of a condition in order of first appearance, with case-insensitive lookup (R6).
/// </summary>
/// <param name="All">Every distinct GUID, before side first.</param>
internal sealed record ConditionReferences(IReadOnlyList<ConditionReference> All)
{
    /// <summary>Gets an empty reference list.</summary>
    internal static ConditionReferences Empty { get; } = new([]);

    /// <summary>
    /// Finds the reference for a condition value, which is a GUID or contains one.
    /// </summary>
    /// <param name="value">The value as written in the condition.</param>
    /// <returns>The reference, or <c>null</c> when the value holds no known GUID.</returns>
    internal ConditionReference? Find(string value)
    {
        var match = ConditionReferenceResolver.GuidPattern().Match(value);
        return match.Success
            ? All.FirstOrDefault(reference => string.Equals(reference.Id, match.Value, StringComparison.OrdinalIgnoreCase))
            : null;
    }
}
