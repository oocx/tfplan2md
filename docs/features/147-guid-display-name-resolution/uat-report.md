# UAT Report: 147 GUID display name resolution

## Round 2 (summary-line rework)

Status: PRs created and left open. Awaiting the Maintainer's decision (not recorded here).

### UAT pull requests

- GitHub: https://github.com/oocx/tfplan2md-uat/pull/139
- Azure DevOps: https://dev.azure.com/oocx/test/_git/test/pullrequest/124

Artifacts passed the freshness check (last src change ec3bfdc). The round 1 PRs (GitHub #138, Azure DevOps #123) had no Maintainer comments, were closed/abandoned with `--cleanup-last`, and their branches were deleted.

### What was posted

| Comment | GitHub | Azure DevOps |
| --- | --- | --- |
| Feature test: `uat-plan.md` with the rework test instructions | 31368 chars | 31367 chars |
| Regression: comprehensive demo | `comprehensive-demo-simple-diff.md`, 31853 chars | `comprehensive-demo.md`, 34998 chars |

### Verified in the posted comments

- Each report is contained untruncated (ends with the source's last lines).
- `<details>`/`</details>` counts match the source files (59/59 plan, 46/46 demo) on both platforms.
- `Identifiers (` legends: 8 in each demo as in the source; 25 in the feature comment (24 in `uat-plan.md` plus one in the instructions text).
- Summary lines that still show an ID, all documented exceptions:
  - `azuread_app_role_assignment.unmapped_target`: `Partner API` comes from the resource's own `resource_display_name`.
  - `azurerm_role_assignment.same_name`: two users named John Smith (same-name collision).
  - `msgraph_update_resource.cross_tenant_partner["northwind"]`: tenant has no mapping, so the raw ID is shown.
  - `azurerm_subscription.demo` (comprehensive demo): the resource's own ID.
- No other summary line shows a resolved name followed by an ID.

### For the Maintainer

Rendering on each platform is for the Maintainer to judge. Decision: pending.

### Defects

None found while posting.

## Round 1

Rejected by the Maintainer with a change request (summary lines: names only, correct icons). PRs GitHub #138 and Azure DevOps #123 (build cca181a0) were closed.
