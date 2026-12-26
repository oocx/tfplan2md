# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `2698de3b` · **Date:** 2026-12-20

## Summary

Reviewed the nine commits in `2698de3b...HEAD` against the alpha.2 HTML interactivity requirements. Two defects block approval. Filtering out a parent can silently hide a matching replacement, and word-level highlighting can corrupt valid Unicode in a plan value.

## Verification Results

The handoff records two complete runs of 3,910 passing tests after the browser timeout fix, including 18 scripts-off and 7 scripts-on Chromium tests. It also records HTML validation on 171 reports, clean formatting, unchanged Markdown snapshots, and a passing 1,000-resource size test. I inspected the committed 136,559-byte demo and verified that both asset hashes match its CSP, all popover and dialog targets resolve, and all IDs are unique. `git diff --check` passed. This was a read-only review. I did not run the suite, measure coverage or the alpha.2 ARM64 size, or exercise the PR Artifacts preview.

## Specification Compliance

Scope is alpha.2 under architecture §3.7 step 3. R1–R2 and the CLI portions of R6–R7 are outside the changed range. Full provider parity under R3 remains scheduled for later stages. R3 and §2.5 large-value fidelity use `LargeValueView`, `DiffLinesView`, and `WordDiff`. The browser tests cover ASCII highlighting, split layout, and the modal. They omit Unicode preservation and large word-diff workloads.

R4 and R6 are covered by `ReportAssets`, `HtmlScriptSourceGenerator`, `EmbeddedScriptTests`, and the self-containment sweep in `HtmlReportInvariantTests`. R7's new popovers and dialogs use masked rendering paths, with whole-file sentinel and provider-secret checks. R8 has both `HtmlOutputSizeTests` cases. R9 has the recorded unchanged Markdown snapshots. R10 adds Playwright to the test project only. The alpha.2 packed-size delta is unverified.

R5, R11, R12, and the remaining §2.5 controls are covered by `HtmlInteractivityTests` and `HtmlScriptTests` in Chromium. They exercise the verdict, sticky toolbar, navigator, facets and count, section and attribute controls, popovers, theme, print, find-in-page, search, clipboard, and shortcuts. The gaps are matching children under excluded or collapsed parents, native disclosure state after a global override, print completeness with Changed attributes only or shortened IDs, and the required contrast check in both themes.

## What I Tried To Break

Traced mixed-action parent and child cards through the CSS filters, navigator, tally, and search using the demo's VNet and subnet replacement. Traced supplementary Unicode through tokenization, highlighting, and HTML encoding. Checked print with active filters, collapse controls against native details state, and the light-theme diff marker contrast. Inspected masked-value handling before popover and dialog rendering, the script's DOM APIs, and the no-resource startup path. The parser and CLI entry points are outside the changed range.

## Issues Found

### Blockers

- **Facet filters hide replacements that match the selected action** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/state.css:56`
  The demo nests the replacement `module.network.azurerm_subnet.db` inside the create card for `module.network.azurerm_virtual_network.spoke`. Unchecking Create hides the entire parent subtree, so the subnet disappears from the report, navigator, and tally even while Replace is checked. The type filter has the same problem when the parent's type is unchecked. Preserve matching descendants and distinguish any ancestors kept for context. Add a scripts-off test that asserts this specific replacement card, its link, and its contribution to the count.
- **Word highlighting corrupts supplementary Unicode in large values** — `src/Oocx.TfPlan2Md/Reporting/Diff/WordDiff.cs:61`
  `Tokenize` treats each UTF-16 code unit as a separate punctuation token. In a changed line containing `status 😀` versus `status 😁`, the high surrogate matches and the low surrogate changes. `DiffLinesView` sends those halves to separate `HtmlWriter.Text` calls, where `HtmlEncoder` replaces each lone surrogate with U+FFFD. The rendered before and after values lose the actual characters. Tokenize by Unicode scalar or text element and assert the rendered text on both sides.

### Majors

- **Search counts a matching child that stays behind a closed parent** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/js/report.js:33`
  Searching for `azurerm_subnet.db` clears the search marker on the subnet and its parent, but the parent starts collapsed and the script leaves it closed. At the default preview width the navigator is hidden, so the only visible result is the parent summary while the tally reports two resources shown. The test checks the child's attribute, the parent's visibility, and the tally, which allows the actual result to stay hidden. Reveal the matching child and assert its visibility at the default width.
- **Print omits unchanged rows and full resource IDs** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/print.css:9`
  The Changed attributes only rule applies to print, which leaves those rows hidden after the print stylesheet expands the sections. The blanket `[popover]` rule also hides the only copy of shortened Azure resource IDs. The print test toggles an action filter and checks a resource address, leaving both omissions untested. Keep the changed-only rule on screen and make full IDs printable.
- **Global expansion conflicts with native disclosure controls** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/state.css:29`
  Expand all and Collapse all force visual state through CSS while the native `open` state remains unchanged. In either mode, pressing Enter on a resource summary or using `e` still toggles `open` but cannot change the visible content. The native expanded state can also disagree with the displayed state. Test an individual keyboard toggle and the exposed disclosure state after selecting a global mode.
- **Light-theme addition marker falls below the specified contrast** — `src/Oocx.TfPlan2Md/HtmlGeneration/Assets/css/components/large-value.css:98`
  The `+` uses `--create` over the `--ins-bg` tint composited on the inset background. The light-theme tokens give about 4.2:1, below the 4.5:1 threshold in architecture §3.5.2. The browser test checks that choosing Dark changes the background, and there is no contrast assertion. Adjust the marker color and test the rendered foreground and background in both themes.
- **Word diffs can allocate gigabytes on a large plan** — `src/Oocx.TfPlan2Md/Reporting/Diff/WordDiff.cs:35`
  The length cap still allows a punctuation-heavy 1,000-character line pair to build a roughly 4 MB LCS matrix. `DiffLinesView` computes the pair in each direction, so 1,000 such resource updates can allocate roughly 8 GB in matrices alone. The 1,000-resource size fixture uses short attributes and misses this path. Compute each pair once, cap the word-diff work by token count, and cover a large plan with changed multiline values.

## Decision

`VERDICT: REWORK`
