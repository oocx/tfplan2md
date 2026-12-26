# Code Review: 171-html-output

**Reviewer:** gemini (gemini-4-neon) · **Base:** `59c5914a` · **Date:** 2026-12-20

## Summary

Reviewed the 11 commits in 59c5914a...HEAD covering Review #5 fixes (filtered parent/child visibility, Unicode-safe bounded word diffs, print completeness, light-theme diff marker contrast, html-validate trailing-whitespace rule), script-driven Expand all / Collapse all, and the four CSS-only hover popover kinds (identities/full IDs, attribute findings, large-value previews, and well-known ports). All Review #5 blockers and majors are solidly resolved, R7 sensitivity masking holds across all new popover paths, accessible names preserve visible values without hiding them, and the demo/docs/snapshots are consistent and well-tested. Approved with one Major (empty preview for unchanged/zero-diff large values), four Minors, and one Suggestion.

## Verification Results

Developer handoff in docs/features/171-html-output/decisions.md records: scripts/test-2x.sh --all passing 3,951 of 3,951 tests (with the three browser test classes passing three consecutive runs), html-validate 11.29.0 passing on 171 reports, scripts/validate-snapshot-changes.sh passing with only the marked HTML demo snapshot changed, dotnet format --verify-no-changes passing, markdownlint passing on the work-item folder, and demo size at 147,242 bytes (verified locally via wc -c). Read-only review also verified git diff --check (clean), all modified source files \<= 244 lines, and demo regenerated at commit a3dc0c6 (after last src/ commit f080071b). Not independently executed in this read-only pass: test suite, coverage metrics, html-validate, ARM64 binary size gate, or live GitHub PR Artifacts preview (including clipboard and touch behaviour in the null-origin frame).

## Specification Compliance

Scope is the alpha.2 fixes and finalization (Review #5 fixes, script-driven Expand all, and hover popovers) in docs/features/171-html-output/specification.md (§2.5, R4–R12), architecture.md (§3.4, §3.5.1), and decisions.md (§4).

- R5 (complete without JS, CSS-first + documented Expand all JS exception): state.css (:root:not([data-script])), report.js (lines 18–37), HtmlInteractivityTests (scripts-off fallback) and HtmlScriptTests.ExpandAll_SetsEachCardsOpenState_AndEachCardCanStillBeToggled (scripts-on). Documented in specification.md, architecture.md, decisions.md.
- R6 (no network, built-in port table): WellKnownPorts.cs and PortPopovers.cs; covered by HtmlHoverContentTests and HtmlHoverPopoverTests (no-network Playwright runner).
- R7 (sensitivity masking in all popovers/previews): AttributeCellView.cs, ValueView.cs, HtmlReportContext.cs; covered by HtmlHoverContentTests.SensitivePort_IsNeverExplained and HtmlReportInvariantTests.
- R8 (size budgets, bounded large-value preview): LargeValueView.WritePreview (6 lines x 100 text elements), PortPopovers deduplication; covered by HtmlHoverContentTests.LargeValuePreview_IsBounded (\< 1.5 KB for 2,000 lines) and HtmlOutputSizeTests (demo 147,242 bytes \<= 300 KB). Multi-resource large-value plan coverage is missing (Minor finding).
- R11 (accessibility, contrast >= 4.5:1, print completeness): ValuePopovers.Invoker / AttributeMarkers / PortPopovers / LargeValueView accessible names and roles; large-value.css light-theme markers + BrowserProbes.ContrastAsync + HtmlInteractivityTests.DiffMarkers_HaveEnoughContrast; print.css + state.css (@media screen on #xc) + HtmlInteractivityTests.Print_KeepsUnchangedRowsAndFullResourceIds. Copy buttons remain visible in print with scripts enabled (Minor finding).
- §2.5 Filter & search with merged children: state.css (--filtered, display: if(), @container resource/entry), StylesheetBundler.cs, TallySection.cs, report.js; covered by HtmlInteractivityTests.Filters_KeepAMatchingChildOfAFilteredParent and HtmlScriptTests.Search_ShowsAMatchingChildAsACardOfItsOwn.
- §2.5 Word-level diff: WordDiff.cs (text-element tokenization, single LCS per pair, 65,536-cell cap), DiffLinesView.cs; covered by WordDiffTests.
- §2.5 Hover popovers (identities, findings, large-value previews, ports): ValuePopovers.cs, AttributeMarkers.cs (including worst-severity OrderByDescending fix), LargeValueView.cs, AttributeCellView.cs, PortPopovers.cs, WellKnownPorts.cs, ReportBody.cs; covered by HtmlHoverPopoverTests (scripts off: hover, focus, Escape, click-after-hover) and HtmlHoverContentTests. Unchanged/zero-diff large-value previews lack handling and tests (Major finding).

## What I Tried To Break

Probed: (1) R7 sensitivity masking across all four popover kinds — verified AttributeCellView catches provider secrets (table.IsMasked) before large-value/collection/scalar rendering, ValueView short-circuits PortPopovers on isSensitive, HtmlReportContext excludes sensitive and provider-masked rows from LargeRows, and AttributeMarkers renders only SARIF static-analysis metadata already in the findings table. (2) R8 boundedness — verified LargeValueView.WritePreview caps previews at 6 lines x 100 text elements and PortPopovers deduplicates one popover per distinct value at the end of \<body>; probed unchanged/whitespace-identical large values and found the empty preview edge case (Major). (3) Accessible names on all invokers — verified identity chips ("{part.Text}, show ID"), port buttons ("{value}, explain port"), findings markers ("{severity}, {count} on {label}, show details"), full-ID buttons ("Show full ID"), and large-value links preserve visible values rather than hiding them, and confirmed no role="tooltip" popover receives data-copy interactive children. (4) CSS filter/search interaction with merged children — traced registered non-inherited @property --filtered inside @layer state, display: if(style(--filtered: 1): contents; else: block), @container resource style(--filtered: 1), flat TallySection, NavigatorSection, and report.js visibleArticles() using checkVisibility() on display: contents parents. (5) WordDiff Unicode and memory bounds — traced empty strings, lone surrogates, surrogate pairs, combining marks, ZWJ emoji sequences, single-pass LCS pairing, and the 65,536-cell matrix cap. (6) WellKnownPorts parsing — probed single ports, ranges, comma lists, quoted values, out-of-range ports, mixed-case/uppercase attribute names (found uppercase bug in IsPortAttribute). (7) Script-driven Expand all / Collapse all — verified :root:not([data-script]) gating, print.css override when cards are collapsed, scope limited to .changes article.resource > details, and compliance with the documented R5 exception. (8) Process and hygiene — checked git diff --check (clean), file line counts (all \<= 244 lines), XML docs, SNAPSHOT_UPDATE_OK markers on both snapshot commits, demo freshness (built at a3dc0c6 after last src/ commit f080071b, 147,242 bytes \<= 300 KB), and version-bump commit types.

## Issues Found

### Majors

- **Unchanged or normalization-identical large values produce an empty hover preview** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/LargeValueView.cs:101`
  When oneSided is false and changedLines is 0 (for example, an unchanged large attribute rendered with --show-unchanged-values on an update/replace resource, or a JSON attribute whose before and after values normalize identically via JsonText.Normalize), WritePreview filters for LineChange != Unchanged and renders an empty \<pre>\<code>\</code>\</pre> box under the heading "first changed lines, 0 lines changed". Fall back to showing the first lines of the value whenever changedLines == 0 (e.g., var showChanges = !oneSided && changedLines > 0;), and add unit/browser tests covering both a two-sided changed large-value preview and a zero-change preview.

### Minors

- **WellKnownPorts.IsPortAttribute fails on uppercase port attribute names** — `src/Oocx.TfPlan2Md/HtmlGeneration/WellKnownPorts.cs:109`
  The camelCase splitter treats every consecutive uppercase ASCII letter after start as a new word boundary (index > start && char.IsAsciiLetterUpper(segment[index])). As a result, all-uppercase names such as PORT, HTTP_PORT, or WEBSITES_PORT (common in container environment maps and app settings) are split into single-letter tokens ("P", "O", "R", "T") and return false, contradicting IsPortWord's documented "in any case" contract. Only split on uppercase transitions from a non-uppercase character (or before a lowercase letter for acronyms like HTTPSPort), and add uppercase test cases to HtmlHoverContentTests.
- **Print stylesheet leaves JS-inserted copy buttons visible on addresses and printed full IDs** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/print.css:9`
  print.css hides .large-value button and td button:not(:has(code)), but does not hide [data-copy-button] buttons appended by report.js after every code[data-copy]. Because commit 12f8cd1c now prints `[popover][data-print]` full resource IDs alongside resource addresses, printing with scripts enabled renders literal "📋" copy buttons next to every printed address and full ID. Add [data-copy-button] to the display: none selector list in print.css.
- **IdProblems invariant test does not verify interestfor, popovertarget, or commandfor targets** — `src/tests/Oocx.TfPlan2Md.TUnit/HtmlGeneration/HtmlReportInvariantTests.cs:148`
  AllTestDataPlans_IdsAreUniqueAndEveryLinkResolves checks href="#..." and aria-labelledby="..." targets against emitted id="..." attributes, but does not check interestfor="...", popovertarget="...", or commandfor="..." targets. Adding those three IDREF checks to IdProblems will catch any future dangling popover or dialog reference across all TestData plans without relying solely on spot checks.
- **Large-plan size and word-diff stress tests omit multiline changed large values** — `src/tests/Oocx.TfPlan2Md.TUnit/HtmlGeneration/HtmlOutputSizeTests.cs:34`
  HtmlOutputSizeTests.LargePlan(1_000) contains only short scalar attributes and NSG rules, with zero large or multiline changed values. Review #5 asked for a large-plan test covering changed multiline values, and adding large values to a size test would also exercise cumulative hover-preview overhead under R8. Additionally, WordDiff.Compare tokenizes both lines completely before checking MaxMatrixCells; an early stop when token counts cannot fit the matrix would avoid transient allocations on pathological single-line inputs.

### Suggestions

- **Also handle change events and test re-clicking the checked Expand all radio** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/js/report.js:27`
  report.js updates details.open only on radio click events. In Chromium, mouse, label clicks, Space, and arrow keys dispatch click, so standard interaction works; attaching the same idempotent handler to change as well would cover non-click programmatic or assistive-technology state changes. Also consider asserting re-clicking the already-checked radio option in HtmlScriptTests to directly cover the documented re-apply behaviour.

## Decision

`VERDICT: APPROVED`
