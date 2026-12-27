# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `ae12e38d` · **Date:** 2026-12-20

## Summary

Reviewed `ae12e38d...HEAD` as the static alpha.1 HTML delivery. The report can disclose Azure DevOps variable secrets that Markdown masks, and the six new HTML snapshots lack the required commit marker. The verdict and navigation also misrepresent some plans.

## Verification Results

The handoff records 3,824 passing tests and no Markdown snapshot changes. It also records two additional debug snapshots and subsequent layout changes without a later test count. The reviewed diff contains only HTML snapshot changes. `git diff --check` passed. The checked-in demo is 89,851 bytes and its embedded stylesheet matches the declared CSP hash. The read-only review did not run the suite, a build, HTML validation, or a browser. Coverage measurements were unavailable.

## Specification Compliance

R1–R2 and CLI §2.3 use `CliParser`, `OutputJobs`, and `ProgramEntry.Outputs`. `OutputJobTests` and `HtmlOutputProgramTests` cover destination validation, stdout, dual output, unchanged Markdown, and writes before exit 10. HTML `--details` is wired in `ResourceView.IsOpen` and lacks a focused option test. R3 and the static portion of R5 use `ReportBody`, the section writers, and the generic views. The demo, outputs, drift, sensitivity, and debug snapshots plus `HtmlAttributeCompletenessTests` cover much of that surface. Action details remain count-only, debug hints and structured value and identity formatting remain incomplete, and provider views and richer interactions are scheduled for later phases. R4 and R6 use `HtmlWriter`, embedded assets, and file-based CLI composition. The renderer and invariant tests cover encoding, CSP, and external references, while browser network behavior remains unverified. R7 has parser and sentinel coverage for explicit sensitivity, with the provider-defined masking gap above. R8 has a 300 KB demo guard in `generate-demo-artifacts.sh` and no 1,000-resource size test. R9 has the dual-output comparison, the existing Markdown snapshots, and the recorded full run. R10 adds no runtime package and has no recorded packed-binary measurement for this range. R11–R12 have semantic markup, native details, light and dark styling, and a print stylesheet. Browser tests for keyboard navigation, contrast, responsive behavior, and printing are absent.

## What I Tried To Break

Traced provider-defined secrets, no-op outputs, module-only outputs, action-only plans, masked drift collections, and fragment IDs derived from valid Terraform names. Parsed the checked-in demo and snapshots and found no duplicate IDs or unresolved fragments in those samples. Source inspection found collision cases outside the samples. Compared the demo with its snapshot and found 15 specialised-view notices in the production artifact and zero in the snapshot.

## Issues Found

### Blockers

- **Generic HTML exposes provider-defined Azure DevOps secrets** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/AttributeCellView.cs:24`
  The generic view writes scalar values directly and sends large values to the full-value view. The shared scalar stage marks values sensitive only from Terraform's sensitivity metadata. Markdown also masks variable-group `secret_variable` values, build-definition `secret_value` fields, and values marked `is_secret` on either side of a transition. A plan with a provider-defined secret and no corresponding Terraform sensitivity mark can therefore disclose it in the HTML file. Apply the provider masking rules before HTML receives any rows, and add whole-file sentinel assertions for both resource types, including large values and secret-status transitions. The current leak sweep gathers secrets from Terraform sensitivity metadata and misses this case.
- **New HTML snapshots lack the required commit marker** — `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/html/comprehensive-demo.html:1`
  Six files were added under the guarded `TestData/Snapshots/` path. No commit in the reviewed range contains `SNAPSHOT_UPDATE_OK`. The integrity guard in `scripts/validate-snapshot-changes.sh:62` covers that directory regardless of file extension. Record the marker with the rationale for the new baselines.

### Majors

- **The verdict can report no changes for an action-only plan** — `src/Oocx.TfPlan2Md/HtmlGeneration/Sections/ReportHeaderSection.cs:54`
  `ClearVerdict` considers only the resource total, drift, and the presence of global output rows. An invocation-only plan can show a green “No changes” verdict while listing invocations below. A module-only output change also produces “No changes”, while a root output with action `no-op` produces “only outputs change”. Base the verdict on actual output actions across scopes and on planned invocations. Add a case for each of those inputs.
- **Generated fragment IDs can point to the wrong resource** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/LargeValueView.cs:27`
  Large-value IDs append `-lvN` outside the shared allocator. The first large value of `terraform_data.example` and the article for `terraform_data.example-lv0` both get `r-terraform_data-example-lv0`. Module heading IDs similarly append `-heading` outside the allocator, so `module.app-heading` can collide with the heading for `module.app`. Allocate all IDs centrally or use distinct prefixes, then test uniqueness and link targets in the complete document.
- **The default preview loses resource navigation** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/layout.css:18`
  The layout hides the entire navigator below 80rem, which includes the approximately 1,000px default PR Artifacts preview. This removes the change counts and in-page links from the primary review surface. The navigator also iterates only top-level changes, so merged children have no entries at wider widths. Keep a compact, keyboard-operable navigator at preview width and include merged children in its links and counts.
- **Masked collection drift looks like missing data** — `src/Oocx.TfPlan2Md/HtmlGeneration/Sections/DriftListView.cs:30`
  `DriftListView` constructs a synthetic attribute with neither `Before` nor `After`. `ValueView.WriteCollection` passes those nulls to the scalar renderer for a masked collection, so the report shows `Before: -` and `After: -`. Markdown explicitly labels the same drift as sensitive. Render the masked and unknown states from the collection model and assert their labels in the drift snapshot.
- **The HTML snapshot bypasses production renderer configuration** — `src/tests/Oocx.TfPlan2Md.TUnit/HtmlGeneration/HtmlTestSupport.cs:26`
  The HTML test helper renders Markdown first and then constructs an HTML renderer with an empty specialised-type set. As a result, the demo snapshot misses every fallback notice even though its test claims to cover the notice. Compose the HTML renderer with the production options and assert the notice on the relevant resource articles.

## Decision

`VERDICT: REWORK`
