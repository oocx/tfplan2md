# UAT Report: 170 Reduce Binary Size

## Pull requests

- GitHub: https://github.com/oocx/tfplan2md-uat/pull/141
- Azure DevOps: https://dev.azure.com/oocx/test/_git/test/pullrequest/126
- Overview: https://github.com/oocx/tfplan2md-uat/pulls and https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine

## What was tested

1. Output-only plan (`uat-plan.md`, no `resource_changes`): summary "No changes", `Outputs` table with five rows (create, update, object update with nested change, delete, sensitive create), sensitive value hidden. Version 1.54.1 failed on this file with `Unexpected error`.
2. Comprehensive demo (regression comment on both PRs): icons in Azure and Azure DevOps rows now pass through the new pattern matcher.

## Maintainer decision

Pending.

## Defects

None reported yet.
