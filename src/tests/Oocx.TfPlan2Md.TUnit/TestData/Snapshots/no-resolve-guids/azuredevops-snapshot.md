# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 2 | 1 azuredevops_project<br/>1 azuredevops_variable_group |
| ♻️ Replace | 1 | 1 azuredevops_variable_group |
| **Total** | **3** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_project <b><code>main</code></b> — <code>🆔 tfplan2md</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Project for tfplan2md tool` |
| name | `🆔 tfplan2md` |
| version_control | `Git` |
| visibility | `private` |
| work_item_template | `Agile` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_variable_group <b><code>create_basic</code></b> — <code>🆔 basic-vars</code></summary>
<br>

**Variable Group:** <code>basic-vars</code>

**Description:** <code>Basic variable group for testing</code>

| Attribute | Value |
| ----------- | ------- |
| allow_access | `✅ true` |
| project_id | `project-id-123` |

#### Variables — `azuredevops_variable_group.create_basic`

| Name | Value | Enabled | Content Type | Expires |
| ---- | ----- | ------- | ------------ | ------- |
| `API_KEY` | `(sensitive / hidden)` | - | - | - |
| `ENV` | `Development` | - | - | - |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ azuredevops_variable_group <b><code>update_mixed</code></b> — <code>🆔 mixed-vars</code></summary>
<br>

**Variable Group:** <code>mixed-vars</code>

**Description:** <code>Variable group with mixed changes</code>

#### Variables — `azuredevops_variable_group.update_mixed`

| Change | Name | Value | Enabled | Content Type | Expires |
| ------ | ---- | ----- | ------- | ------------ | ------- |
| ➕ | `NEW_VAR` | `newly-added` | - | - | - |
| 🔄 | `APP_VERSION` | <code>1.0.0</code> | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- <span style="background-color: #ffc0c0; color: #24292e;">false</span></span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">-</span></span></code> | - | - |
| ❌ | `OLD_VAR` | `to-be-removed` | `true` | - | - |

</details>
