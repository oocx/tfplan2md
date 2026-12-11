# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 4 | 1 azuredevops_group<br/>2 azuredevops_group_membership<br/>1 azuredevops_team |
| **Total** | **4** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_group_membership <b><code>readers</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group | `👥 Readers` |
| members | `👤 Build Service`<br>`👤 Deploy Service Principal`<br>`👥 Security Auditors` |

<br/>
<details>
<summary>Large values: group (1 line, 1 change), members (3 lines, 3 changes)</summary>

##### **group:** — `azuredevops_group_membership.readers`

```
👥 Readers (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)
```

##### **members:** — `azuredevops_group_membership.readers`

```text
👤 Build Service (aad.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)
👤 Deploy Service Principal (svc.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0yMjM0NTY3ODkw)
👥 Security Auditors (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC03Nzc3Nzc3Nzc3)
```

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_group_membership <b><code>mixed_readers</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group | `👥 Readers` |
| members | `👤 Build Service`<br>`👤 Deploy Service Principal`<br>`👥 Security Auditors`<br>`(see Large values)` |

<br/>
<details>
<summary>Large values: group (1 line, 1 change), members (4 lines, 4 changes)</summary>

##### **group:** — `azuredevops_group_membership.mixed_readers`

```
👥 Readers (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)
```

##### **members:** — `azuredevops_group_membership.mixed_readers`

```text
👤 Build Service (aad.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)
👤 Deploy Service Principal (svc.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0yMjM0NTY3ODkw)
👥 Security Auditors (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC03Nzc3Nzc3Nzc3)
aad.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC04ODg4ODg4ODg4
```

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_group <b><code>engineering</code></b> — <code>Engineering Leads</code> | ➕ 3 members</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Engineering leads with nested group and service principal memberships` |
| descriptor | `👥 Engineering Leads` |
| display_name | `Engineering Leads` |

#### Members — `azuredevops_group.engineering`

| Change | Member |
| -------- | -------- |
| ➕ | `👥 Security Auditors (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC03Nzc3Nzc3Nzc3)` |
| ➕ | `👤 Deploy Service Principal (svc.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0yMjM0NTY3ODkw)` |
| ➕ | `👤 Build Service (aad.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)` |

<br/>
<details>
<summary>Large values: descriptor (1 line, 1 change)</summary>

##### **descriptor:** — `azuredevops_group.engineering`

```
👥 Engineering Leads (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC05OTk5OTk5OTk5)
```

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_team <b><code>platform_team</code></b> — <code>🆔 Platform Team</code> | ➕ 2 members | ➕ 2 administrators</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Team with long mapped descriptors` |
| id | `team-long-descriptors` |
| name | `🆔 Platform Team` |
| project_id | `📋 Platform Engineering (00000000-0000-0000-0000-000000000001)` |

#### Members — `azuredevops_team.platform_team`

| Change | Member |
| -------- | -------- |
| ➕ | `👤 Deploy Service Principal (svc.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0yMjM0NTY3ODkw)` |
| ➕ | `👥 Readers (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)` |

#### Administrators — `azuredevops_team.platform_team`

| Change | Administrator |
| -------- | -------- |
| ➕ | `👥 Engineering Leads (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC05OTk5OTk5OTk5)` |
| ➕ | `👤 Build Service (aad.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTM4Mzg1ODYwMTUtMzIyMTk1OTc5OC0xMjM0NTY3ODkw)` |

</details>
