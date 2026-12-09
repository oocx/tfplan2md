# UAT Report: 167 rendering fixes

## Cycle 2 (current): rendering fixes plus secret-leak scope D

Created after the Maintainer added scope D (D1-D8) and decisions 4 and 5 (see `analysis.md`)
following approval of cycle 1. Built from `f13bc69` (artifacts verified fresh).

### PRs

- GitHub: <https://github.com/oocx/tfplan2md-uat/pull/136>
- Azure DevOps: <https://dev.azure.com/oocx/test/_git/test/pullrequest/121>

Overview: <https://github.com/oocx/tfplan2md-uat/pulls> and
<https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine>

### What is tested (both platforms)

Each PR has two comments:

1. `uat-plan.md` (fix test): #715/#716/#706 rendering fixes (variable summaries name the changed
   variables, per-resource headings unique and scoped by address, H5/H6 headings) and scope D:
   sensitive values show `(sensitive)` in every provider view (cells, headers, summaries, tags,
   extras, typed booleans and numbers); changed sensitive values still show as changes; no raw
   secret or token marker leaks.
2. Comprehensive demo: regression check.

### Maintainer decision

Pending. PRs are left open; Release Manager cleans up after approval.

### Defects

None reported yet.

## Cycle 1 (superseded)

- GitHub: <https://github.com/oocx/tfplan2md-uat/pull/135> (closed)
- Azure DevOps: <https://dev.azure.com/oocx/test/_git/test/pullrequest/120> (abandoned)

Covered #715/#716/#706 only. Approved by the Maintainer; both PRs were already closed or
abandoned before cycle 2 started. Scope D was added afterwards, so cycle 2 re-tests everything.
