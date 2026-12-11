# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 5 | 1 azuread_group<br/>2 azuread_service_principal<br/>2 azuread_user |
| **Total** | **5** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_user <b><code>jane</code></b> — <code>👤 Jane Doe</code> (<code>🆔 jane.doe@example.com</code>) <code>📧 jane.doe@example.com</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| display_name | `👤 Jane Doe` |
| mail | `📧 jane.doe@example.com` |
| user_principal_name | `🆔 jane.doe@example.com` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_user <b><code>no_mail</code></b> — <code>👤 Alex Rivera</code> (<code>🆔 alex.rivera@example.com</code>)</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| display_name | `👤 Alex Rivera` |
| user_principal_name | `🆔 alex.rivera@example.com` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group <b><code>platform_team</code></b> — <code>👥 Platform Team</code> (<code>🆔 Platform Engineering</code>) - Core platform engineering team | <code>3 👤 2 👥 1 💻 1 ❓</code> | ➕ 7 members</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Core platform engineering team` |
| display_name | `Platform Team` |
| mail_nickname | `Platform Engineering` |

#### Members — `azuread_group.platform_team`

| Change | Member |
| -------- | -------- |
| ➕ | `user-001` |
| ➕ | `user-002` |
| ➕ | `user-003` |
| ➕ | `group-010` |
| ➕ | `group-011` |
| ➕ | `spn-100` |
| ➕ | `unknown-999` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_service_principal <b><code>terraform_spn</code></b> — <code>💻 terraform-spn</code> (<code>🆔 app-123-456</code>) Terraform automation service principal</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| application_id | `app-123-456` |
| description | `Terraform automation service principal` |
| display_name | `terraform-spn` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_service_principal <b><code>no_description</code></b> — <code>💻 automation-spn</code> (<code>🆔 app-789-000</code>)</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| application_id | `app-789-000` |
| display_name | `automation-spn` |

</details>
