# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 1 | 1 azuredevops_team |
| **Total** | **1** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_team <b><code>platform_team</code></b> — <code>🆔 Platform Engineering Team</code> | ➕ 3 members | ➕ 2 administrators</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Team responsible for platform infrastructure` |
| id | `team-123` |
| name | `🆔 Platform Engineering Team` |
| project_id | `project-001` |

#### Members — `azuredevops_team.platform_team`

| Change | Member |
| -------- | -------- |
| ➕ | `aadgp.Uy0.Member1` |
| ➕ | `aadgp.Uy0.Member2` |
| ➕ | `aadgp.Uy0.Member3` |

#### Administrators — `azuredevops_team.platform_team`

| Change | Administrator |
| -------- | -------- |
| ➕ | `aadgp.Uy0.Admin1` |
| ➕ | `aadgp.Uy0.Admin2` |

</details>
