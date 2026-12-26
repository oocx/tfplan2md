# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `91e0cb54` · **Date:** 2026-12-26

## Summary

Reviewed `91e0cb54...c82ab1cd` against the approved HTML insights specification. The replacement-causes view can abort HTML rendering for a valid plan and can present an ambiguous reference as a proven cause. The review covers committed changes only.

## Verification Results

`test-speed.md` records 4,517 passing tests plus 20 Docker tests, 96.15% line coverage, and 89.40% branch coverage at `3971b4a6`. It also records byte-identical Markdown and HTML across 258 plans for the performance changes. The specification records a 4,192,933-byte step 2 report with 1,000 resources and 400 links. No full-suite, coverage, or ARM64 size result for the reviewed head was available. `git diff --check` passed. The review was read-only and no tests were run.

## Specification Compliance

Flags and defaults are implemented by `HtmlViewSwitches` and `HtmlViewOptions`. `HtmlViewOptionTests` covers both output modes, both flag forms, precedence, Markdown-only rejection, and help. `HtmlViewSwitchTests` covers isolated views, disabled markup, selected Markdown parity, and output growth. It does not prove baseline parity across all test and example plans for step 2. `SameChangeGroups` and `SameChangesSection` implement grouping and links. `HtmlSameChangeTests` and `HtmlGroupBrowserTests` cover the threshold, 38 equal and three different resources, masking, card retention, and filtering. Overlapping groups are untested. `ReferenceTracer`, `CauseFinder`, and `CauseGraph` implement replacement chains. `HtmlReplacementCauseTests` covers direct and module references, local and lifecycle gaps, masked edits, and shared replacement causes. Mixed roots, ambiguous conditional references, and set selectors are untested. The equivalent table has neither implementation nor test. `ReviewNotesLine` and `InsightNotes` render review notes, with count, card, and disabled-source assertions in `HtmlReviewNoteTests`. Browser tests cover script-free navigation, narrow layouts, contrast, and print. `HtmlOutputSizeTests` enforces the active 4 MiB limit, which remains in effect pending the 5 MB artifact demonstration. The ARM64 gate is set to 2,350,000 bytes. Feature docs, help, and release notes are updated. The example report is stale.

## What I Tried To Break

Traced mixed creation and replacement roots, conditional references through locals, set-valued replacement paths, overlapping equal-change groups, and hidden and unknown values. Inspected disabled views, keyboard and print coverage, size assertions, and the demo's generated revision. The HTML snapshot change adds the preview table body and carries `SNAPSHOT_UPDATE_OK`.

## Issues Found

### Blockers

- **A discarded chain can crash HTML rendering** — `src/Oocx.TfPlan2Md/Reporting/Causes/CauseGraph.cs:73`
  An in-place update can get one unknown attribute from a newly created resource and another from a replacement. If the creation is visited first, `Branch` marks the shared update as drawn, then `Chains` discards that branch because it contains no replacement. The replacement's branch now links to the discarded update. `PlanInsights` assigns IDs only to drawn nodes in retained branches, so `CauseNodeView` throws `KeyNotFoundException` while rendering the link. Retain the target before emitting any link and test both cause orders.
- **Unresolved local references can be reported as proven causes** — `src/Oocx.TfPlan2Md/Reporting/Causes/CauseFinder.cs:190`
  For a whole-attribute expression such as `var.use_a ? terraform_data.a.output : local.other`, the trace can contain one replaced resource and one unresolved local. `IsProven` accepts the resource even when the local branch supplies the unknown value. The report can therefore attribute a replacement to the wrong edit. Keep the cause unresolved when the local could supply the value, and add a conditional-expression regression test.
- **Replacement drawings lack the required equivalent table** — `src/Oocx.TfPlan2Md/HtmlGeneration/Sections/ReplacementCausesSection.cs:43`
  The section renders the drawing as a nested list. The specification also requires a table with the same data. The existing resource cards do not contain the cause edges, and no test checks for an equivalent table.

### Majors

- **Set-valued replacement paths lose traceable causes** — `src/Oocx.TfPlan2Md/Parsing/ConfigurationExpression.cs:40`
  Terraform can identify a set member in `replace_paths` by its object value. `ConfigurationExpression.Find` accepts only integer selectors for configured block arrays, so it drops the reference even when there is exactly one configured block and its changed attribute directly references a replacement. Handle an unambiguous set member without displaying its selector, and cover this path with a regression test.
- **A second equal group hides differences from the first group** — `src/Oocx.TfPlan2Md/Reporting/SameChanges/SameChangeGroups.cs:46`
  With five resources changing TLS and five changing TLS plus retention, all ten enter the `grouped` set. The TLS-only section therefore lists zero differences, although the specification requires resources with every common change plus an extra change to appear as different. Test overlapping groups and distinguish a resource's own group from the other groups it differs from.
- **The checked-in HTML example predates both new views** — `artifacts/comprehensive-demo.html:1`
  The comprehensive demo identifies `5430f3c` as its generator revision and contains neither new section. The help, feature documentation, and release notes describe both views. Regenerate the example from the reviewed implementation with a plan that exercises both views.

## Decision

`VERDICT: REWORK`
