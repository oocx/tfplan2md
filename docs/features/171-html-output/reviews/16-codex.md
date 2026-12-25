# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `d669e5fa6e2e63f00a336b3dc9299983f6dce28b` · **Date:** 2026-12-25

## Summary

Reviewed d669e5fa…HEAD for Terraform 1.16/1.17 plan support, the HTML navigator redesign, and the Azure DevOps variable fix. The main rendering paths have test coverage, but the new output can disclose sensitive replacement-path data, hide public variable values, and break a Checks table in Bitbucket. The navigator snapshot commit also lacks the required approval marker.

## Verification Results

The handoff for 545ee674 records 4,345 passing tests, 20 passing Docker tests, 232 reports passing HTML validation, 96.07% line coverage, and 88.96% branch coverage. It also records Markdown comparisons across 246 plans in four modes and a 1,000-resource size measurement for the navigator revision. I independently confirmed that git diff --check is clean and that the checked-in HTML demo is 150,390 bytes. This was a read-only review. I did not run the suite or lint, and the handoff does not give a new native ARM64 size measurement for 545ee674.

## Specification Compliance

Replace-and-keep classification, counts, both Markdown templates, provider parity, and the HTML filter map to ResourceChangeStage, SummaryEnrichmentStage, and the HTML facets, with coverage in ReplaceKeepTests and HtmlTerraform117BrowserTests. Check kinds, counts, section order, null and malformed inputs, and basic escaping map to CheckResultReader, CheckReportBuilder, and the two Checks renderers, with coverage in CheckResultTests and the Terraform 1.17 snapshots. There is no test for an indexed check address containing a pipe in Bitbucket or for following a check link to a filtered card. ChangeNotes is covered by per-resource ChangeReasonTests in both formats, including unknown reasons and multiple paths. The new note has no test for a value-bearing sensitive path segment. ActionInvocationDetailsFactory and both action renderers are covered by ActionDetailTests for taint, continue, halt, and the invoking address. ImportsAndStoreTests covers module imports and store masking with Terraform 1.17 fixtures. The handoff records the comparison with older Markdown output, and docs/features.md and the release notes describe the additions. HtmlNavigatorTests and HtmlNavigatorBrowserTests cover labels, counts, severity, and opening cards with and without scripts. No test checks the full tooltip address for a resource in a child module. HtmlOutputSizeTests covers both report budgets, and the project diff adds no runtime package. The 2,200,000-byte ARM64 gate is present.

## What I Tried To Break

Traced both replacement orders through classification, totals, filters, and provider views. Checked omitted and malformed check fields, mixed results, multiline messages, and indexed addresses containing punctuation. Followed a repeated public variable through the fallback when another variable with the same name is secret. Reviewed links to closed and filtered cards, sensitive replacement-path segments, and snapshot commit messages.

## Issues Found

### Blockers

- **Mask value-bearing replacement paths before rendering notes** — `src/Oocx.TfPlan2Md/Reporting/ChangeNotes.cs:54`
  ChangeNotes.For formats every raw replace_paths segment and passes it to both renderers without consulting the before or after sensitivity marks. AttributePathReader also stringifies structured path segments, so a set-element selector can carry the element's values into the note. The new Markdown details path prints all such selectors, including paths beyond the three shown in the existing generic summary. Mask value-bearing selectors in the shared model while retaining safe attribute names, and add a sentinel assertion against both complete reports.
- **Record approval for the navigator snapshot changes** — `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/html/action-status.html:19`
  Commit 35add64f changes 18 tracked HTML snapshots without SNAPSHOT_UPDATE_OK. The markers on e8b4020a and 545ee674 justify the Terraform output and comprehensive demo changes. Neither covers the navigator snapshot update.

### Majors

- **Preserve the public variable when a duplicate name is secret** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsVariableTable.cs:115`
  An update with two variables named dup, one secret and one public with an unknown new value, now falls back to the generic table. That table's masking resolves secrecy by name even for indexed rows, so it masks the public old value and the known-after-apply marker. The regression test only requires that marker when the other variable is public. Mask each instance on its own and assert that the public old value and unknown marker both appear while the secret stays hidden.
- **Keep indexed check addresses inside one Bitbucket table cell** — `src/Oocx.TfPlan2Md/RenderTargets/Bitbucket/BitbucketMarkdownPostProcessor.cs:117`
  A failed condition on an instance such as terraform_data.app["a|b"] initially gets an encoded pipe in its Checks cell. The Bitbucket postprocessor decodes it and surrounds the address with backticks, leaving an unescaped table separator. That splits the Check cell and can shift or truncate the result and message. Add a Bitbucket output test that parses the row and verifies all three cells.
- **Reveal filtered resource cards when following check links** — `src/Oocx.TfPlan2Md/HtmlGeneration/HtmlReportContext.cs:143`
  The Checks section still links to a resource after a facet or search hides its card. The link changes the fragment and the script can set open, but the filtered card still has display: none, leaving the reviewer without a visible destination. Make the target reachable and cover the interaction with a browser test.

### Minors

- **Show the full Terraform address in navigator tooltips** — `src/Oocx.TfPlan2Md/HtmlGeneration/Sections/NavigatorSection.cs:68`
  The approved navigator design calls for the full address. The tooltip uses ModuleRelativeHeadingScope, which strips the module path. Resources with the same name and type in different modules therefore have identical tooltips. Use the full address and preserve the deposed key where present.

## Decision

`VERDICT: REWORK`
