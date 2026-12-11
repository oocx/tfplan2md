# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 1 | 1 azuread_group_member |
| 🔄 Change | 1 | 1 azuread_group |
| ❌ Destroy | 1 | 1 azuread_group_member |
| **Total** | **3** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>🔄 azuread_group <b><code>platform_team</code></b> — <code>👥 Platform Team</code> | <code>3 👤 0 👥 0 💻 1 ❓</code> | ➕ 2 members | ❌ 1 members</summary>
<br>

#### Members — `azuread_group.platform_team`

⚠️ **Warning:** This resource has children managed both inline and as separate resources. This configuration will cause conflicts.

| Change | Member | Terraform Resource |
| -------- | -------- | -------------------- |
| ➕ | `user-002` | `members attribute` |
| ➕ | `user-003` | `azuread_group_member.member_create` |
| ❌ | `user-004` | `azuread_group_member.member_delete` |

</details>
