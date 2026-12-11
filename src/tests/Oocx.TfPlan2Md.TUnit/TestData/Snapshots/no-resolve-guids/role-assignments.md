# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 5 | 5 azurerm_role_assignment |
| 🔄 Change | 1 | 1 azurerm_role_assignment |
| ♻️ Replace | 1 | 1 azurerm_role_assignment |
| ❌ Destroy | 1 | 1 azurerm_role_assignment |
| **Total** | **8** | |

## Resource Changes

### 📦 Module: `module.security`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>create_no_description</code></b> — <code>👤 11111111-1111-1111-1111-111111111111</code> → <code>🛡️ Reader</code> on <code>📁 rg-tfplan2md-demo</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-tfplan2md-demo` in subscription `🔑 sub-one` |
| role_definition_id | `🛡️ Reader` (`acdd72a7-3385-48ef-bd42-f606fba81ae7`) |
| principal_id | `👤 11111111-1111-1111-1111-111111111111 (User)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `👤 User` |
| name | `🆔 ra-create` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>create_with_description</code></b> — <code>👥 22222222-2222-2222-2222-222222222222</code> → <code>🛡️ Storage Blob Data Reader</code> on Storage Account <code>sttfplan2mdlogs-with-extended-name-1234567890</code></summary>
<br>

Allow DevOps team to read logs from the storage account

| Attribute | Value |
| ----------- | ------- |
| scope | Storage Account `🆔 sttfplan2mdlogs-with-extended-name-1234567890` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 sub-one` |
| role_definition_id | `🛡️ Storage Blob Data Reader` (`2a2b9908-6ea1-4ae2-8e65-a410df84e7d1`) |
| principal_id | `👥 22222222-2222-2222-2222-222222222222 (Group)` [`22222222-2222-2222-2222-222222222222`] |
| principal_type | `👥 Group` |
| name | `🆔 ra-storage-reader` |
| description | `Allow DevOps team to read logs from the storage account` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_role_assignment <b><code>update_assignment</code></b> — <code>👥 33333333-3333-3333-3333-333333333333</code> → <code>🛡️ Storage Blob Data Contributor</code> on Storage Account <code>sttfplan2mddata</code></summary>
<br>

Upgraded permissions for security auditing

| Attribute | Before | After |
| ----------- | -------- | ------- |
| scope | Storage Account `🆔 sttfplan2mdlogs` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 sub-one` | Storage Account `🆔 sttfplan2mddata` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 sub-one` |
| role_definition_id | `🛡️ Storage Blob Data Reader` (`2a2b9908-6ea1-4ae2-8e65-a410df84e7d1`) | `🛡️ Storage Blob Data Contributor` (`ba92f5b4-2d11-453d-a403-e96b0029c9fe`) |
| principal_id | `👥 22222222-2222-2222-2222-222222222222 (Group)` [`22222222-2222-2222-2222-222222222222`] | `👥 33333333-3333-3333-3333-333333333333 (Group)` [`33333333-3333-3333-3333-333333333333`] |
| description | `Allow team to read storage data` | `Upgraded permissions for security auditing` |
| skip_service_principal_aad_check | `❌ false` | `✅ true` |

**Condition:** added

<details>
<summary>Raw condition</summary>

```
request.clientip != '10.0.0.0/24'
```

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ azurerm_role_assignment <b><code>replace_assignment</code></b> — recreate as <code>👥 33333333-3333-3333-3333-333333333333</code> → <code>🛡️ Custom Contributor Long Name 1234567890</code> on <code>📁 rg-production</code></summary>
<br>

Updated role assignment with new permissions

| Attribute | Before | After |
| ----------- | -------- | ------- |
| role_definition_id | `🛡️ Reader` (`acdd72a7-3385-48ef-bd42-f606fba81ae7`) | `🛡️ Custom Contributor Long Name 1234567890` |
| principal_id | `👥 22222222-2222-2222-2222-222222222222 (Group)` [`22222222-2222-2222-2222-222222222222`] | `👥 33333333-3333-3333-3333-333333333333 (Group)` [`33333333-3333-3333-3333-333333333333`] |
| description | `Read-only access for DevOps` | `Updated role assignment with new permissions` |
| role_definition_name | - | `🛡️ Custom Contributor Long Name 1234567890` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ azurerm_role_assignment <b><code>delete_assignment</code></b> — remove <code>🛡️ Contributor</code> on <code>📁 rg-legacy</code> from <code>👤 33333333-3333-3333-3333-333333333333</code></summary>
<br>

Legacy access

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-legacy` in subscription `🔑 sub-three` |
| role_definition_id | `🛡️ Contributor` (`b24988ac-6180-42a0-ab88-20f7382dd24c`) |
| principal_id | `👤 33333333-3333-3333-3333-333333333333 (User)` [`33333333-3333-3333-3333-333333333333`] |
| principal_type | `👤 User` |
| description | `Legacy access` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>unmapped_principal</code></b> — <code>💻 99999999-9999-9999-9999-999999999999</code> → <code>🛡️ Extremely Verbose Custom Role Name For Long Output Validation 1234567890</code> on <code>📁 rg-long-names-example</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-long-names-example` in subscription `🔑 sub-four` |
| principal_id | `💻 99999999-9999-9999-9999-999999999999 (Service Principal)` [`99999999-9999-9999-9999-999999999999`] |
| principal_type | `💻 ServicePrincipal` |
| name | `🆔 unmapped` |
| role_definition_name | `🛡️ Extremely Verbose Custom Role Name For Long Output Validation 1234567890` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>subscription_scope_mapped</code></b> — <code>👤 11111111-1111-1111-1111-111111111111</code> → <code>🛡️ Contributor</code> on subscription <code>🔑 Production</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | subscription `🔑 Production (sub-123)` |
| role_definition_id | `🛡️ Contributor` (`b24988ac-6180-42a0-ab88-20f7382dd24c`) |
| principal_id | `👤 11111111-1111-1111-1111-111111111111 (User)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `👤 User` |
| name | `🆔 ra-sub-mapped` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>subscription_scope_unmapped</code></b> — <code>👥 22222222-2222-2222-2222-222222222222</code> → <code>🛡️ Reader</code> on subscription <code>🔑 sub-unmapped-id</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | subscription `🔑 sub-unmapped-id` |
| role_definition_id | `🛡️ Reader` (`acdd72a7-3385-48ef-bd42-f606fba81ae7`) |
| principal_id | `👥 22222222-2222-2222-2222-222222222222 (Group)` [`22222222-2222-2222-2222-222222222222`] |
| principal_type | `👥 Group` |
| name | `🆔 ra-sub-unmapped` |

</details>
