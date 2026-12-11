# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 8 | 1 azapi_resource<br/>7 azurerm_role_assignment |
| 🔄 Change | 4 | 1 azapi_resource<br/>3 azurerm_role_assignment |
| ❌ Destroy | 1 | 1 azurerm_role_assignment |
| **Total** | **13** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>constrained_rbac_admin</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

RBAC admin constrained to storage blob data roles for service principals

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `💻 Delegation Pipeline (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| description | `RBAC admin constrained to storage blob data roles for service principals` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
(
 (
  !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
 )
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe}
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
  @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe}
  AND
  @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
 )
)

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `2a2b9908-6ea1-4ae2-8e65-a410df84e7d1` | 🛡️ Storage Blob Data Reader |
| `ba92f5b4-2d11-453d-a403-e96b0029c9fe` | 🛡️ Storage Blob Data Contributor |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>backup_delegation</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Backup operators may delegate backup roles to marketing, sales and Dara

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `💻 Delegation Pipeline (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| description | `Backup operators may delegate backup roles to marketing, sales and Dara` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Backup Contributor, 🛡️ Backup Reader | any | 👥 Marketing, 👥 Sales, `cccccccc-dddd-eeee-3333-444444444444` |
| Remove roles (`roleAssignments/delete`) | 🛡️ Backup Contributor, 🛡️ Backup Reader | any | 👥 Marketing, 👥 Sales, `cccccccc-dddd-eeee-3333-444444444444` |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
(
 (
  !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
 )
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}
  AND
  @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {aaaaaaaa-bbbb-cccc-1111-222222222222, bbbbbbbb-cccc-dddd-2222-333333333333, cccccccc-dddd-eeee-3333-444444444444}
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
  @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {aaaaaaaa-bbbb-cccc-1111-222222222222, bbbbbbbb-cccc-dddd-2222-333333333333, cccccccc-dddd-eeee-3333-444444444444}
 )
)

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `5e467623-bb1f-42f4-a55d-6e525e11384b` | 🛡️ Backup Contributor |
| `a795c7a0-d4a2-40c1-ae25-d81f01202912` | 🛡️ Backup Reader |
| `aaaaaaaa-bbbb-cccc-1111-222222222222` | 👥 Marketing |
| `bbbbbbbb-cccc-dddd-2222-333333333333` | 👥 Sales |
| `cccccccc-dddd-eeee-3333-444444444444` | not resolved |

</details>

</details>

<details open style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>escalation</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Escalation risk: write-only clause allowing Owner and User Access Administrator

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `💻 Delegation Pipeline (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| description | `Escalation risk: write-only clause allowing Owner and User Access Administrator` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation

- ⚠️ **High:** `Assign roles` allows the privileged role 🛡️ Owner. The delegate can grant this role and escalate privileges.
- ⚠️ **High:** `Assign roles` allows the privileged role 🛡️ User Access Administrator. The delegate can grant this role and escalate privileges.
- ⚠️ **Medium:** `Remove roles` is not restricted by this condition. Any role assignment at this scope may be removed.

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Owner, 🛡️ User Access Administrator | any | any |
| Remove roles (`roleAssignments/delete`) | not restricted by this condition | | |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
(
 (
  !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
 )
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {8e3af657-a8ff-443c-a75c-2fe8c4bcb635, 18d7d88d-d35e-4fb5-a5c3-7773c20a72d9}
 )
)

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `8e3af657-a8ff-443c-a75c-2fe8c4bcb635` | 🛡️ Owner |
| `18d7d88d-d35e-4fb5-a5c3-7773c20a72d9` | 🛡️ User Access Administrator |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>all_except_privileged</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Allow all roles except the privileged ones

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `💻 Delegation Pipeline (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| description | `Allow all roles except the privileged ones` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | all except 🛡️ Owner, 🛡️ Role Based Access Control Administrator, 🛡️ User Access Administrator | any | any |
| Remove roles (`roleAssignments/delete`) | all except 🛡️ Owner, 🛡️ Role Based Access Control Administrator, 🛡️ User Access Administrator | any | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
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

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `8e3af657-a8ff-443c-a75c-2fe8c4bcb635` | 🛡️ Owner |
| `f58310d9-a9f6-439a-9e8d-f62e7b41a168` | 🛡️ Role Based Access Control Administrator |
| `18d7d88d-d35e-4fb5-a5c3-7773c20a72d9` | 🛡️ User Access Administrator |

</details>

</details>

<details open style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>different_constraints</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Write and delete allow different roles

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `💻 Delegation Pipeline (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| description | `Write and delete allow different roles` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation

- ℹ️ **Low:** `Assign roles` and `Remove roles` allow different roles: `Assign roles` allows 🛡️ Backup Reader, 🛡️ Backup Operator (Custom); `Remove roles` allows 🛡️ Backup Reader.

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Backup Reader, 🛡️ Backup Operator (Custom) | any | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Backup Reader | any | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
(
 (
  !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
 )
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {a795c7a0-d4a2-40c1-ae25-d81f01202912, c0ffee00-1111-2222-3333-444444444444}
 )
)
AND
(
 (
  !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
 )
 OR
 (
  @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {a795c7a0-d4a2-40c1-ae25-d81f01202912}
 )
)

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `a795c7a0-d4a2-40c1-ae25-d81f01202912` | 🛡️ Backup Reader |
| `c0ffee00-1111-2222-3333-444444444444` | 🛡️ Backup Operator (Custom) |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_role_assignment <b><code>storage_delegation</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Storage delegation, now including queues and groups

| Attribute | Before | After |
| ----------- | -------- | ------- |
| description | `Storage delegation` | `Storage delegation, now including queues and groups` |

**Condition (ABAC v2.0):** changed

Changes:

- Assign roles — allowed roles: added 🛡️ Storage Queue Data Reader
- Assign roles — allowed principal types: added 👥 Group
- Remove roles — allowed roles: added 🛡️ Storage Queue Data Reader
- Remove roles — allowed principal types: added 👥 Group

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor, 🛡️ Storage Queue Data Reader | 💻 ServicePrincipal, 👥 Group | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor, 🛡️ Storage Queue Data Reader | 💻 ServicePrincipal, 👥 Group | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

<pre style="font-family: monospace; line-height: 1.5;"><code>(
 (
  !(ActionMatches{&#39;Microsoft.Authorization/roleAssignments/write&#39;})
 )
 OR
 (
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe}</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe<span style="background-color: #acf2bd; color: #24292e;">, 19e7f393-937e-4f77-808e-94535e297925</span>}</span>
  AND
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;ServicePrincipal&#39;}</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;ServicePrincipal&#39;<span style="background-color: #acf2bd; color: #24292e;">, &#39;Group&#39;</span>}</span>
 )
)
AND
(
 (
  !(ActionMatches{&#39;Microsoft.Authorization/roleAssignments/delete&#39;})
 )
 OR
 (
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe}</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1, ba92f5b4-2d11-453d-a403-e96b0029c9fe<span style="background-color: #acf2bd; color: #24292e;">, 19e7f393-937e-4f77-808e-94535e297925</span>}</span>
  AND
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;ServicePrincipal&#39;}</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;ServicePrincipal&#39;<span style="background-color: #acf2bd; color: #24292e;">, &#39;Group&#39;</span>}</span>
 )
)

</code></pre>

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `2a2b9908-6ea1-4ae2-8e65-a410df84e7d1` | 🛡️ Storage Blob Data Reader |
| `ba92f5b4-2d11-453d-a403-e96b0029c9fe` | 🛡️ Storage Blob Data Contributor |
| `19e7f393-937e-4f77-808e-94535e297925` | 🛡️ Storage Queue Data Reader |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_role_assignment <b><code>reformatted</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Backup delegation for users and groups

**Condition (ABAC v2.0):** unchanged (reformatted)

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Backup Reader, 🛡️ Backup Contributor | 👥 Group, 👤 User | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Backup Reader, 🛡️ Backup Contributor | 👥 Group, 👤 User | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

<pre style="font-family: monospace; line-height: 1.5;"><code><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- (</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  (</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   !(ActionMatches{&#39;Microsoft.Authorization/roleAssignments/write&#39;})</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  )</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  OR</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  (</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   AND</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;User&#39;, &#39;Group&#39;}</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  )</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- )</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- AND</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- (</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  (</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   !(ActionMatches{&#39;Microsoft.Authorization/roleAssignments/delete&#39;})</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  )</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  OR</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  (</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {5e467623-bb1f-42f4-a55d-6e525e11384b, a795c7a0-d4a2-40c1-ae25-d81f01202912}</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   AND</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-   @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;User&#39;, &#39;Group&#39;}</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">-  )</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- )</span>
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- </span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">(!ActionMatches{&#39;Microsoft.Authorization/roleAssignments/delete&#39;} || (@Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;Group&#39;, &#39;User&#39;} &amp;&amp; @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {a795c7a0-d4a2-40c1-ae25-d81f01202912, 5e467623-bb1f-42f4-a55d-6e525e11384b})) &amp;&amp; (!ActionMatches{&#39;Microsoft.Authorization/roleAssignments/write&#39;} || (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {a795c7a0-d4a2-40c1-ae25-d81f01202912, 5e467623-bb1f-42f4-a55d-6e525e11384b} &amp;&amp; @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;Group&#39;, &#39;User&#39;}))</span></span>
</code></pre>

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `5e467623-bb1f-42f4-a55d-6e525e11384b` | 🛡️ Backup Contributor |
| `a795c7a0-d4a2-40c1-ae25-d81f01202912` | 🛡️ Backup Reader |

</details>

</details>

<details open style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_role_assignment <b><code>condition_removed</code></b> — <code>💻 Delegation Pipeline</code> → <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code></summary>
<br>

Condition is being removed

**Condition (ABAC v2.0):** removed

- ⚠️ **High:** The condition is removed. After this change, the role assignment is not constrained by a condition.

Before the change:

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Backup Contributor, 🛡️ Backup Reader | any | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Backup Contributor, 🛡️ Backup Reader | any | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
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

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `5e467623-bb1f-42f4-a55d-6e525e11384b` | 🛡️ Backup Contributor |
| `a795c7a0-d4a2-40c1-ae25-d81f01202912` | 🛡️ Backup Reader |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>storage_tags</code></b> — <code>👥 Marketing</code> → <code>🛡️ Storage Blob Data Reader</code> on <code>📁 rg-delegation</code></summary>
<br>

Read blobs tagged for project Cascade

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `👥 Marketing (Group)` [`aaaaaaaa-bbbb-cccc-1111-222222222222`] |
| principal_type | `👥 Group` |
| description | `Read blobs tagged for project Cascade` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Storage Blob Data Reader` |

**Condition (ABAC v2.0):** not summarised

<details>
<summary>Raw condition</summary>

```
(
 (
  !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read'})
 )
 OR
 (
  @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs/tags:Project<$key_case_sensitive$>] StringEquals 'Cascade'
 )
)

```

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ azurerm_role_assignment <b><code>retired</code></b> — remove <code>🛡️ Role Based Access Control Administrator</code> on <code>📁 rg-delegation</code> from <code>💻 Delegation Pipeline</code></summary>
<br>

Retired backup delegation

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| role_definition_id | `🛡️ Role Based Access Control Administrator` (`f58310d9-a9f6-439a-9e8d-f62e7b41a168`) |
| principal_id | `💻 Delegation Pipeline (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| name | `🆔 aaaa0010` |
| description | `Retired backup delegation` |
| skip_service_principal_aad_check | `❌ false` |
| id | RoleAssignments `🆔 aaaa0010` in resource group `📁 rg-delegation` of subscription `🔑 00000000-0000-0000-0000-000000000000` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Backup Contributor, 🛡️ Backup Reader | any | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Backup Contributor, 🛡️ Backup Reader | any | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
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

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `5e467623-bb1f-42f4-a55d-6e525e11384b` | 🛡️ Backup Contributor |
| `a795c7a0-d4a2-40c1-ae25-d81f01202912` | 🛡️ Backup Reader |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azapi_resource <b><code>pim_rbac_admin</code></b> — <code>🆔 pim-rbac-admin</code></summary>
<br>

**Type:** `Microsoft.Authorization/roleEligibilityScheduleRequests@2022-04-01-preview`

| Attribute | Value |
|-----------|-------|
| name | `🆔 pim-rbac-admin` |
| parent_id | `rg-delegation` |

#### Body — `azapi_resource.pim_rbac_admin`

| Property | Value |
|----------|-------|
| roleDefinitionId | `/providers/Microsoft.Authorization/roleDefinitions/f58310d9-a9f6-439a-9e8d-f62e7b41a168` |
| principalId | `11111111-1111-1111-1111-111111111111` |
| principalType | `ServicePrincipal` |
| requestType | `AdminAssign` |
| justification | `Eligible RBAC admin for ACR pull delegation` |

**Condition (ABAC v2.0):** role assignment delegation

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ AcrPull | 💻 ServicePrincipal | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ AcrPull | 💻 ServicePrincipal | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

```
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

```

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `7f951dda-4ed3-4680-a7ca-43fe172d538d` | 🛡️ AcrPull |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azapi_resource <b><code>rbac_admin_update</code></b> — <code>🆔 rbac-admin-update</code> | 1 🔧 body.properties.condition</summary>
<br>

**Type:** `Microsoft.Authorization/roleAssignments@2022-04-01`

| Attribute | Value |
|-----------|-------|
| name | `🆔 rbac-admin-update` |
| parent_id | `rg-delegation` |

**Condition (ABAC v2.0):** changed

Changes:

- Assign roles — allowed principal types: any → 💻 ServicePrincipal
- Remove roles: now restricted

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ AcrPull | 💻 ServicePrincipal | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ AcrPull | 💻 ServicePrincipal | any |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

<pre style="font-family: monospace; line-height: 1.5;"><code>(
 (
  !(ActionMatches{&#39;Microsoft.Authorization/roleAssignments/write&#39;})
 )
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d}
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   AND</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;ServicePrincipal&#39;}</span>
 )
)
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+ AND</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+ (</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+  (</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   !(ActionMatches{&#39;Microsoft.Authorization/roleAssignments/delete&#39;})</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+  )</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+  OR</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+  (</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d}</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   AND</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+   @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {&#39;ServicePrincipal&#39;}</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+  )</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+ )</span>

</code></pre>

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `7f951dda-4ed3-4680-a7ca-43fe172d538d` | 🛡️ AcrPull |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>plain_reader</code></b> — <code>👥 Marketing</code> → <code>🛡️ Reader</code> on <code>📁 rg-delegation</code></summary>
<br>

Plain reader without a condition

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-delegation` in subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `👥 Marketing (Group)` [`aaaaaaaa-bbbb-cccc-1111-222222222222`] |
| principal_type | `👥 Group` |
| description | `Plain reader without a condition` |
| skip_service_principal_aad_check | `❌ false` |
| role_definition_name | `🛡️ Reader` |

</details>
