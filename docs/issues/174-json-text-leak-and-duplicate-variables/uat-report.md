# UAT Report: item 174 (JSON text leak and repeated variable names)

## Pull requests

- GitHub: <https://github.com/oocx/tfplan2md-uat/pull/142>
- Azure DevOps: <https://dev.azure.com/oocx/test/_git/test/pullrequest/127>

Both were created with `scripts/uat-run.sh --create-only` and closed after the approval.

## What was posted

On each platform: the work-item report (`uat-plan.md`, generated from `bd170d0a`) and the
comprehensive demo as a regression check (`artifacts/comprehensive-demo-simple-diff.md` on
GitHub, `artifacts/comprehensive-demo.md` on Azure DevOps). All plan data is made up.

## What to check

1. AzApi resources (`body_text`, `text_to_object`, `mark_removed`, `output_text`,
   `update_text`, `role_condition`, drift section): unchanged secrets read `(sensitive)`.
   Values starting with `OPEN-174` are visible on purpose. No `SENTINEL-174` value and no
   GUID of the role condition appears.
2. Variable groups and build definitions with repeated variable names: one row per
   occurrence, paired in order, and the summary line matches the rows.
3. Tables and collapsible sections render without broken markup; the demo looks unchanged.

## Maintainer decision

Passed. The Maintainer's decision on 2026-12-23, verbatim: "UAT passed". Both pull requests were then closed.

## Defects

None recorded. The UAT Tester did not inspect the rendered pull requests.
