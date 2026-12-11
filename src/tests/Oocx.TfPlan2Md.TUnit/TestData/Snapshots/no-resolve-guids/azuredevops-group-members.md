# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 2 | 2 azuredevops_group_membership |
| 🔄 Change | 1 | 1 azuredevops_group |
| **Total** | **3** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azuredevops_group <b><code>release_managers</code></b> — <code>Release Managers</code> | ➕ 2 members</summary>
<br>

_No attribute changes._

#### Members — `azuredevops_group.release_managers`

| Change | Member | Terraform Resource |
| -------- | -------- | -------------------- |
| ➕ | `👤 Alice Smith (aadgp.Uy0.AliceUser)` | `azuredevops_group_membership.release_managers_membership_alice` |
| ➕ | `👤 Bob Johnson (aadgp.Uy0.BobUser)` | `azuredevops_group_membership.release_managers_membership_bob` |

</details>
