# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 2 | 1 azurerm_pim_eligible_role_assignment<br/>1 azurerm_private_dns_a_record |
| 🔄 Change | 1 | 1 azurerm_role_management_policy |
| **Total** | **3** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_private_dns_a_record <b><code>🆔 record1</code></b> — <code>record1.contoso.local</code> <code>🌐 10.0.0.4</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| name | `🆔 record1` |
| records | `🌐 10.0.0.4` |
| ttl | `3600` |
| zone_name | `contoso.local` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_pim_eligible_role_assignment <b><code>demo</code></b> — Assign <code>🛡️ Reader</code> to <code>👤 Jane Doe</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| principal_id | `👤 Jane Doe (00000000-0000-0000-0000-000000000001)` |
| principal_type | `👤 User` |
| role_definition_id | `🛡️ Reader (acdd72a7-3385-48ef-bd42-f606fba81ae7)` |
| scope | `📁 rg-app` in subscription `🔑 Production (sub-123)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_role_management_policy <b><code>demo</code></b> — <code>🛡️ Owner</code> in <code>🗂️ Tenant Contoso Corp (mg-root) root</code></summary>
<br>

_No attribute changes._

</details>
