# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 4 | 1 azurerm_key_vault<br/>1 azurerm_resource_group<br/>1 azurerm_role_assignment<br/>1 azurerm_virtual_network |
| **Total** | **4** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_key_vault <b><code>main</code></b></summary>
<br>

_No attribute changes._

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_virtual_network <b><code>prod</code></b></summary>
<br>

_No attribute changes._

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_resource_group <b><code>network</code></b></summary>
<br>

_No attribute changes._

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>main</code></b></summary>
<br>

_No attribute changes._

</details>

## 📤 Outputs

| Change | Name | Description | Sensitive | Value |
| ------ | ---- | ----------- | --------- | ----- |
| ➕ | `keyvault_id` | The ID of the key vault resource | No | Key Vault `🆔 kv-prod-001` in resource group `📁 rg-security` of subscription `🔑 d1828a48-1111-2222-3333-123456789abc` |
| ➕ | `principal_id` | Service principal object ID | No | `💻 Terraform Deploy SP (12345678-1234-1234-1234-123456789012)` |
| ➕ | `resource_group_id` | Network resource group ID | No | `📁 rg-network` in subscription `🔑 d1828a48-1111-2222-3333-123456789abc` |
| ➕ | `role_definition_id` | Role definition resource ID | No | `🛡️ Reader (acdd72a7-3385-48ef-bd42-f606fba81ae7)` |
| ➕ | `subscription_id` | The Azure subscription ID | No | `🔑 d1828a48-1111-2222-3333-123456789abc` |
| ➕ | `user_principal_id` | User principal object ID | No | `👤 Jane Admin (aabbccdd-1234-5678-9012-aabbccddeeff)` |
| ➕ | `vnet_id` | ID of the production virtual network | No | Virtual Network `🆔 vnet-prod` in resource group `📁 rg-network` of subscription `🔑 d1828a48-1111-2222-3333-123456789abc` |
