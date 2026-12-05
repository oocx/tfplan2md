# UAT Report: 163 Complete Attribute Rendering

## Round 2: F2a rework (current)

**Date:** 2026-12-05
**Artifact Commit:** `c1ea9f4` (no source changes since build)
**Scope:** Limited to F2a at the Maintainer's request (see `design.md` "UAT Rework Scope"). The `uat-plan.md` covers 4 resources rendered with `uat-azdo-principals.json`.

### Pull requests

- **GitHub:** <https://github.com/oocx/tfplan2md-uat/pull/133>
- **Azure DevOps:** <https://dev.azure.com/oocx/test/_git/test/pullrequest/118>
- **Overview:** <https://github.com/oocx/tfplan2md-uat/pulls> and <https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine>

Both PRs are open, each with the F2a feature comment and the comprehensive demo regression comment. The round 1 PRs (GitHub #132, Azure DevOps #117) were closed/abandoned and their branches deleted via `scripts/uat-run.sh --cleanup-last` before creating these, since the cleanup state file tracks only one run.

### What to test

1. `module.azdo_mapped` `fully_mapped_members`: table shows only display values for `group` and `members`; `Large values` shows `DisplayName (descriptor)`.
2. `module.azdo` `mixed_long_descriptors`: mapped entries show display values; the unmapped long `aad.*` entry shows `(see Large values)`; `Large values` lists all entries.
3. `azuredevops_group` with long mapped `descriptor`: table shows display value only; `Large values` shows display value with descriptor.
4. The updated `azuredevops_group_membership` renders correctly.
5. Comprehensive demo regression comment renders cleanly on both platforms.

### Decision

Pending Maintainer.

### Defects

None reported yet.

---

## Round 1 (superseded by F2a rework; PRs #132 / #117 closed)

**Work Item:** `docs/features/163-complete-attribute-rendering/`
**Date:** 2026-12-05
**Artifact Commit:** `7108bcf` (no source changes since build)
**UAT Branch:** `uat/feature-163-complete-attribute-rendering-uat-20261205183608` (cleanup state saved in `.tmp/uat-run/last-run.json`)

## Pull requests

- **GitHub:** <https://github.com/oocx/tfplan2md-uat/pull/132>
- **Azure DevOps:** <https://dev.azure.com/oocx/test/_git/test/pullrequest/117>
- **Overview:** <https://github.com/oocx/tfplan2md-uat/pulls> and <https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine>

Both PRs are open. Each carries two comments:

1. Feature test (`docs/features/163-complete-attribute-rendering/uat-plan.md`, 10 resources across 7 modules per the `design.md` UAT plan) with resource-specific test instructions.
2. Comprehensive demo regression check (`artifacts/comprehensive-demo-simple-diff.md` on GitHub; `artifacts/comprehensive-demo.md` on Azure DevOps).

## What to test

1. **`module.rbac` (`azurerm_role_assignment.delegated_storage_admin`):** Confirm the ABAC v2.0 Condition table and `Raw condition` `<details>` render cleanly alongside `Large values` (`custom_audit_note`, `description`) and `delegated_managed_identity_resource_id` without duplicate descriptions or dropped attributes.
2. **`module.azdo*` (`azuredevops_group_membership`, `azuredevops_group`, `azuredevops_team`, `azuredevops_variable_group`):** Confirm >100-character `vssgp.*`, `aad.*`, and `svc.*` descriptors resolve via `--principal-mapping` (`👥`/`👤`) inline in attribute/member tables and inside `Large values` (with unmapped `aad.*` preserved in full), and confirm `azuredevops_variable_group` renders `project_id`, `allow_access`, and multi-line `DEPLOY_REGIONS` in `Large values`.
3. **`module.nsg_spoke` & `module.nsg_hub` (`azurerm_network_security_group`):** Confirm all 7 `source_address_prefixes`, 4 `destination_address_prefixes` (CIDRs, service tags, `*`), `source_application_security_group_ids`, `tags` badges, and inline `-`/`+` update diffs render in full without truncation or layout breakage.
4. **`module.routing_partial` & `module.routing_unchanged` (`azurerm_route_table`):** Confirm partial update hides 8 unchanged routes cleanly, and the all-unchanged update (`tags.env` changed) preserves `#### Routes` followed by `_5 routes unchanged._`. (Verified locally with `--show-unchanged-values`: `rt-hub-unchanged` reveals all 5 `⏺️` route rows `hub-01`–`hub-05`.)
5. **`module.azapi` (`azapi_resource.container_app`):** Confirm top-level `response_export_values`, `schema_validation_enabled`, `tags` badges, and `Body` (`environmentId` resource ID formatting, multi-line `ingressBanner`) all render cleanly.
6. **Regression check:** Confirm the comprehensive demo comment renders cleanly on both platforms.

## Decision

Pending Maintainer.

## Defects

None reported yet.
