# UAT Report: 168 Issue 674 Review Fixes

## Pull Requests

- GitHub: https://github.com/oocx/tfplan2md-uat/pull/137
- Azure DevOps: https://dev.azure.com/oocx/test/_git/test/pullrequest/122
- PR overviews: https://github.com/oocx/tfplan2md-uat/pulls and https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine

## What was tested

Each PR carries two comments: the work-item artifact (`uat-plan.md`) and the comprehensive demo (regression check).

- msgraph_resource / msgraph_update_resource summaries show the resolved `body.displayName`, not `url`.
- Report title `example-repo/terraform (__default)` keeps its underscores (escaped once).
- Whole-object `relevant_attributes` render as the bare address in Forced replacement and Depends on blocks.
- GUID rows, details/summary blocks and tables render correctly.

## Maintainer decision

Pending. UAT passes only when the Maintainer approves it on the PRs.

## Defects

None reported yet.
