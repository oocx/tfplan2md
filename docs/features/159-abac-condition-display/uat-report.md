# UAT Report: 159 ABAC Condition Display

## Pull requests

- GitHub: https://github.com/oocx/tfplan2md-uat/pull/131
- Azure DevOps: https://dev.azure.com/oocx/test/_git/test/pullrequest/116
- Overview: https://github.com/oocx/tfplan2md-uat/pulls and https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine

Both PRs are open. Each carries two comments: the feature test (`uat-plan.md`, 13 resources per the design UAT plan) and the comprehensive demo regression check. Artifacts were built at 44ea5a2b, after the last `src/` change.

## What to test

Per-resource checks follow the design UAT plan. Privileged-role rule (W3: only Owner, User Access Administrator and RBAC Administrator count): verify through `escalation` (two High, one Medium, expanded) and `all_except_privileged` (no warnings, collapsed). Platform checks: bold label and verdict on one line, warning bullets as separate items, emoji and empty table cells, nested Raw condition details, raw diff (AzDO inline colours, GitHub `-`/`+` fence), warning resources expanded on load.

## Decision

Pending Maintainer.

## Defects

None reported yet.
