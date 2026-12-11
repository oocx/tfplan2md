# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 10 | 5 azuread_group_member<br/>2 azurerm_resource_group<br/>1 azurerm_subnet<br/>1 azurerm_virtual_network<br/>1 null_resource |
| 🔄 Change | 1 | 1 azurerm_storage_account |
| **Total** | **11** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group_member <b><code>all_unknown</code></b> — <code>(known after apply)</code> → <code>(known after apply)</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group_object_id | `(known after apply)` |
| id | `(known after apply)` |
| member_object_id | `(known after apply)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group_member <b><code>platform_admin_member</code></b> — <code>azuread_group.platform_engineers</code> → <code>azuread_user.admin</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group_object_id | `(known after apply: azuread_group.platform_engineers)` |
| id | `(known after apply)` |
| member_object_id | `(known after apply: azuread_user.admin)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group_member <b><code>user_groups["team-example - user@example.de"]</code></b> — <code>"team-example - user@example.de"</code> → <code>"team-example - user@example.de"</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group_object_id | `(known after apply: each.value.group_object_id)` |
| id | `(known after apply)` |
| member_object_id | `(known after apply: each.value.user_object_id)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group_member <b><code>platform_reader_member</code></b> — <code>azuread_group.platform_engineers</code> → <code>user-201</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group_object_id | `(known after apply: azuread_group.platform_engineers)` |
| id | `(known after apply)` |
| member_object_id | `user-201` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group_member <b><code>members[0]</code></b> — <code>azuread_group.admins[0]</code> → <code>(known after apply)</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group_object_id | `(known after apply: azuread_group.admins)` |
| id | `(known after apply)` |
| member_object_id | `(known after apply: var.users)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_resource_group <b><code>demo_with_id</code></b> — <code>🆔 rg-demo</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| id | `(known after apply)` |
| location | `🌍 eastus` |
| name | `🆔 rg-demo` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_resource_group <b><code>demo_without_id</code></b> — <code>🆔 rg-demo-no-id</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| location | `🌍 eastus` |
| name | `🆔 rg-demo-no-id` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_storage_account <b><code>data</code></b> — 2 🔧 account_replication_type, primary_access_key</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| account_replication_type | `LRS` | `GRS` |
| primary_access_key | `(sensitive)` | `🔒(known after apply)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ null_resource <b><code>app_config</code></b></summary>
<br>

_(all values known after apply)_

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_virtual_network <b><code>hub</code></b> — <code>🆔 hub-vnet</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| location | `🌍 eastus` |
| name | `🆔 hub-vnet` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_subnet <b><code>app</code></b> — <code>🆔 app-subnet</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| address_prefixes | `🌐 10.0.1.0/24` |
| name | `🆔 app-subnet` |
| virtual_network_name | `(known after apply)` |

</details>
