# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `2787fe09` · **Date:** 2026-12-20

## Summary

Reviewed the five commits in `2787fe09...HEAD` for delivery step 0 of feature 171. The incremental review can silently use the wrong range after a pre-release rebase. The local test filter also drops a provider model regression, and the browser probe can report network blocking without establishing that CSP blocked the request.

## Verification Results

Commit `7ac6658c` records 1,799 passing tests in 7.7 seconds for the filtered run and 3,705 passing tests in 53.9 seconds for `--all`. The decision log records local Chromium checks and successful uploads and previews of all five probe variants, including the 4 MiB body. The review scripts have stub-based assertions, with no recorded assertion count or coverage result. `git diff --check` passed. This read-only review did not rerun tests, browser checks, or markdownlint.

## Specification Compliance

Architecture §3.7 step 0 is the applicable delivery scope. The PR Artifacts probe is implemented by `pr-artifacts-probe.html`, `make-variants.py`, and `check-probe.cs`, with browser and upload observations in `decisions.md`. Its network checks have the evidence gap described above. Workflow §1.5 is implemented in both review launchers and `review-report.sh`. The capturing stubs in `test-review-tooling.sh` cover an ancestor base, explicit model selection, a custom report path, and an unrouted report-only REWORK. They do not cover a rebased base, a missing option value, or a failed report write. Workflow §1.2 is implemented by `test-2x.sh`, with recorded filtered and full run counts. No test asserts that the filtered run retains provider model coverage. The product requirements in §2 and the renderer acceptance tests belong to later delivery steps.

## What I Tried To Break

Confirmed `2787fe09` is an ancestor of the reviewed HEAD. Traced what both review scripts do with a rebased or invalid base, a missing flag value, and a report destination that cannot be written. Compared excluded test classes with their actual assertions. Checked UTF-8 byte padding, placement of the end marker, the scripts-disabled probe path, and how the probe distinguishes a CSP violation from a failed request.

## Issues Found

### Blockers

- **A rebase silently widens the incremental review range** — `scripts/code-review.sh:121`
  Both launchers accept any commit as `--base`. After the pre-release rebase required by `workflow.md:77`, the last reviewed SHA can still resolve while no longer being an ancestor of HEAD. The three-dot diff then starts from an older merge base and pulls already reviewed feature changes and intervening main changes into the next review. The report still names the supplied SHA as its base. Require an ancestor for incremental reviews, document how to identify the rebased equivalent, and cover a diverged base in the launcher tests. The default comparison against main can retain its merge-base behavior.

### Majors

- **The filtered run skips an existing provider model regression** — `scripts/test-2x.sh:59`
  Excluding all of `NsgMergedSecurityRuleRenderingTests` drops the builder-only test at `src/tests/Oocx.TfPlan2Md.TUnit/Providers/AzureRM/NsgMergedSecurityRuleRenderingTests.cs:81`. It checks that an unchanged NSG parent keeps the merged rules and that its separate rule does not also appear as a standalone resource. Keep that test in the default 2.x run by narrowing the exclusion to Markdown-rendering methods or moving the model assertions into a retained class.
- **The external-request probe can mistake a network failure for CSP blocking** — `docs/features/171-html-output/probe/pr-artifacts-probe.html:186`
  The image check marks any load error as PASS, and the fetch check does the same for any rejection. An offline browser or a failed response can therefore appear to confirm the policy. The manual check has a separate flaw at lines 94–95, where opaque white backgrounds cover the expected blocked labels even when the images fail to load. Use the existing `securitypolicyviolation` events to identify a CSP block for each request and give other failures their own result.
- **The new options can return the reserved REWORK status without a verdict** — `scripts/code-review.sh:56`
  An invalid `--base` exits through `die` with status 1 before a reviewer runs. An unwritable `--report` destination can also return 1 before the verdict is printed. The documented workflow treats 1 as a completed REWORK review. Both launchers also accept another flag as a value, so `--model --report-only` consumes the switch and takes the staged path. Reject missing values before running the reviewer and reserve status 1 for a reported REWORK verdict.

## Decision

`VERDICT: REWORK`
