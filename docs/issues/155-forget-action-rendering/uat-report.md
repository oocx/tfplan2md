# UAT Report: Issue 155 — Forget Action Rendering

## Status

**Pending Maintainer Review** — Both UAT PRs have been created and left open for Maintainer visual inspection at the UAT gate.

## PR Overview Links

- GitHub: <https://github.com/oocx/tfplan2md-uat/pulls>
- Azure DevOps: <https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine>

## UAT PRs

| Platform | PR | Branch | Comments Posted | Status |
|---|---|---|---|---|
| GitHub | [#129](https://github.com/oocx/tfplan2md-uat/pull/129) | `uat/fix-155-forget-action-rendering-uat-20261201181835` | 2 (feature report + comprehensive demo regression) | Open (awaiting Maintainer decision) |
| Azure DevOps | [#114](https://dev.azure.com/oocx/test/_git/test/pullrequest/114) | `uat/fix-155-forget-action-rendering-uat-20261201182035` | 2 (feature report + comprehensive demo regression) | Active (awaiting Maintainer decision) |

## What Was Tested

### Feature Report (`docs/issues/155-forget-action-rendering/uat-plan.md`)

Artifact freshness verified at commit `de67c1c` (no `src/` changes since generation; current branch is rebased on `origin/main` with 0 commits behind). Confirmed the report exercises all changed code paths from `analysis.md`:

- **Summary table**: Separate `⏏️ Forget` row (`11` resources) distinct from `❌ Destroy` (`1` `azurerm_resource_group`), `➕ Add` (`1`), `♻️ Replace` (`1`), and `Total` (`14`).
- **Issue #673 reproduction (`terraform_data.example`)**: `<summary>` shows `⏏️ terraform_data example — *Removed from state*`, callout `> ⏏️ This resource will no longer be managed by Terraform, but will not be destroyed.`, and a two-column `| Attribute | Value |` prior-state table.
- **Compound replacement (`terraform_data.replaced_with_forget`)**: `["forget", "create"]` remains `♻️ Replace` with a three-column `| Attribute | Before | After |` diff.
- **Generic/AzureRM state removal (`azurerm_storage_account.keep`)**: `*Removed from state*` summary marker, callout, prior-state attribute table, and `🏷️ Tags:` preserved from `before`.
- **Parent-child merging (`azurerm_virtual_network.keep`, `azurerm_network_security_group.keep`)**: `*Removed from state*` summary with `⏏️ 2 subnets` / `⏏️ 1 security rules` counts and `⏏️` change icons in child tables.
- **AzureRM custom renderers (`azurerm_role_assignment.keep`, `azurerm_firewall_network_rule_collection.keep`, `module.firewall_app` `azurerm_firewall_application_rule_collection.keep`)**: `forget` action wording / `*Removed from state*`, callout, prior-state values, and `#### Rules (removed from state)` headings.
- **AzApi renderers (`azapi_resource.keep`, `module.azapi_updates` `azapi_update_resource.keep`)**: `*Removed from state*`, callout, prior-state attribute table, and `#### Body (removed from state)` (plus `#### Output Values` and tags for `azapi_resource.keep`).
- **AzureDevOps renderers (`azuredevops_variable_group.keep`, `module.azdo_pipelines` `azuredevops_build_definition.keep`)**: `*Removed from state*`, callout, and `(removed from state)` suffixes on `Variables`, `CI Triggers`, `Pull Request Triggers`, `Schedules`, `Repository`, and `Jobs` headings.

### Regression Check

- **GitHub**: `artifacts/comprehensive-demo-simple-diff.md` (commit `de67c1c`) posted as comment 2 on PR #129.
- **Azure DevOps**: `artifacts/comprehensive-demo.md` (commit `de67c1c`) posted as thread 2 on PR #114.

## Maintainer Decision

_Pending Maintainer visual review._

## Defects Found

_None reported yet (awaiting Maintainer review)._

## Tooling & Operational Notes

- `uat-repos/github` and `uat-repos/azdo` submodule gitlinks are not tracked in `HEAD` (only `.gitmodules`), so `scripts/uat-run.sh` could not initialize them via `git submodule update --init`. Shallow clones were created under `.tmp/uat-repos/github` (using `--branch main`, as remote `HEAD` on `oocx/tfplan2md-uat` pointed to an old UAT branch) and `.tmp/uat-repos/azdo`, passed via `UAT_GITHUB_SUBMODULE_PATH` and `AZDO_SUBMODULE_PATH`.
- `gh`, `az`, and `jq` are installed under `/home/linuxbrew/.linuxbrew/bin`, which is absent from the default non-login shell `PATH` and had to be prepended.
- `scripts/uat-azdo.sh` requires `AZURE_DEVOPS_EXT_PAT` even with an active `az` login; supplied a short-lived Entra access token (`az account get-access-token --resource 499b84ac-1321-427f-aa17-267ca6975798`) for AzDO CLI calls, while `git push` used the configured global `git-credential-manager.exe` (note: `scripts/azdo-credential-helper.sh` failed push authentication with `Authentication failed`).
- Because GitHub PR #129 was created on the first run before the AzDO push failed, AzDO PR #114 was created on a second `--platform azdo` run with a different UAT branch timestamp. Cleanup state files are saved at `.tmp/uat-run/github-run.json` and `.tmp/uat-run/azdo-run.json` (and `.tmp/uat-run/last-run.json` points to both PRs #129 and #114, though its `uat_branch` only covers AzDO's branch; run `--cleanup-last --state-file .tmp/uat-run/github-run.json` and `--cleanup-last --state-file .tmp/uat-run/azdo-run.json` during Release Manager cleanup to delete both remote UAT branches).
