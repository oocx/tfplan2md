# UAT Report: 167 rendering fixes

## PRs

- GitHub: https://github.com/oocx/tfplan2md-uat/pull/135
- Azure DevOps: https://dev.azure.com/oocx/test/_git/test/pullrequest/120

Overview: https://github.com/oocx/tfplan2md-uat/pulls and https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine

## What is tested (both platforms)

Each PR has two comments:

1. `uat-plan.md` (fix test): AzDO build definition and variable group summaries name the
   actually changed variables (no index-shifted `variable[N].name` summaries); per-resource
   headings are scoped by resource address (unique, MD024-clean); H5/H6 resource headings and
   module prefixes render correctly; no truncation or crash.
2. Comprehensive demo: regression check.

## Maintainer decision

Pending. PRs are left open; Release Manager cleans up after approval.

## Defects

None reported yet.
