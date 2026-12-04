namespace Oocx.TfPlan2Md.Tests.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Shared ABAC condition fixtures. The eight Microsoft examples are copied verbatim from
/// https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples
/// (fetched 2026-12-04), including the trailing space after each <c>OR</c>.
/// Related feature: docs/features/159-abac-condition-display/specification.md.
/// </summary>
internal static class ConditionFixtures
{
    /// <summary>Built-in role Owner.</summary>
    internal const string Owner = "8e3af657-a8ff-443c-a75c-2fe8c4bcb635";

    /// <summary>Built-in role User Access Administrator.</summary>
    internal const string UserAccessAdministrator = "18d7d88d-d35e-4fb5-a5c3-7773c20a72d9";

    /// <summary>Built-in role Role Based Access Control Administrator.</summary>
    internal const string RbacAdministrator = "f58310d9-a9f6-439a-9e8d-f62e7b41a168";

    /// <summary>Built-in role Backup Contributor.</summary>
    internal const string BackupContributor = "5e467623-bb1f-42f4-a55d-6e525e11384b";

    /// <summary>Built-in role Backup Reader.</summary>
    internal const string BackupReader = "a795c7a0-d4a2-40c1-ae25-d81f01202912";

    /// <summary>Built-in role Storage Blob Data Reader.</summary>
    internal const string StorageBlobDataReader = "2a2b9908-6ea1-4ae2-8e65-a410df84e7d1";

    /// <summary>Built-in role Storage Blob Data Contributor.</summary>
    internal const string StorageBlobDataContributor = "ba92f5b4-2d11-453d-a403-e96b0029c9fe";

    /// <summary>Built-in role Storage Queue Data Reader.</summary>
    internal const string StorageQueueDataReader = "19e7f393-937e-4f77-808e-94535e297925";

    /// <summary>Built-in role Contributor.</summary>
    internal const string Contributor = "b24988ac-6180-42a0-ab88-20f7382dd24c";

    /// <summary>Built-in role AcrPull.</summary>
    internal const string AcrPull = "7f951dda-4ed3-4680-a7ca-43fe172d538d";

    /// <summary>Group Marketing in Microsoft's example 3.</summary>
    internal const string MarketingGroup = "aaaaaaaa-bbbb-cccc-1111-222222222222";

    /// <summary>Group Sales in Microsoft's example 3.</summary>
    internal const string SalesGroup = "bbbbbbbb-cccc-dddd-2222-333333333333";

    /// <summary>User Dara in Microsoft's examples 4 and 5.</summary>
    internal const string DaraUser = "cccccccc-dddd-eeee-3333-444444444444";

    /// <summary>Microsoft example 1: constrain roles.</summary>
    internal const string Example1ConstrainRoles = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
         )
        )
        """;

    /// <summary>Microsoft example 2: constrain roles and principal types.</summary>
    internal const string Example2RolesAndPrincipalTypes = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
          AND
          @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'User', 'Group'}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
          AND
          @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'User', 'Group'}
         )
        )
        """;

    /// <summary>Microsoft example 3: constrain roles and specific groups.</summary>
    internal const string Example3RolesAndGroups = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
          AND
          @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {aaaaaaaa-bbbb-cccc-1111-222222222222, bbbbbbbb-cccc-dddd-2222-333333333333}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
          AND
          @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {aaaaaaaa-bbbb-cccc-1111-222222222222, bbbbbbbb-cccc-dddd-2222-333333333333}
         )
        )
        """;

    /// <summary>Microsoft example 4: constrain virtual machine management.</summary>
    internal const string Example4VirtualMachines = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {1c0163c0-47e6-4577-8991-ea5c82e286e4, fb879df8-f326-4884-b1cf-06f3ad86be52}
          AND
          @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {cccccccc-dddd-eeee-3333-444444444444}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {1c0163c0-47e6-4577-8991-ea5c82e286e4, fb879df8-f326-4884-b1cf-06f3ad86be52}
          AND
          @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {cccccccc-dddd-eeee-3333-444444444444}
         )
        )
        """;

    /// <summary>Microsoft example 5: constrain AKS cluster management.</summary>
    internal const string Example5Aks = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {3498e952-d568-435e-9b2c-8d77e338d7f7, b1ff04bb-8a4e-4dc4-8eb5-8693973ce19b, 7f6c6a51-bcf8-42ba-9220-52d62157d7db, a7ffa36f-339b-4b5c-8bdf-e2c188b2c0eb}
          AND
          @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {cccccccc-dddd-eeee-3333-444444444444}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {3498e952-d568-435e-9b2c-8d77e338d7f7, b1ff04bb-8a4e-4dc4-8eb5-8693973ce19b, 7f6c6a51-bcf8-42ba-9220-52d62157d7db, a7ffa36f-339b-4b5c-8bdf-e2c188b2c0eb}
          AND
          @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {cccccccc-dddd-eeee-3333-444444444444}
         )
        )
        """;

    /// <summary>Microsoft example 6: constrain ACR management.</summary>
    internal const string Example6Acr = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d}
          AND
          @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d}
          AND
          @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
         )
        )
        """;

    /// <summary>Microsoft example 7: constrain add role assignments (write only).</summary>
    internal const string Example7WriteOnly = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
         )
        )
        """;

    /// <summary>Microsoft example 8: allow most roles, but not Owner, RBAC Administrator or User Access Administrator.</summary>
    internal const string Example8AllExceptPrivileged = """
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
         )
         OR
         (
          @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAllValues:GuidNotEquals {8e3af657-a8ff-443c-a75c-2fe8c4bcb635, f58310d9-a9f6-439a-9e8d-f62e7b41a168, 18d7d88d-d35e-4fb5-a5c3-7773c20a72d9}
         )
        )
        AND
        (
         (
          !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
         )
         OR
         (
          @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAllValues:GuidNotEquals {8e3af657-a8ff-443c-a75c-2fe8c4bcb635, f58310d9-a9f6-439a-9e8d-f62e7b41a168, 18d7d88d-d35e-4fb5-a5c3-7773c20a72d9}
         )
        )
        """;

    /// <summary>The condition from bug #695, ending in a newline as Terraform heredocs do.</summary>
    internal const string Issue695 = "(\n (\n  !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})\n )\n OR\n (\n  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe}\n  AND\n  @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}\n )\n)\nAND\n(\n (\n  !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})\n )\n OR\n (\n  @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe}\n  AND\n  @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}\n )\n)\n";

    /// <summary>A storage data-plane condition with a case-sensitive tag key, a pipe and a star inside quoted strings.</summary>
    internal const string StorageTagCondition = """
        (
         (
          !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read'})
         )
         OR
         (
          @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs/tags:Project<$key_case_sensitive$>] StringEquals 'Cascade|*'
         )
        )
        """;

    /// <summary>The unrecognised client IP condition from the role-assignments snapshot plan.</summary>
    internal const string ClientIpCondition = "request.clientip != '10.0.0.0/24'";

    /// <summary>
    /// Builds a write clause in canonical form.
    /// </summary>
    /// <param name="constraints">The constraint expression of the clause.</param>
    /// <returns>The clause text.</returns>
    internal static string WriteClause(string constraints)
        => $"(!(ActionMatches{{'Microsoft.Authorization/roleAssignments/write'}}) OR ({constraints}))";

    /// <summary>
    /// Builds a delete clause in canonical form.
    /// </summary>
    /// <param name="constraints">The constraint expression of the clause.</param>
    /// <returns>The clause text.</returns>
    internal static string DeleteClause(string constraints)
        => $"(!(ActionMatches{{'Microsoft.Authorization/roleAssignments/delete'}}) OR ({constraints}))";

    /// <summary>
    /// Builds a role inclusion comparison.
    /// </summary>
    /// <param name="source">The attribute source, Request or Resource.</param>
    /// <param name="roles">The role GUIDs.</param>
    /// <returns>The comparison text.</returns>
    internal static string Roles(string source, params string[] roles)
        => $"@{source}[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {{{string.Join(", ", roles)}}}";

    /// <summary>
    /// Builds a role exclusion comparison.
    /// </summary>
    /// <param name="source">The attribute source, Request or Resource.</param>
    /// <param name="roles">The role GUIDs.</param>
    /// <returns>The comparison text.</returns>
    internal static string RolesExcept(string source, params string[] roles)
        => $"@{source}[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAllValues:GuidNotEquals {{{string.Join(", ", roles)}}}";

    /// <summary>
    /// Builds a principal type inclusion comparison.
    /// </summary>
    /// <param name="source">The attribute source, Request or Resource.</param>
    /// <param name="types">The principal types.</param>
    /// <returns>The comparison text.</returns>
    internal static string PrincipalTypes(string source, params string[] types)
        => $"@{source}[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {{{string.Join(", ", types.Select(type => $"'{type}'"))}}}";

    /// <summary>
    /// Builds a principal inclusion comparison.
    /// </summary>
    /// <param name="source">The attribute source, Request or Resource.</param>
    /// <param name="principals">The principal object IDs.</param>
    /// <returns>The comparison text.</returns>
    internal static string Principals(string source, params string[] principals)
        => $"@{source}[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {{{string.Join(", ", principals)}}}";
}
