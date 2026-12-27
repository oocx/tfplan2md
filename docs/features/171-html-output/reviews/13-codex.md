# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `d9d05c6e^` · **Date:** 2026-12-22

## Summary

Reviewed d9d05c6e^...HEAD for feature 171. The HTML changes preserve visible text and resolve internal targets across all 18 changed snapshots. The release helper can publish staged changes outside the validated commit, the demo predates the renderer optimization, and the changed-only browser test no longer verifies that changed generic attributes stay visible.

## Verification Results

The parity handoff records 4,073 of 4,075 tests passing, with two Chromium failures. The browser classes passed separately, 63 of 63. It also records clean formatting and 585 reports passing HTML validation. The later optimization commit reports a 3,810,619-byte report for the 1,000-resource fixture and comparisons of 140 reports at two widths. Those records do not establish a passing full suite after the browser and renderer changes. Docker, CoverageEnforcer, and the final packed NativeAOT size were unverified in the available evidence. The read-only review did not run tests, lint, or UAT. git diff --check passed.

## Specification Compliance

R1–R2 and CLI §2.3 map to CliParser, CompositionRoot, and ProgramEntry.Outputs. OutputJobTests and HtmlOutputProgramTests cover default and explicit formats, file and stdout destinations, rejected combinations, Markdown compatibility, and writing both files before exit 10. R3 and §2.4 map to the shared formatter, resource and section views, and provider tables. HtmlValueFormattingTests cover plan-resolved principals and summary-line name collisions. HtmlSnapshotTests, HtmlAttributeCompletenessTests, and HtmlOutputsAndDriftTests cover provider and section parity. R4–R7 map to HtmlWriter, embedded assets, HtmlValues, and the CSS and script split. HtmlReportInvariantTests, ReportingBoundaryTests, and the browser tests cover offline output, internal targets, masking, and no-script behavior. R8 maps to the compact row, cell, and ID markup and both HtmlOutputSizeTests budgets. The pre-release demo is stale. R9 has existing Markdown snapshots and dual-output compatibility tests. This range changes no Markdown snapshots, and both HTML snapshot commits document their intent with SNAPSHOT_UPDATE_OK. R10 adds no runtime NuGet dependency in this range. The final measured packed-size delta and corresponding limit remain unverified. R11–R12 and §2.5 map to the HTML and CSS components and Chromium tests for layout, contrast, controls, and popovers. The no-script test lacks a proving assertion for changed generic rows, and the known-after-apply tests do not exercise a named chip following an unnamed chip for the same reference. The pre-release workflow and mixed-format snapshot regeneration implement their documented paths, but no behavioral tests cover the release and regeneration failure cases reported here.

## What I Tried To Break

Compared visible text and checked for duplicate IDs and dangling fragment, popover, and dialog targets in all 18 changed HTML snapshots. Traced masking and formatter fallback for plan-resolved principals, same-name identities, and known-after-apply references. Checked empty, single-value, and multi-value table cells, and traced the no-script changed-only filter. Followed the release and snapshot scripts through an interleaved stable release, a rebased pre-release, a staged change canceled in the working tree, and a regeneration that produces Markdown files only. Compared the committed demo metadata and popover IDs with the current renderer.

## Issues Found

### Blockers

- **The pre-release helper can publish an unchecked staged change** — `scripts/prerelease-2x.sh:55`
  The clean-tree check compares the working tree with HEAD in one step. A staged edit canceled by an unstaged edit can leave that comparison clean while the index still differs from HEAD. The later git commit includes the entire index, so the tagged release can contain changes absent from the commit checked by PR Validation. Check staged and unstaged changes separately and limit the release commit to the project version file. Add a regression test for a staged edit whose working-tree contents match HEAD.

### Majors

- **A rebase discards the previous pre-release as a comparison point** — `.github/workflows/release.yml:126`
  The workflow requires rebasing onto main before each pre-release. Once a rebase rewrites the prior beta commit, git describe cannot reach its published tag and falls back to a stable tag. The release-note collector can then pick up 1.x work-item notes already included in the previous beta. Select the previous published pre-release in the same release series even when its tag is off the current ancestry, and add an interleaved-release regression case.
- **The committed demo predates the HTML optimization** — `artifacts/comprehensive-demo.html:1`
  The demo identifies d9d05c6 as its source and still contains the old address-derived popover IDs. Commit 36881a64 changed those IDs, the rule-cell markup, and the stylesheet. Regenerate the demo from the current renderer before using it for the pre-release preview.
- **The changed-only browser test can pass with every changed generic row hidden** — `src/tests/Oocx.TfPlan2Md.TUnit/HtmlGeneration/Browser/HtmlInteractivityTests.cs:158`
  AttributeRowView now emits data-change only for unchanged rows. The test still looks globally for tr[data-change=changed], which matches provider tables that retained the marker. It can pass even if the filter hides every changed row in the generic attribute table. Scope the test to a resource's generic table and assert that a specific changed row stays visible while an unchanged row disappears.
- **A failed HTML snapshot run can leave the tracked HTML snapshots deleted** — `scripts/update-test-snapshots.sh:131`
  The script deletes both formats up front. If tests generate Markdown snapshots but fail before producing any HTML snapshots, the total count passes and the HTML copy fails on the unmatched glob. With set -e, the script exits before restoring deleted tracked files or reporting the failing classes. Keep the source snapshots intact until generation succeeds, or restore them through a failure handler. Cover the one-format failure case.

## Decision

`VERDICT: REWORK`
