# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 4 | 4 azuredevops_build_definition |
| 🔄 Change | 1 | 1 azuredevops_build_definition |
| ❌ Destroy | 1 | 1 azuredevops_build_definition |
| **Total** | **6** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_build_definition <b><code>create_basic</code></b> — <code>🆔 My Pipeline</code></summary>
<br>

**Build Definition:** <code>My Pipeline</code>
**Path:** <code>\\Pipelines\\CI</code>
**Agent Pool:** <code>Default</code>
**Queue Status:** <code>enabled</code>

#### Variables — `azuredevops_build_definition.create_basic`

| Name | Value | Secret | Allow Override |
| ---- | ----- | ------ | -------------- |
| `🆔 BUILD_CONFIGURATION` | `Release` | `❌ false` | `✅ true` |
| `🆔 BUILD_PLATFORM` | `Any CPU` | `❌ false` | `❌ false` |

#### CI Triggers — `azuredevops_build_definition.create_basic`

| Use YAML | Override Branch Filters |
| -------- | ----------------------- |
| `✅ true` | `main`, `develop` |

#### Repository — `azuredevops_build_definition.create_basic`

| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection |
| ---- | ------- | ------ | --------- | ------------- | ------------------ |
| `TfsGit` | `🗃️ 12345678-1234-1234-1234-123456789012` | `⎇ refs/heads/main` | `azure-pipelines.yml` | `✅ true` | - |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_build_definition <b><code>create_with_secrets</code></b> — <code>🆔 Secure Pipeline</code></summary>
<br>

**Build Definition:** <code>Secure Pipeline</code>
**Path:** <code>\\</code>
**Agent Pool:** <code>Azure Pipelines</code>

#### Variables — `azuredevops_build_definition.create_with_secrets`

| Name | Value | Secret | Allow Override |
| ---- | ----- | ------ | -------------- |
| `(sensitive)` | `(sensitive / hidden)` | `(sensitive)` | `(sensitive)` |
| `(sensitive)` | `(sensitive / hidden)` | `(sensitive)` | `(sensitive)` |
| `🆔 ENV` | `production` | `❌ false` | `✅ true` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azuredevops_build_definition <b><code>update_variables</code></b> — <code>🆔 Updated Pipeline</code> | 13 🔧 ci_trigger[0].override, ci_trigger[0].use_yaml, repository[0].branch_name, +10 more</summary>
<br>

**Build Definition:** <code>Updated Pipeline</code>
**Path:** <code>\\CI</code>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| ci_trigger[0].override | - | ➕ `main` |
| ci_trigger[0].use_yaml | - | `✅ true` |
| repository[0].branch_name | - | `refs/heads/main` |
| repository[0].github_enterprise_url | - | - |
| repository[0].repo_id | - | `87654321-4321-4321-4321-210987654321` |
| repository[0].repo_type | - | `TfsGit` |
| repository[0].report_build_status | - | `✅ true` |
| repository[0].service_connection_id | - | - |
| repository[0].yml_path | - | `pipelines/ci.yml` |

#### Variables — `azuredevops_build_definition.update_variables`

| Change | Name | Value | Secret | Allow Override |
| ------ | ---- | ----- | ------ | -------------- |
| ➕ | `🆔 NEW_VAR` | `new-value` | `❌ false` | `❌ false` |
| 🔄 | `🆔 CONFIG` | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- <span style="background-color: #ffc0c0; color: #24292e;">d</span>e<span style="background-color: #ffc0c0; color: #24292e;">bug</span></span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">releas</span>e</span></code> | `❌ false` | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- <span style="background-color: #ffc0c0; color: #24292e;">tru</span>e</span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">fals</span>e</span></code> |
| 🔄 | `🆔 ENV` | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- d<span style="background-color: #ffc0c0; color: #24292e;">ev</span></span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">pro</span>d</span></code> | `❌ false` | `✅ true` |
| ❌ | `🆔 OLD_VAR` | `old-value` | `❌ false` | `❌ false` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ azuredevops_build_definition <b><code>delete_basic</code></b> — <code>🆔 Deleted Pipeline</code></summary>
<br>

**Build Definition:** <code>Deleted Pipeline</code>
**Path:** <code>\\Archived</code>

#### Variables (being deleted) — `azuredevops_build_definition.delete_basic`

| Name | Value | Secret | Allow Override |
| ---- | ----- | ------ | -------------- |
| `🆔 LEGACY_VAR` | `legacy-value` | `❌ false` | `✅ true` |
| `🆔 SECRET_TOKEN` | `(sensitive / hidden)` | `✅ true` | `❌ false` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_build_definition <b><code>with_all_triggers</code></b> — <code>🆔 Full Featured Pipeline</code></summary>
<br>

**Build Definition:** <code>Full Featured Pipeline</code>
**Path:** <code>\\Advanced</code>
**Agent Pool:** <code>Azure Pipelines</code>

#### CI Triggers — `azuredevops_build_definition.with_all_triggers`

| Use YAML | Override Branch Filters |
| -------- | ----------------------- |
| `❌ false` | `main`, `release/*`, `feature/*` |

#### Pull Request Triggers — `azuredevops_build_definition.with_all_triggers`

| Use YAML | Override Branch Filters | Forks Enabled | Forks Comment Requirement |
| -------- | ----------------------- | ------------- | ------------------------- |
| `❌ false` | `main` | `✅ true` | `CommunityMembers`<br>`share_secrets: false` |

#### Schedules — `azuredevops_build_definition.with_all_triggers`

| Branch Filters | Days | Only With Changes | Start Time | Time Zone |
| -------------- | ---- | ----------------- | ---------- | --------- |
| `main`, `develop` | `Mon`, `Wed`, `Fri` | `✅ true` | `09:30` | `(UTC) Coordinated Universal Time` |

#### Repository — `azuredevops_build_definition.with_all_triggers`

| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection |
| ---- | ------- | ------ | --------- | ------------- | ------------------ |
| `GitHub` | `🗃️ myorg/myrepo` | `⎇ refs/heads/main` | `.github/workflows/ci.yml` | `✅ true` | `aaaaaaaa-1111-1111-1111-111111111111` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azuredevops_build_definition <b><code>empty_nested_blocks</code></b> — <code>🆔 Minimal Pipeline</code></summary>
<br>

**Build Definition:** <code>Minimal Pipeline</code>
**Path:** <code>\\</code>

#### Variables — `azuredevops_build_definition.empty_nested_blocks`

| Name | Value | Secret | Allow Override |
| ---- | ----- | ------ | -------------- |
| `🆔 SINGLE_VAR` | `value` | `❌ false` | `✅ true` |

</details>
