# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `bec63f76` · **Date:** 2026-12-21

## Summary

Reviewed the committed range `bec63f76...4e77eabb` for feature 171. The new AzAPI view can disclose sensitive list element names and can abort HTML generation on valid JSON payloads. Other paths silently omit values or misrepresent changes.

## Verification Results

The handoff records 3,978 of 3,978 tests passing at `3966ab4f` and 3,979 of 3,980 at `9b2c1820`. The browser test that failed with `TargetClosedException` passed in the isolated 34-test browser run. The handoff also records a clean format check and 172 successful HTML validations. CoverageEnforcer and Docker tests were skipped. Equivalent results for `4e77eabb` are unverified. This review used static inspection and `git diff --check`, which passed. The committed HTML demo is 148,079 bytes.

## Specification Compliance

R1–R2 and the CLI rules in §2.3 use the existing `OutputJobPlanner` and are covered by `OutputJobTests` and `HtmlOutputProgramTests`. R3 and §2.4 map to `AzApiHtmlView`, `AzApiPayloadBuilder`, `RuleTableLayout`, and the shared condition view. The AzAPI snapshots and per-resource completeness test cover representative cases. Special property keys, mixed-size list values, nested unknowns during JSON-text migration, and empty-container changes lack regression coverage. Azure AD/MsGraph and Azure DevOps parity remain outside this increment. R4–R6 use `HtmlWriter`, embedded assets, and the built-in AzAPI documentation mapping. The CSP, link allowlist, self-containment, and scripts-off tests exercise those paths. R7 uses `AzApiSecretPolicy` and shared masking. `AzApiViewSecrets_NeverReachHtml` covers values in cells but misses secret-derived labels. R8 has both report-size tests, with the committed demo under budget and the 1,000-resource result unverified at HEAD. R9 has unchanged Markdown snapshots and an existing dual-output compatibility test. R10 adds no runtime package and has no current packed-size measurement. R11–R12 have Chromium tests for wide and narrow tables, scripts-off popovers, and print.

## What I Tried To Break

Traced unmarked provider secrets through name matching, row labels, and cell masking. Traced valid JSON keys with path punctuation, empty containers, text-to-object updates with nested unknowns, and table cells containing both large and short list values. Checked per-resource assertions, documentation URL allowlisting, scripts-off card layout and print coverage, committed artifact headers, and snapshot commit messages.

## Issues Found

### Blockers

- **AzAPI secret values can appear in HTML row labels** — `src/Oocx.TfPlan2Md/Providers/AzApi/Helpers/AzApiPayloadBuilder.cs:53`
  The shared model can use an unmarked list element's `name` value in its display path. For `sensitive_body` and `sensitive_output`, the new view disables list tables but still renders those name-keyed paths. The provider secret policy masks the cells after those labels have been built. This violates R7. Mask names before constructing labels or render each provider-secret payload as a masked summary. Extend the whole-file sentinel test to cover element names.
- **Valid JSON property names can abort HTML generation** — `src/Oocx.TfPlan2Md/Providers/AzApi/Helpers/AzApiPayloadBuilder.cs:154`
  The JSON-text flattener leaves literal dots in property names. Grouping drops empty dot-separated segments, so a key containing consecutive dots with three child properties can produce a group prefix that does not match the original paths. `Below` assumes any mismatch means `properties.` was removed and can slice past the end of the string. Preserve structured path segments or keep the full label when the prefix cannot be verified. Add a render test for punctuation in JSON keys.
- **The reviewed snapshot updates lack the required approval marker** — `scripts/validate-snapshot-changes.sh:61`
  Ten HTML snapshots changed in the reviewed range. No commit in that range carries `SNAPSHOT_UPDATE_OK`. The review rule and snapshot validator cover these files. Record the marker with a justification for the intended snapshot changes.

### Majors

- **JSON-text expansion drops nested unknowns and empty-container changes** — `src/Oocx.TfPlan2Md/Providers/AzApi/Helpers/AzApiJsonTextExpander.cs:49`
  Expansion discards the original payload rows and rebuilds them from leaves present in either state. It preserves a whole-payload unknown by skipping expansion, but ignores nested `after_unknown` markers when a JSON-text payload becomes an object. A previously known field can therefore appear deleted when its new value is pending. The same leaf-only comparison can report no changes when an empty object becomes an empty array. Preserve both facts during expansion and assert them inside the affected resource.
- **One large list value hides its shorter siblings** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/ElementTableView.cs:129`
  An AzAPI table column can claim several scalar-list rows. When any claimed row is large, `WriteCell` removes the entire part and writes a link for the first large row. The payload renders the large rows below the table, but any changed short siblings are lost. Keep the short siblings in the cell or leave the collection in the property table. Test a cell containing changed values of both sizes.
- **The committed demo predates the AzAPI implementation** — `artifacts/comprehensive-demo.html:1`
  At `4e77eabb`, the comprehensive HTML demo still identifies its renderer as `206d5b6`, which predates the AzAPI views. Regenerate and commit the demo using the reviewed source so the preview exercises this change.

### Minors

- **R4 does not document the AzAPI link exception** — `docs/features/171-html-output/specification.md:49`
  The architecture and tests allow user-activated Microsoft Learn links from the built-in AzAPI mapping, while R4 expressly disallows all HTTP(S) `href` attributes. Document the narrow exception in R4 and retain the prohibition on external asset requests.

## Decision

`VERDICT: REWORK`
