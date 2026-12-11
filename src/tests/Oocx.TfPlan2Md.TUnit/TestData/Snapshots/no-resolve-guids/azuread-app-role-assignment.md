# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 2 | 2 azuread_app_role_assignment |
| **Total** | **2** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_app_role_assignment <b><code>graph_user_read_all</code></b> — <code>👤 aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee</code> → <code>🛡️ User.Read.All</code> → <code>🎯 11111111-2222-3333-4444-555555555555</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| app_role_id | `🛡️ User.Read.All (df021288-bdef-4463-88db-98f22de89214)` |
| principal_object_id | `👤 aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee` |
| resource_object_id | `🎯 11111111-2222-3333-4444-555555555555` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_app_role_assignment <b><code>unknown_role</code></b> — <code>👤 My Service Principal</code> (<code>bbbbbbbb-cccc-dddd-eeee-ffffffffffff</code>) → <code>🛡️ 99999999-9999-9999-9999-999999999999</code> → <code>🎯 Microsoft Graph</code> (<code>22222222-3333-4444-5555-666666666666</code>)</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| app_role_id | `🛡️ 99999999-9999-9999-9999-999999999999` |
| principal_display_name | `My Service Principal` |
| principal_object_id | `👤 bbbbbbbb-cccc-dddd-eeee-ffffffffffff` |
| resource_display_name | `Microsoft Graph` |
| resource_object_id | `🎯 22222222-3333-4444-5555-666666666666` |

</details>
