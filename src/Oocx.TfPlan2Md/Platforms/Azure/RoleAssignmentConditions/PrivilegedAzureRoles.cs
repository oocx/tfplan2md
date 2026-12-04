namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Built-in roles whose permissions grant <c>Microsoft.Authorization/roleAssignments/write</c>
/// without a role-definition condition, so a delegate who may assign them can escalate privileges
/// (spec W3). Custom roles are never privileged because their permissions are unknown.
/// </summary>
/// <remarks>
/// Derived on 2026-12-04 from the 995 built-in roles of
/// <c>az role definition list --query "[?roleType=='BuiltInRole']"</c>: 26 roles grant the action
/// directly or by wildcard (not removed by <c>NotActions</c>), and 23 of them only under a condition
/// that Azure attaches to the built-in role itself. The three below grant it unconditionally.
/// Re-derive the list when Microsoft adds such a role.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 3).
/// </remarks>
internal static class PrivilegedAzureRoles
{
    /// <summary>
    /// Gets the privileged roles in the order warnings list them.
    /// </summary>
    internal static IReadOnlyList<PrivilegedRole> All { get; } =
    [
        new("8e3af657-a8ff-443c-a75c-2fe8c4bcb635", "Owner"),
        new("18d7d88d-d35e-4fb5-a5c3-7773c20a72d9", "User Access Administrator"),
        new("f58310d9-a9f6-439a-9e8d-f62e7b41a168", "Role Based Access Control Administrator"),
    ];

    /// <summary>
    /// Finds the privileged role a condition value refers to.
    /// </summary>
    /// <param name="value">A role value from a condition.</param>
    /// <returns>The role, or <c>null</c> when the value is not a privileged role.</returns>
    internal static PrivilegedRole? Find(string value)
        => All.FirstOrDefault(role => value.Contains(role.Id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// A privileged built-in role.
/// </summary>
/// <param name="Id">The role definition GUID.</param>
/// <param name="Name">The role name.</param>
internal sealed record PrivilegedRole(string Id, string Name);
