# Feature 171: HTML output (tfplan2md 2.0) — decisions and handoff

**Status:** Living document, append-only decisions · Work item 171 · Branch `feature/171-html-output`

Section numbers are shared by the four documents of this work item: [specification.md](specification.md) (§0, §2), [workflow.md](workflow.md) (§1), [architecture.md](architecture.md) (§3) and [decisions.md](decisions.md) (§4).

## Handoff

Update this section at the end of every session: what was done, how to reproduce it, what
was checked, what remains uncertain, and one suggested next step.

- **2026-12-20** — The workflow, specification and architecture are approved and split into
  this folder. The branch and the draft PR exist. **Next:** §3.7 step 0, which covers the
  PR Artifacts probe page, the review-script changes (`--base`, `--report-only`, `--model`)
  and `scripts/test-2x.sh`.
- **2026-12-20** — §3.7 step 0 is done, in three commits: `41e16711` adds `--base`,
  `--report-only`, `--model` and `--report` to both review scripts (workflow.md §1.5 shows the
  2.x commands). `7ac6658c` adds `scripts/test-2x.sh`: 1,799 of 3,705 TUnit tests run, in 7.7 s
  against 53.9 s for `--all`. `6198f8bb` adds the probe. The probe results and the resulting
  JS/CSS split are [below](#pr-artifacts-probe-results-37-step-0).
  **Reproduce:** `python3 -I docs/features/171-html-output/probe/make-variants.py`, then
  `dotnet run docs/features/171-html-output/probe/check-probe.cs` (local, writes
  `.tmp/171-probe/local-results.md`), then
  `gh pr-artifact publish 722 -R oocx/tfplan2md .tmp/171-probe/<file>`.
  **Not probed:** the clipboard API; probe it with the alpha.2 JS features. (The maintainer
  later confirmed the dialog and the exclusive `<details name>` group in the preview.)
  `.agents/tiers.json` still says `gpt-5.6-sol` (a fix for `main`, left to the maintainer).
- **2026-12-20** — Review #1 (Codex `gpt-6.2-sol`, `2787fe09..bfb6d1e0`) returned REWORK
  with 1 Blocker and 3 Majors, all fixed on the branch: the review scripts refuse a `--base`
  that is not an ancestor of HEAD, and exit 4 (not 1, which means REWORK) for usage errors and
  unwritable report paths; `test-2x.sh` no longer skips the two provider classes that mix
  model and markdown tests (now 1,860 tests); the probe counts a remote request as blocked
  only when a CSP violation event names it, and its section 8 labels are no longer hidden.
  The preview conclusion stands: its diagnostics listed a CSP violation for each of the three
  remote URLs.
  **Next:** §3.7 step 1, the snapshot-neutral seams: `OutputFormat`, CLI
  options, output jobs, `HtmlWriter`, asset embedding with build-time CSP hashes, an empty
  `HtmlGeneration`, boundary tests, and moving the first format-neutral stages into `Reporting`.
- **2026-12-20** — §3.7 step 1 is done, in five commits (snapshot-neutral):
  `eb201f36` starts `Reporting` with code that has no markdown dependency: `Reporting.Drift`
  (drift ignore rules, path tokenizer, value comparer, prior state index) and `Reporting.Masking`
  (`SensitiveStateMasker`, `SensitiveValueTokens`, `MaskedStates`, `SensitivityHelper`).
  `951ed6dc` adds `HtmlWriter`: encode-by-default `Text()`/`Attribute()`, no
  string-concatenation API, refuses `script`/`style`/`link`/`iframe`/… elements, `on*`, `style`
  and URL attributes (only `#` links), resolves sensitive-value tokens before encoding, and
  replaces characters HTML does not allow with U+FFFD. `a5bd713b` adds
  `HtmlStylesheetSourceGenerator` (in the `JsonEmbedGenerator` analyzer project): it combines
  `HtmlGeneration/Assets/css/` as §3.5.2 describes (order statement, then the layer files, then
  `components/*` by name), strips comments and whitespace, and generates the CSS and its sha256 as
  constants; `ReportAssets` holds the CSP. `235131fe` adds `--format markdown|html` and
  `--html-output` with `CliOptions.OutputJobs` (replaces `OutputFile`), the §2.3 rejections at
  parse time, `ProgramEntry.WriteOutputs` (all files before exit code 10) and the minimal
  `HtmlReportRenderer` document. `c9eaaacf` adds the §3.3 boundary tests as rules 16–19 in
  `docs/architecture-rules.md`; the `TrustedRaw` rule reads the IL with Mono.Cecil, because
  NetArchTest sees only type dependencies.
  **Reproduce:** `tfplan2md examples/comprehensive-demo/plan.json -o comment.md
  --html-output report.html --render-target github`.
  **Checked:** `scripts/test-2x.sh` 2,008 passed; `scripts/test-2x.sh --all` 3,776 passed with no
  snapshot change; a test shows the markdown file is byte-identical with and without
  `--html-output`; each new boundary rule failed on a deliberate violation, then passed.
  **Not checked:** `html-validate` (not installed locally; PR Validation gets it later), and the
  NativeAOT size delta (CI measures it).
  **Decisions made in passing:** `--format html` writes HTML to stdout without `-o`; the
  `##vso` variable stays tied to a markdown file, so `--format html` emits none; the HTML title
  defaults to the markdown report's "Terraform Plan Report"; `HtmlGeneration ↛ MarkdownGeneration`
  is enforced from now on, not only at beta (§3.7 step 5), because it already holds.
  **Remains:** the review model (`ReportModel` and the `ReportModelBuilder` stages) is still in
  `MarkdownGeneration` and carries markdown strings, so it moves with alpha.1;
  `HtmlReportRenderer.Render` takes only the title until then. No component CSS file exists yet,
  so the `components/` ordering is untested. The website's CLI option list
  (`website/src/_data/docsPage.js`) waits for beta.
  **Next:** review #2 (Antigravity `gemini-4-neon`) on `0b56581d..HEAD`, then §3.7 step 2
  (alpha.1).
- **2026-12-20** — Review #2 (Antigravity `gemini-4-neon`, `0b56581d..cbc052c7`) returned
  APPROVED with 2 Major, 3 Minor and 2 Suggestion findings; all but one suggestion are fixed:
  `4996873d` rejects empty, NUL-containing and repeated output paths at parse time (they used to
  escape as "Unexpected error"). `8e51501d` makes the `##vso` HAS_CHANGES variable format-independent
  as §2.4 says, which supersedes the step 1 decision above: it is written once per run when the
  render target is Azure DevOps and every report goes to a file, so `--format html -o` emits it and
  it never lands inside a report on stdout. `25fc8f7d` moves ordering, checks and hashing into a
  Roslyn-free `StylesheetBundler` that the test project compiles in (linked, no new reference), and
  tests the `</style` and unknown-layer guards, `components/` ordering and the minifier's string,
  `calc()` and combinator handling; the generator also checks the combined text. `4cc06d0d`
  replaces supplementary-plane noncharacters with U+FFFD and moves encoding to `HtmlEncoder`. The
  rules table in `docs/architecture-rules.md` now lists Reporting/HtmlGeneration for
  `MarkdownGeneration`.
  **Not done:** the suggestion to skip generation when no CSS file exists; `ReportAssets` needs the
  class, and with no files it still gets a valid (order-statement-only) stylesheet.
  **Checked:** `scripts/test-2x.sh` 2,036 passed; `scripts/test-2x.sh --all` 3,804 passed with no
  snapshot change. The first reviewer attempt returned no verdict (it tried to run Bash); the
  script's retry produced the report.
  **Next:** §3.7 step 2 (alpha.1). Review #3 is Codex.
- **2026-12-20** — §3.7 step 2 (alpha.1) is **partly done**, in three commits: `3dad003c` moves
  the review model into `Reporting`; the next commit moves `TerraformActions`, the line diff and
  collection element text there, and keeps merged child resources on the parent model; the
  `feat(html)` commit renders the static report (frame, verdict, summary, navigator, generic
  resource view with tree rows, large values, tags and children, outputs, drift, findings, plan
  context, debug) with real layered, scoped CSS. Provider-specific resources show generic rows
  and a "specialised view not yet available" notice.
  **Reproduce:** `dotnet run --project src/Oocx.TfPlan2Md -- --principal-mapping
  examples/comprehensive-demo/demo-principals.json --code-analysis-results
  "examples/static-analysis/*.sarif" --format html --output .tmp/171/demo.html
  examples/comprehensive-demo/plan.json` (about 89 KB).
  **Checked:** `scripts/test-2x.sh` 2,036 passed; `--all` 3,804 passed with no snapshot change;
  full-page screenshots of the demo looked right. The existing HTML tests now render the demo.
  **Not done (alpha.1 is not ready):** HTML snapshot tests per section; the completeness sweep
  against HTML (plan: overload `FindUnexpectedMissingLeaves` to take per-address text from
  `article[data-address]`); a self-containment and sentinel-secret test over all TestData plans;
  unit tests for `LineDiff` and `ElementIds`; the demo HTML in `generate-demo-artifacts.sh`, the
  PR Artifacts preview check and the R8 size check. **Known gaps:** semantic icons, Azure ID
  formatting and GUID/display-name resolution are not applied (raw values in `<code>`);
  Terraform 1.15 action invocations show only a count; provider summary lines and the debug
  "Common Solutions" hints are missing; tints use literal alpha; html-validate was not run.
  **Next:** finish the tests above, then review #3 (Codex `gpt-6.2-sol`, `--base ae12e38d`).
- **2026-12-20** — §3.7 step 2 (alpha.1) tests and demo are done. `test(html)` runs the
  attribute-completeness sweep against the HTML of every valid TestData plan (the sweep now takes
  per-address text, so both formats share it), checks every report is self-contained (no
  `<script>`/`<link>`/`src`/`style` attribute/event handler, `href` only `#…`, one stylesheet whose
  hash is in the CSP) and leaks no sensitive value, and adds `html-sensitive-sentinel-plan.json`
  (sensitive scalar, tag, list element, nested block, azapi body, drift and outputs). Four HTML
  snapshots (demo, outputs, drift, masked values) put block elements on their own lines and replace
  the stylesheet and its hash with placeholders. `LineDiff` and `ElementIds` have unit tests.
  `scripts/generate-demo-artifacts.sh` writes `artifacts/comprehensive-demo.html` and fails over
  300 KB (R8); the demo is 89,045 bytes. The verdict now says "only outputs change" when no
  resource changes.
  **Checked:** `scripts/test-2x.sh --all` 3,824 passed, no markdown snapshot change. The demo is
  [PR artifact 6](https://github.com/oocx/tfplan2md/pull/722/artifacts/6); the uploaded body equals
  the local file. **Not checked:** how artifact 6 looks in the preview (the browser was not
  available); local Playwright screenshots looked right. The known gaps of the previous entry
  remain. Two more snapshots cover the debug section (mapping loaded, mapping not found).
  **Next:** the maintainer looks at artifact 6, then review #3 (Codex `gpt-6.2-sol`,
  `--base ae12e38d`) before alpha.1.
- **2026-12-20** — Maintainer feedback on artifact 6. (1) The default preview is about
  1,000px wide, so the navigator now sits beside the report only from 80rem (the expanded
  preview), in a `minmax(19rem, 26rem)` column; below that it stacks above the report and scrolls
  on its own. Names wrap after dots (`c58f22ce`). (2) "Show preview by default" (gear icon) is not
  part of the artifact: the REST response and `gh pr-artifact publish`/`edit` have no such field
  or flag, so it looks like a viewer preference that the uploader cannot set. (3) A summary
  comment can link to the report without a new feature: publishing by name keeps the artifact
  number, so the pipeline can publish the HTML, read the URL with
  `gh pr-artifact view <pr> <number> --json url`, and append a link to the `--template summary`
  output before posting it. A built-in option for the link (for example `--report-link <url>`)
  would be a new CLI feature for the specification. Whether a URL can open the preview expanded
  is not known: nothing in the CLI or API shows one, and the browser was not available to try.
- **2026-12-20** — The maintainer asked to hide the navigator in narrow layouts (`0024992c`): below 80rem the
  report starts right under the verdict. Review #3 (Codex) returned REWORK with 2 Blockers and 5 Majors, fixed in
  `8520c8d0` except the navigator Major, which the maintainer's decision overrides (see
  [reviews.md](reviews.md)). Azure DevOps secrets without a Terraform sensitivity mark now go through
  `IAttributeSecretPolicy` (Reporting) implemented by `AzureDevOpsSecretPolicy`; later provider views must keep
  that rule or replace it. **Checked:** `scripts/test-2x.sh --all` 3,830 passed, no markdown snapshot change;
  `scripts/validate-snapshot-changes.sh` passes. Demo re-uploaded as artifact 6.
  **Next:** the maintainer decides on alpha.1 (§1.4); review #4 (Antigravity) after the next step or before the
  pre-release if commits arrive.
- **2026-12-20** — The alpha.1 parity gaps are closed, in five commits. `5107536a` raises the native ARM64
  image limit to 1,800,000 bytes: c4414bd3 measured 1,779,288, over the 1.x limit of 1,760,000. The linker maps of
  static `linux-musl-x64` builds of `origin/main` and c4414bd3 show legitimate growth. Uncompressed size went from
  5,470,632 to 5,636,520 bytes; with LZMA from 1,894,176 to 1,945,660. HtmlGeneration adds 66 KB, the code moved
  into Reporting 37 KB net, and frozen data (the stylesheet) 91 KB. No Brotli, JsonSerializer or run-time regex
  engine was found (ADR-015). `5e5ce106` formats HTML values like the markdown report: semantic icons, readable
  Azure resource IDs, resolved names with a per-resource "🆔 Identifiers" legend, and provider summary lines.
  Reporting gains `DisplayValue` and `IValueDisplayFormatter`; the bridge `MarkdownValueDisplayFormatter` runs the
  markdown formatters and reads their output back into parts. A value it cannot read back exactly stays raw.
  The summary details leave out the changed attribute names, which can name elements of a sensitive block (R7).
  `8b2370da` shows Terraform 1.15 action invocation details from a neutral `ActionInvocationDetails`, which the
  markdown renderer now reads too. `9c7546ae` shows the debug "Common solutions" from one shared list; a test pins
  the markdown text of every error type. `23ac592a` checks R8: the demo is 97,075 bytes (budget 300 KB) and a
  generated 1,000-resource plan is 1,550,305 bytes (4 MB). At 5e5ce106 the ARM64 image measured 1,788,840 bytes.
  **Checked:** `scripts/test-2x.sh --all` 3,861 passed, no markdown snapshot change;
  `scripts/validate-snapshot-changes.sh` passes. The demo was re-uploaded as artifact 6.
  **Not done:** html-validate needs the maintainer's OK to download it from npm, and nothing offline validates
  HTML5. Drift values do not resolve GUIDs to names (markdown resolves them through `DriftIdentityFormatter`).
  Provider views still fall back to generic rows with the notice, as §3.7 step 2 plans.
  **Next:** review #4 (Antigravity `gemini-4-neon`, base `c4414bd3`) before alpha.1, because the new value bridge
  and summary lines touch R7. Then run html-validate on the demo. Then the maintainer decides on alpha.1 (§1.4).
- **2026-12-20** — html-validate 11.29.0 (approved by the maintainer: "Yes, allow npm") found two rule
  violations in the reports of the demo and every TestData plan, fixed in `4f8cde9e`: named-element header cells
  without `scope` (now one `<tbody>` per top-level element with `scope="rowgroup"`) and module output sections
  that all had the landmark name "📤 Outputs" (now "Outputs of `<module>`"). `e2f1053f` runs the same check in PR
  Validation (pinned `npx html-validate@11.29.0`, `.htmlvalidate.json` with the recommended rules); the step's
  script passed locally on 169 reports. CI did not run it yet: `eb7ad5ad` (another session) skips PR Validation on
  draft PRs. The last full run, at `b55085c1`, was green except "Check formatting", which failed to check out
  (the runner could not reach github.com); `dotnet format --verify-no-changes` passes locally.
  **Review #4 focus:** `MarkdownValueDisplayFormatter` and `MarkupDisplayParser`, the bridge that reads markdown
  formatter output back into display parts. Check whether any path can put a masked or provider-secret value, or
  a name from a sensitive block, into HTML (R7). Say whether the bridge should be replaced by native structured
  formatters (`IValueFormatter` returning `DisplayValue`) before beta.
- **2026-12-20** — Review #4 (Antigravity `gemini-4-neon`, `c4414bd3..1dafbfb5`) returned APPROVED with 4 Major,
  4 Minor and 2 Suggestion; all are fixed in five commits ([reviews.md](reviews.md)) except the bridge replacement.
  The review found no active R7 leak. Behind merged child counts, the changed-attribute names were left in the
  summary details, a latent gap (`676cc01c`). Same-name identities now show their IDs: `BeginResource` receives the
  values the report shows, never a masked one, and the bridge decides collisions per resource with the markdown rule
  (`IdentityCollisions`, `3b9a544b`). The demo is 97,678 bytes.
  **Checked:** `scripts/test-2x.sh --all` 3,869 passed, no markdown snapshot change;
  `scripts/validate-snapshot-changes.sh` passes; the html-validate step's script passes locally on 170 reports;
  `dotnet format --verify-no-changes` passes. CI skips the draft PR (`eb7ad5ad`), so the full CI run, including the
  new html-validate step and the ARM64 size gate, first runs when the PR is marked ready for review.
  **Bridge verdict:** the reviewer and I agree. Replace `MarkdownValueDisplayFormatter`, `MarkupDisplayParser` and
  `BuildDetailsHtml` before beta. The value formatters (about 11) and the summary builders should return
  `DisplayValue` and structured summary details, with a small markdown serializer for the markdown report. Each fix
  in this review was a round-trip bug, the class the bridge creates. For alpha.1 the bridge is safe: masked values
  never reach it, it shows a value raw when it cannot read it back, and the R7 tests cover every TestData plan.
  **Still open (not alpha.1 blockers):** drift values do not resolve GUIDs to names (markdown uses
  `DriftIdentityFormatter`); outputs are not formatted; provider views fall back to generic rows with the notice
  (§3.7 step 4).
  **alpha.1 verdict:** ready to publish from the code side. The maintainer should look at the demo (artifact 6) and
  mark the PR ready for review, so the full CI runs, before tagging (§1.4). Review #4 is done; review #5 (Codex)
  follows the next step, not before alpha.1.
- **2026-12-20** — §3.7 step 3 (alpha.2, interactivity) is done, in six commits. `021a8240` adds every row of §2.5
  as CSS and declarative HTML, plus the script for search, copy and keyboard. `74ad6b8a` adds the browser and unit
  tests and the snapshot updates. `76816acc` adds the CI changes, `15ffcbc3` the demo, `1b26d5a1` the browser-test
  limit and `1d411e04` the architecture. Architecture §3.5.1 now describes each technique as built.
  - **Built:** a sticky toolbar with action counts and a live "N of M resources shown". A Filters popover covers
    actions, findings only, modules, providers and resource types, and has a reset. A View popover covers
    expand/collapse all, changed attributes only, inline or side-by-side diff and theme.
  - **Built:** scroll-spy, identity and full-ID popovers, and a "Full view" modal for large values. Changed words are
    marked, and side by side puts removed and added lines in two columns. Print shows everything.
  - **Built:** `report.js`, embedded with its SHA-256 in `script-src`. It adds search, copy buttons (with a selection
    fallback) and `j`/`k`/`e`/`/`. Without it the report is complete; copyable values are `user-select: all`.
  - **Deviations from the decision table (maintainer, please confirm):**
    1. The live count uses CSS counters without anchor positioning. A counter cannot leave a size container, and
       `main` and the cards are `inline-size` containers. A flat, visually hidden tally list placed before the
       toolbar is counted instead.
    2. Hover popovers (`interestfor`) are not used yet; popovers open on click or keyboard.
    3. "Changed attributes only" is offered only when the report has unchanged rows (`--show-unchanged-values`);
       the model drops them otherwise.
    4. Open-ended filters use numbered facet slots (48 modules, 16 providers, 64 types; the last slot is "N other
       …"), because the CSP is static and CSS cannot name plan values.
  - **New test dependency:** `Microsoft.Playwright` 1.57.0, in the test project only, the version the screenshot
    tool already uses (R10 counts runtime packages). The Browser category has 18 scripts-off and 7 scripts-on
    tests; any network request or script error fails a test. CI installs Chromium before the tests. html-validate's
    `wcag/h32` is off, because the filter form exists only for its reset button.
  - **Reproduce:** `tfplan2md examples/comprehensive-demo/plan.json --principal-mapping
    examples/comprehensive-demo/demo-principals.json --code-analysis-results "examples/static-analysis/*.sarif"
    --format html --output report.html`, then open it in a current Chromium browser.
  - **Checked:**
    - `scripts/test-2x.sh --all`: 3,910 of 3,910 passed, twice. One earlier run hit the 10 s assembly timeout in 18
      browser tests, which `1b26d5a1` fixes.
    - `scripts/validate-snapshot-changes.sh`: no markdown snapshot change.
    - html-validate 11.29.0 passed on 171 reports: the demo, the demo with unchanged values, and every TestData plan.
    - `dotnet format --verify-no-changes` passes.
    - Size: the demo is 136,559 bytes (budget 300 KB), and the 1,000-resource size test passes.
    - Demo re-uploaded as artifact 6.
  - **Not checked:** the PR Artifacts preview, which only the maintainer can view. In particular,
    `navigator.clipboard.writeText` in the null-origin frame was never probed. The copy button falls back to
    selecting the text and `execCommand('copy')`, then shows "Ctrl+C". The ARM64 size gate did not run (CI is off
    for the draft PR).
  - **Review #5 focus:**
    1. The script's rules (no storage, cookies, origin or HTML parsing) and its CSP hash.
    2. Whether any filter can hide the verdict or remove content.
    3. That popovers, the tally and the dialog add no copy of a sensitive value (R7, R8).
    4. Id uniqueness of the toolbar, popover and dialog ids.
- **2026-12-20** — Review #5 (Codex `gpt-6.2-sol`, `2698de3b..59c5914a`) returned REWORK with 2 Blocker and 5 Major.
  Six are fixed in three commits ([reviews.md](reviews.md)): `27e6a7d8` (word diff), `12f8cd1c` (filters, search,
  print, contrast) and `80fca7e3` (html-validate). `228b54a7` regenerates the demo, which is 137,564 bytes; it was
  re-uploaded as artifact 6.
  - **Filters (changed):** a filtered parent card no longer hides its matching merged children. It becomes
    `display: contents` and hides only its own parts, using a registered `--filtered` property, `if()` and a
    container style query. The tally is flat.
  - **Open for the maintainer:** Expand all / Collapse all against each card's own toggle; reviews.md gives the
    options.
  - **Checked:**
    - `scripts/test-2x.sh --all`: 3,917 of 3,917 passed.
    - html-validate passed on 171 reports.
    - `scripts/validate-snapshot-changes.sh`: the only snapshot change is the HTML demo, marked.
  - **alpha.2 verdict:** ready from the code side, except two things the maintainer has to do or decide:
    1. View artifact 6 in the PR Artifacts preview. This covers the clipboard in the null-origin frame: the copy
       button shows ✓, or "Ctrl+C" when both the Clipboard API and `execCommand` fail. It also covers the
       filters, popovers, dialog and theme in Edge.
    2. Decide on the open Expand all item.

    Then mark the PR ready for review, so the full CI runs, including the new Playwright install step, the
    html-validate step and the ARM64 size gate.
  - **Next:** §3.7 step 4 (provider views), with review #6 (Antigravity) after it.
- **2026-12-20** — alpha.2 is finished with the maintainer's three decisions (§4): script-driven Expand all, the six
  deviations accepted, and hover popovers. Five commits: `6c3c844a` (Expand all), `f080071b` (popovers),
  `d03ec627` (tests), `a3dc0c65` (docs), `fa2b2039` (demo, 147,242 bytes, re-uploaded as artifact 6).
  - **Expand all / Collapse all:** with scripts, choosing an option sets or clears `open` on every resource card,
    and a click on the checked option applies it again. "As rendered" restores what each card was written with.
    The script marks `<html data-script>`, which turns the CSS override off; without scripts the override is the
    fallback, as before. The scope is the same as the fallback's: the resource cards, not the navigator or the
    large-value sections.
  - **One invoker pattern for every popover:** `interestfor` (hover and keyboard focus) plus `popovertarget` with
    `popovertargetaction="show"`. A local probe in Chromium 143 showed that with the default toggle, hovering and then
    clicking closed the popover again; with `show`, the click keeps it open, and a tap on a touch screen opens it.
    Moving the pointer into the popover keeps it open, so the ID can still be selected.
  - **Built:**
    - Identity chips and 🔗 full-ID buttons open on hover.
    - The findings marker in the row header opens a `popover="hint"` (in the same `<th>`) with rule, severity, tool and
      message, worst first. **Fixed in passing:** the HTML marker showed the least severe finding (`MinBy` on a rank
      where higher is worse); it now shows the most severe, as markdown does.
    - The "large value, shown below" link previews at most 6 lines of 100 text elements (the first lines, or the first
      changed lines), cut by text element; a click still follows the link.
    - `WellKnownPorts` (61 ports) explains the ports in the value of any attribute whose last segment has the word
      `port`/`ports`, including values the formatter shows as `🔌 443`, ranges (first five named, the rest counted)
      and lists. One popover per distinct value, at the end of the document (`PortPopovers`).
  - **Size (R8):** the demo grows by 9,678 bytes (6.6 %). The preview is the only extra copy of large-value text, and
    `HtmlHoverContentTests` holds a 2,000-line value's preview under 1.5 KB.
  - **Tests:** a new `HtmlHoverPopoverTests` class (scripts off: hover for each popover kind, focus and Escape for all
    four, click after hover), a scripts-on Expand all test, and `HtmlHoverContentTests` (port table, a masked port
    is never explained, bounded preview). The existing scripts-off Expand all test covers the fallback. The three
    browser classes passed three runs in a row.
  - **Checked:**
    - `scripts/test-2x.sh --all`: 3,951 of 3,951 passed.
    - html-validate 11.29.0 passed on 171 reports (the demo, the demo with unchanged values, every TestData plan).
    - `scripts/validate-snapshot-changes.sh` passes. The only snapshot change is the HTML demo, and it is marked.
      Regenerating the demo artifacts changed only the "Generated by" line of the markdown files, which were not
      committed: markdown output is unchanged.
    - `dotnet format --verify-no-changes` and markdownlint on this folder pass.
    - The four popover kinds were checked visually in headless Chromium.
  - **Not checked:** the PR Artifacts preview (only the maintainer can view it), so `interestfor` on these
    elements, the clipboard and touch input are untested there. The step 0 probe showed `interestfor` working in
    Edge 159. The ARM64 size gate did not run (CI is off for the draft PR).
  - **Review #6 focus:** R7 for the new popovers (finding messages, port values, previews); whether the preview
    keeps R8 on plans with many large values; whether an `aria-label` on the invoker hides the value from assistive
    technology; and the script's Expand all against the R5 exception.
- **2026-12-20** — Review #6 (Antigravity `gemini-4-neon`, `59c5914a..9fc1ad61`) returned APPROVED with 1 Major,
  4 Minor and 1 Suggestion. All are fixed in `e02c8519` and `8f0395bf`, except the `WordDiff` early stop, which is
  declined with a reason ([reviews.md](reviews.md)). The review found no R7 gap in the new popovers. `afc1b72d` regenerates
  the demo (147,321 bytes; re-uploaded as artifact 6).
  - **Checked:**
    - `scripts/test-2x.sh --all`: 3,959 of 3,959 passed.
    - html-validate passed on 171 reports.
    - The id invariant now resolves every `interestfor`, `popovertarget` and `commandfor` target in every TestData
      report.
    - The 1,000-resource size test, now with a changed 40-line script on every updated VM, stays within 4 MB.
  - **alpha.2 verdict:** ready for the maintainer's preview check. The code side is complete: the three decisions
    are built, and reviews #5 and #6 are fixed. In artifact 6 (PR Artifacts tab, Edge), please check:
    1. Hover and focus on an identity chip, the ⚠️ marker on `min_tls_version` (storage account `logs`), a "large
       value, shown below" link, and a port such as `🔌 8080` (container app) or `🔌 80` and `🔌 443` in the network rules.
    2. View → Expand all, then close one card with its own toggle.
    3. The copy button in the null-origin frame (✓, or "Ctrl+C" when both clipboard paths fail).

    Then mark the PR ready for review, so the full CI runs, including the Playwright install, html-validate and the
    ARM64 size gate.
  - **Next:** §3.7 step 4 (provider views). Review #7 (Codex) comes after it, from `9fc1ad61`.
- **2026-12-20** — §3.7 step 4, AzureRM: survey and design only, with no code yet. The session stopped at 76 % of the
  5-hour usage window, before implementation, to leave a pushed point. This entry is the plan the next session
  carries out.
  - **Scope found:** five markdown views are registered in `AzureRMModule.RegisterResourceRenderers`, which is also the
    list behind the 🚧 notice: `azurerm_role_assignment`, `azurerm_network_security_group`,
    `azurerm_firewall_network_rule_collection`, `azurerm_firewall_application_rule_collection` and
    `azurerm_firewall_policy_rule_collection_group`. Everything else in `Providers/AzureRM` is a factory or a
    parent-child row extractor (DNS records, routes, subnets, APIM, PIM, role management policy). The generic HTML
    view already handles these through `ChildResourcesView`, so they are not part of this step.
  - **What HTML shows today:** the generic view already groups name-matched rules (`rule`, `security_rule`, the
    policy group's collections and their rules) as `rowgroup`s, with collection diffs, port popovers and identity
    popovers. Compared with markdown, it lacks:
    1. The compact one-row-per-rule tables, which show unchanged columns of a changed rule. The model drops
       unchanged rows unless `--show-unchanged-values` is set (`ResourceChangeStage`), so those cells must come from
       the masked state (`change.MaskedResourceChange()`).
    2. The collection header bar (Collection, Priority, Action).
    3. The policy group's collection headings (`🔄 Network rule collection C-to-D — priority 170 → 175, ✅ Allow`)
       and "No rule changes."
    4. The NSG note "N security rules unchanged."
    5. For role assignments, the ordered attribute table, the description paragraph and the ABAC condition section
       (verdict, warnings, changes, summary table, raw condition with referenced IDs). The card also has to open
       when the condition has warnings.

    The summary line of a role assignment is already at parity (`SummaryDetails`).
  - **Design:**
    1. **Extension point (HtmlGeneration, no Providers dependency):** an `IHtmlResourceView` interface (`ResourceType`;
       `Prepare(context, change)` returns `null` to fall back, or parts with the set of claimed
       `AttributeChangeModel`s, a before-table writer, an after-table writer and an optional `Open`). Providers add it
       through a new optional capability, `IHtmlResourceViewProvider`, which `ProviderContributionSet` collects.
       `CompositionRoot.CreateHtmlReportRenderer` passes the views, and the notice set becomes the markdown renderer
       types minus the HTML view types.
       `ResourceView` calls the view. `AttributeTableView` leaves out claimed rows. It also leaves out named elements
       whose subtree has no unclaimed row, because otherwise an empty `➕ rule x` group would remain. It suppresses
       "No attribute changes." when the view wrote something.
    2. **Neutral element table (`Reporting`):** columns are `(Header, Attributes[])`, which is the shape of
       `FirewallPolicyRuleColumn` today. Rows come from `change.NamedElements` for one list path (and parent path).
       The change kind comes from `ExistsBefore`/`ExistsAfter` plus any changed cell or row. Cell tokens are read from
       the masked state at `BeforeSourcePath`/`AfterSourcePath`. A row is claimed when its `ElementPath` is the
       element and its `RelativeName` is a column attribute or lies under one (`protocols[0].port` belongs to
       `protocols`). Large rows are never claimed. A cell whose row is `(known after apply)` shows that row's text.
       Any other element row stays generic, which keeps ADR-013 by construction.
    3. **Move inline structure out of the markdown renderers into neutral AzureRM models (markdown byte-identical):**
       - `FirewallCollectionRendererSupport.GetChangedHeaderAttributes`, `ShouldExcludePath`,
         `TryResolveSingleSideHeading` and `GetVisibleChanges`.
       - The neutral half of `FirewallPolicyRuleCells` (`Columns`, `ReadValues`, `ApplicationProtocol`, `Scalar`,
         `ParsePriority`). `ItemText`, `FormatItems` and `BuildIpGroupItem` stay on the markdown side.
       - `NsgMergedSecurityRulesRenderer.GetMergedSecurityRulesGroup` and `RoleAssignmentRenderer.IsConditionPath`.

       The column sets for network rules, application rules and NSG rules become neutral column lists. The markdown
       factories keep their own matching and string formatting for now. Moving them onto the element table is a
       follow-up that the markdown snapshots guard.
    4. **HTML views (`Providers/AzureRM/Html/`):** one shared rule-table writer. It writes a `<table>` inside a
       focusable, labelled scroll region, `<tr data-change>`, and a Change column with icon and text. Each cell is an
       item list, `del`/`ins` against the other side, formatted by `context.Values.Format(change, attribute, item)`
       and `ValueView.WriteValue` (port and identity popovers). A sensitive token is never formatted. On top of it:
       the header bar as a `<dl>` (claims unchanged `name`/`priority`/`action`, while changed ones stay generic as in
       markdown), the policy group's collection sections with headings, the NSG view (inline `security_rule`; the
       merged-children case is the generic view plus `ChildResourcesView`, as in markdown) and the role assignment
       view. One new component file, `components/rule-table.css`, with `@scope (.rule-table)`.
    5. **Role assignment condition:** `ConditionSectionModel` holds markdown text (`ConditionCellFormatter`,
       `ConditionChangeList`). Give it structured parts (text, code, identity) built from the same data, instead of
       running it through `MarkdownValueDisplayFormatter`. If that is too large for one session, ship the other four
       views first and leave `azurerm_role_assignment` with the notice.
  - **Tests to add:** an HTML snapshot per view, from the unit-test TestData plans `firewall-rule-changes.json`,
    `firewall-policy-rule-collection-group-plan.json`, `nsg-rule-changes.json`, `azurerm-nsg-inline-rules-plan.json`,
    `nsg-with-separate-rule-updates.json`, `role-assignments.json` and `role-assignment-condition-*-plan.json`. Also a
    scripts-off Playwright test for the rule table: scroll region focus, a port popover in a cell, and "changed only"
    hiding unchanged rule rows. The completeness, sentinel-secret, id, html-validate, contrast and R8 checks are
    unchanged. The demo snapshot's "Specialised view not yet available" assertion has to move to a non-AzureRM type.
  - **Checked:** nothing was built. The branch tip is unchanged apart from this entry.
  - **Next:** implement points 1–4 in that order (infrastructure, then network and application collections, then
    NSG, then the policy group), then point 5. Then review #7 (Codex, from `9fc1ad61`).
- **2026-12-20** — §3.7 step 4, AzureRM, first part: three of the five views are built and pushed. The session stopped
  at 97 % of the 5-hour usage window.
  - **Commits:**
    - `de9b51de`: the extension point. It adds `IHtmlResourceView` (with `HtmlResourceViewParts`: claimed rows, a
      writer above and one below the table, `Open`) and `IHtmlResourceViewProvider`, which `CompositionRoot` collects;
      the notice set is now the markdown renderer types minus the HTML view types. It also adds
      `Reporting.Tables.ElementTable` with `ElementTableBuilder` and `HtmlGeneration.Views.ElementTableView`.
      `AttributeTableView` and `NamedRowsView` leave out claimed rows, `FirewallCollectionStructure` is neutral and
      `AttributeChangeDetection` moves to `Reporting.Helpers`.
    - `a77f4b38`: firewall network and application rule collections.
    - `4c5f1b00`: network security groups.
  - **As built (differs from the plan above):**
    1. NSG inline rules have no named elements, because parent-child grouping takes them. On update their rows sit
       in `MergedInlineAttributeChanges`. `ElementTableBuilder.BuildByName` matches the rules by `name` in the masked
       state, as the markdown factory does, and claims rows by their name-keyed path from both row lists.
    2. A cell is compared as a whole. A value that moves between a column's attributes
       (`source_port_range` → `source_port_ranges`) stays unmarked.
    3. `ElementColumn.FormatAs` names the attribute whose formatting a column takes, as markdown does (`protocol`,
       `source_address_prefix`, `destination_ports`). Empty strings are skipped.
    4. The scroll region is a `<section aria-label="… of <address>" tabindex="0">`; html-validate requires a native
       element and a unique label.
    5. Not done: rule attributes without a column (markdown appends them to the description cell) stay generic rows,
       and unchanged ones of a changed rule are not shown. The create table has no Change column, while the markdown
       NSG table has one.
  - **Checked:**
    - `scripts/test-2x.sh --all`: 3,961 of 3,961 passed. One earlier run had 4 browser tests fail under load; they
      passed on the rerun.
    - The markdown snapshots are unchanged.
    - html-validate 11.29.0 passed on 170 reports.
    - `dotnet format --verify-no-changes` passes.
    - New snapshots: `azurerm-firewall-network-rules.html`, `azurerm-nsg-rules.html` and
      `azurerm-nsg-merged-rules.html`. The demo snapshot is updated.
  - **Not done:**
    - The policy rule collection group: build it with `ElementTableBuilder.Build` per collection (`parentPath` = the
      collection's keyed path), using the columns of `FirewallPolicyRuleCells`, which should move to a neutral class.
    - Role assignments (point 5).
    - A scripts-off Playwright test for the rule table.
    - The demo upload and review #7.
  - **Next:** the policy group view, then role assignments, then the Playwright test, the demo upload
    (`gh pr-artifact publish 722 -R oocx/tfplan2md <file>`) and review #7 (Codex, from `9fc1ad61`).

- **2026-12-21** — §3.7 step 4, AzureRM: all five markdown views have an HTML counterpart, and none of them shows the
  "specialised view not yet available" notice any more. The notice remains for AzApi, Azure AD and Azure DevOps.
  - **Commits:**
    - `bfc8a8de`: firewall policy rule collection groups. Each collection gets a heading (kind, name, priority before
      and after, action) and a rule table, or "No rule changes.". The rule columns moved to the neutral
      `FirewallPolicyRuleColumns`, which markdown now reads. Collection and NSG rule tables gained an "Other attributes"
      column for rule fields that have no column. The NSG table shows its Change column on create and delete.
    - `9c839ca2`: the ABAC condition section now uses structured text (`ConditionText`: fixed wording, plan text and
      code). The markdown output is unchanged, and the builder takes format-neutral `ConditionSectionOptions`.
    - `10055c50`: role assignments. Scope, role and principal come first (`HtmlResourceViewParts.RowOrder`). An
      unchanged description is a paragraph. The condition section shows the verdict, warnings, changes, the summary
      table, and the raw condition with its referenced IDs. A warning opens the card. Claimed large rows are not
      repeated below the table.
    - `08e2b7c4`: scripts-off browser tests for rule tables. They cover the changed-only switch, scrolling inside the
      focusable region and port popovers.
    - `8c65869c` and `33c56959`: the regenerated HTML demo and markdown demo artifacts.
    - `eac18769`: the review #7 fixes (see [reviews.md](reviews.md)).
  - **Checked at `eac18769`** (`33c56959` changes only generated headers):
    - `scripts/test-2x.sh --all`: 3,968 of 3,968 passed. Other full runs in this session each had one or two browser
      tests fail under load (`Verdict_IsNeverFiltered`, `ExpandAll_…`); those tests passed alone and on rerun.
    - The markdown snapshots are unchanged.
    - html-validate 11.29.0 passed on 172 reports.
    - `dotnet format --verify-no-changes` passes.
    - Not run: CoverageEnforcer and the Docker category.
    - PR Artifacts: the demo (#6) plus five AzureRM reports (#7–#11).
  - **Known gaps:**
    1. An unmapped `principal_id` shows as a bare ID. Markdown adds the type ("💻 … (Service Principal)") from
       `principal_type`.
    2. A changed description stays a diff row with no paragraph; markdown shows both.
    3. The demo plan has no policy group and no ABAC condition, which is why the extra artifacts were published.
    4. No HTML test yet for an ABAC warning that opens the card, or for a condition update diff.
    5. Markdown shows a rule field that is sensitive only at a moved rule's old position. That bug predates 171 and
       needs its own fix.
    6. At 480 px the code-analysis `table.findings` widens the page. That predates this step.
  - **Next:**
    - The AzApi, Azure AD and Azure DevOps views, in the same way.
    - `MarkdownValueDisplayFormatter` still bridges the generic value formatting and has to go before beta. Role
      assignments now need it only for the generic rows.
    - Review #8 (Antigravity, from `8c65869c`).

- **2026-12-21** — The maintainer's PR Artifacts preview feedback on the AzureRM HTML views is fixed. Markdown output
  is unchanged.
  - **Commits:**
    - `0286ac66` (feedback 3, line breaks): a `<code>` value stays on one line by default. `CodeWrap` marks only a
      value with words longer than 24 characters (`data-wrap="words"`, which breaks between words) and a value with a
      word longer than 48 characters (`data-wrap="long"`, which may break anywhere, preferring `/`, `-` and spaces). A
      no-break space joins an icon to its value. A chip inside a button inside a `<del>` now shows its line-through.
    - `5471d9e8` (feedback 1, 2 and 4):
      - Rule tables claim the rows of blocks nested in a rule, such as an application rule's
        `http_headers["X-Env"]`, and show them in the description cell as `http_headers: X-Env = prod`. Markdown
        appends them to its description cell in the same way, as JSON. A rule's other attributes join that cell too;
        the separate "Other attributes" column is gone, and an attribute that is empty on every rule adds nothing.
      - In rule table cells, an Azure resource ID is one chip with the resource's name (`🆔 ipg-app`). Its popover
        (`interestfor`, `data-print`) holds the readable form (type, resource group, subscription) and the full ID. A
        removed and an added ID with the same name keep the readable form, so a move to another resource group stays
        visible.
      - All rule tables share `RuleTableLayout`, which works from the neutral column headers. The Change column shows
        icons only, with the word as `aria-label` and `title`. Direction and access are merged into one "Access" column
        of icons, and TLS inspection is an icon too. Addresses carry their ports ("Source" = addresses plus a
        `ports` line), the priority header is `<abbr title="Priority">Prio</abbr>`, and Description has a minimum width
        of 14rem and gets the most room. Below 46rem, a container query turns each rule into a card: the change icon
        and name on top, then one labelled line per column, with icon names written out. Print shows icon names.
      - Generic view (beyond AzureRM): a chain of nested blocks that each hold only the next one is one header row
        with a path, `delegation webapp-delegation › service_delegation Microsoft.Web/serverFarms`. Among the TestData
        plans only `azurerm-vnet-separate-subnets-plan.json` changes. A nested block whose rows sit beside others still
        gets its own indented header row.
    - `3a6167a4`: a lone address column reads "Source" or "Destination".
    - `bec63f76` and `aa561086`: the regenerated demo artifacts (the markdown ones changed only in their
      generation header).
    - `3966ab4f`: the review #8 fixes (see [reviews.md](reviews.md)). A collection heading masks a priority or action
      that is sensitive on either side; only labelled rule tables become cards; a ports part keeps its label without
      addresses; and on create an unknown collection priority now shows `(known after apply)`, as in markdown (it was
      left out before).
  - **Decisions made in passing (please confirm or overrule):**
    1. Attribute tables keep the readable form of an Azure resource ID (`IpGroups 🆔 ipg-app in resource group 📁 rg-hub
       of subscription 🔑 …` plus the 🔗 full-ID button). Only rule tables use the compact chip. An attribute row has
       wide Before and After columns for one value, and the readable form shows a change of resource group or
       subscription without hovering. A compact chip there would hide that a scope moved.
    2. Source and destination ports stay visible when they are `*` (`ports ✳️`), for parity with the markdown columns.
    3. The other attributes of a rule move into the Description cell, as in markdown, instead of their own column.
  - **Spec:** §2.6 now lists the two later ideas: role permissions in a popover (with an R10 size estimate of
    80–150 KB compressed and 0.6–1.3 MB raw), and server-side syntax highlighting of JSON- and XML-like large values.
  - **Checked at `3966ab4f`:**
    - `scripts/test-2x.sh --all`: 3,978 of 3,978 passed. The earlier full runs in this session each had one or two
      of the known load-flaky browser tests fail (`Verdict_IsNeverFiltered`, `ExpandAll_…`); those passed when
      `HtmlInteractivityTests` ran alone.
    - The markdown snapshots are unchanged.
    - New browser tests: `RuleTable_BecomesCardsOnANarrowScreen_AndItsPortsExplainThemselves` (replaces the scroll
      test, since a narrow table is now cards), `NsgRuleTable_FitsThePreviewWidth_WithIconsAndAWideDescription` (1000
      px: no scrolling, icon names, ports with addresses, Description widest), and
      `ShortValues_NeverBreakInsideThemselves` at 480, 760 and 1000 px over the demo, the NSG plan and the policy group
      plan (every `code` without `data-wrap` is one line box).
    - The completeness sweep counts an icon's accessible name as its text.
    - html-validate 11.29.0 passed on 172 reports.
    - `dotnet format --verify-no-changes` passes.
    - The demo is 146,543 bytes (R8: 300 KB).
    - PR Artifacts #6–#11 are re-published under the same names, from `3966ab4f`.
    - Not run: CoverageEnforcer and the Docker category.
  - **Please recheck in the preview:**
    1. #7, the policy group `a_to_b`: there are no tree rows above the tables, and `web-out` shows `http_headers` in
       its description. The IP group chips open their details on hover or focus, and `ipg-old-a`/`ipg-old-b` are
       struck through.
    2. #9, the NSG `app`: in the default (not full-screen) preview, the table fits without scrolling, IPs and
       `Inbound`/`Allow` no longer break, and Description is the widest column. Narrow the window below about 750 px
       to see the cards.
    3. #8, the firewall collections, and #6, the demo's firewall and NSG cards: the same layout.
    4. Whether merging direction and access into one "Access" icon column reads well, or whether you prefer two
       columns.
  - **Review #8** (Antigravity `gemini-4-neon`, `8c65869c..bec63f76`): REWORK with 1 Blocker, 3 Major, 2 Minor and 1
    Suggestion. Everything is fixed except splitting the two long files, which is left for a refactoring commit
    before beta ([reviews.md](reviews.md)).
  - **Next:**
    - The maintainer rechecks the list above in the preview and confirms or overrules the three decisions.
    - Then the AzApi, Azure AD and Azure DevOps views, using `RuleTableLayout` and the compact ID chip where they have
      rule-like tables.
    - Review #9 (Codex `gpt-6.2-sol`, from `bec63f76`).

- **2026-12-21** — Second round of the maintainer's preview feedback on the rule tables is fixed. Markdown output is
  unchanged.
  - **Commits:**
    - `985ee81b`:
      - Values known only after apply are compact chips everywhere in HTML: attribute tables, rule tables, collection
        headings, outputs and action configs. A value without a reference is `⏳ known after apply`. A value with one
        shows the reference's short name, `⏳ new_a` for `azurerm_ip_group.new_a`. The short name drops the resource
        type, `data.`, `module.<name>.`, `var.`, `local.` and `each.`. Its button opens a popover (`interestfor`,
        `data-print`) with `Known after apply: azurerm_ip_group.new_a`, and its accessible name is
        `new_a, known after apply, show reference`. Without a resource frame, the chip spells the reference out.
      - The readable Azure ID in HTML drops `in resource group`, `of subscription` and `in subscription`, giving
        `IpGroups 🆔 ipg-app 📁 rg-hub 🔑 …`. In such a value, every 📁 and 🔑 icon is a `span role="img"` whose name
        ("Resource group", "Subscription") is its `aria-label` and `title`. A resolved subscription's button reads
        `Subscription Production, show ID`. This applies to attribute tables, summary lines and the ID popovers
        (`ScopeParts`).
      - It also carried a first port layout (one "Protocol / Ports" column), which was never published to the preview.
        The maintainer chose option B from four rendered options instead, and `206d5b6f` replaced it.
    - `206d5b6f`, option B:
      - The protocol stands alone. Source ports and destination ports each get their own column beside their addresses,
        and each pair shares one header (`Source`, `Destination`) through `colspan="2"`.
      - Cards label the lines `Source ports` and `Destination ports`. Card labels are now 9rem wide, so
        `Destination ports` fits.
      - The Change header text is visually hidden but still read by screen readers.
      - Rule table cells have 0.45rem inline padding, and Description has a minimum width of 11rem (it was 14rem).
      - Port cells are styled by their card label (`td[data-label$=" ports"]`), not by a style attribute. The attribute
        pushed the 1,000-resource plan 3.7 KB over its 4 MiB budget.
    - `9b2c1820`: the regenerated demo artifacts. The markdown ones changed only in their generation header.
  - **Decisions:** the three decisions of the previous entry are confirmed, together with option B (see §4).
  - **Checked at `206d5b6f` (`9b2c1820` changes only generated files):**
    - `scripts/test-2x.sh --all` at `9b2c1820`: 3,979 of 3,980 passed. The one failure was the known load-flaky
      `ExpandAll_…` (`TargetClosedException`), and `HtmlInteractivityTests` passed 34 of 34 alone. An earlier full run
      lost its shared browser partway through: 24 browser tests failed with `TargetClosedException`, and none of them
      failed on an assertion.
    - The markdown snapshots are unchanged.
    - Browser tests:
      - `NsgRuleTable_FitsThePreviewWidth_WithIconsAndAWideDescription`: at 1000 px, no scrolling, `Source` and
        `Destination` span two columns each, both port columns exist, the Change header is hidden but read, and
        Description is the widest column.
      - `NsgRuleCard_NamesItsPortLines_AndItsLabelsFit`: at 480 px, the cards have `Source ports` and
        `Destination ports` lines, and no label overlaps its value.
      - `KnownAfterApply_IsAChip_WhosePopoverHoldsTheReference`.
      - `ShortValues_NeverBreakInsideThemselves` at 480, 760 and 1000 px, and both print cases, pass unchanged.
    - Measured at 1000 px, every rule table of the NSG, firewall collection and policy group reports fits without
      scrolling.
    - html-validate 11.29.0 passed on 172 reports.
    - `dotnet format --verify-no-changes` passes.
    - The demo is 148,079 bytes (R8: 300 KB).
    - PR Artifacts #6–#11 are re-published under the same names.
    - Not run: CoverageEnforcer and the Docker category.
  - **Known gaps:**
    1. With a principal mapping, a known-after-apply identity label (`📍 Corporate egress (known after apply: id of
       msgraph_resource.named_location[0])`, from `KnownAfterApplyIdentityLabels`) is still the long text. It is a
       display value, not a placeholder.
    2. In an NSG rule, a wildcard source address and a wildcard source port are two `✳️` chips side by side under one
       `Source` header. Only the card labels and the column position tell them apart.
  - **Please recheck in the preview:**
    1. #9, the NSG `app`, at the default preview width:
       - Protocol stands alone.
       - `Source` and `Destination` each span addresses and ports.
       - The Change column has no header text.
       - Nothing scrolls.
       - Below about 750 px, the cards show `Source ports` and `Destination ports` lines.
    2. #7, the policy group `a_to_b`:
       - The new IP groups are `⏳ new_a` and `⏳ new_b` chips, and hovering or focusing one shows the reference.
       - The ID popovers read `IpGroups 🆔 ipg-app 📁 rg-hub 🔑 …`, and hovering an icon names it.
    3. #8, the firewall collections:
       - Ports sit beside the destination under `Destination`.
    4. #6, the demo:
       - The role assignment scopes read `📁 rg-tfplan2md-demo 🔑 Production`.
       - Any `⏳ known after apply` values look right.
  - **Next:**
    - The AzApi, Azure AD and Azure DevOps views.
    - Review #9 (Codex `gpt-6.2-sol`, from `bec63f76`) after the next provider step.

- **2026-12-21** — §3.7 step 4, AzApi: `azapi_resource`, `azapi_update_resource` and `azapi_output_values` have HTML views on
  create, update, replace and delete. The "specialised view not yet available" notice remains for Azure AD and Azure DevOps.
  - **Commits:**
    - `4e77eabb`: the views. Unchanged type (with API version), name, parent and location are facts above the table, with a
      link to the API documentation. `body`, `sensitive_body`, `output` and `sensitive_output` have a section each: rows that
      share a path form a group, lists of simple objects are tables, large values follow the table, JSON text payloads are
      read as objects. The ABAC condition uses the section of the AzureRM role assignment view, now shared. The neutral
      model is `AzApiFacts` and `AzApiPayload` (architecture.md §3.4); no new use of `MarkdownValueDisplayFormatter`.
    - `ddc9a398`: the review #9 fixes ([reviews.md](reviews.md)). `8d1a0317`: the demo artifacts.
  - **Checked:**
    - `scripts/test-2x.sh --all` on the code of `ddc9a398`: 4,011 of 4,022 passed. All 11 failures were browser tests, with
      Playwright protocol errors after Chromium stopped. The three browser classes alone then passed 52 of 52. Two earlier
      full runs failed the same way (38 and 9 browser tests). An export of the untouched `af787ab2` also failed (3 browser
      tests, same errors), so the cause is older than this step; it was not found.
    - No markdown snapshot changed. The markdown of the 37 azapi plans in `TestData` and `examples` equals the output before
      this step, except the "Generated by" line. So do the regenerated markdown demo artifacts.
    - `HtmlReportInvariantTests.AzApiViewSecrets_NeverReachHtml` (18 resources, with and without
      `--show-unchanged-values`): body paths, `sensitive_body`, `output`, a mark on one side only, moved list objects, large
      values, JSON text, metadata, tags, the condition and its version.
    - `AzApiViews_NeedNoSidewaysScrolling` at 480 and 1000 px. Screenshots at 1000 px and 480 px, in light and dark.
    - html-validate 11.29.0 passed on 174 reports. `dotnet format --verify-no-changes` passed in the commit hook.
    - The demo is 148,258 bytes (R8: 300 KB). The 1,000-resource test passes its 4 MiB budget.
    - PR Artifacts: #6 (demo) is updated, #12 to #15 are new.
    - Not run: CoverageEnforcer, the Docker category, the NativeAOT build.
  - **Shared layout changes that also affect other views:** in a narrow rule card, a value that does not fit beside its label
    moves below it; in a narrow attribute table, names use the whole width; a resource whose only other attributes are tags
    has no empty attribute table.
  - **Decided in passing, please confirm:**
    1. `sensitive_body` and `sensitive_output` are always hidden in HTML, also where Terraform sets no mark. Their paths use
       positions (`secrets[0].value`), because a name can be a secret. Markdown shows unmarked values.
    2. The documentation link opens a new tab. It is the only external link of the report (R4 is adjusted).
    3. A changed group shows only its changed rows. Markdown also shows the unchanged ones.
    4. A list becomes a table from 3 values, with at most 7 columns, and only when it fits about 1000 px.
  - **Known gaps:**
    1. **Markdown leak, not fixed here because markdown must stay identical:** for azapi resources, markdown shows a
       `conditionVersion` that Terraform marks sensitive, and the value of a list object that is marked only at its old
       position when the object moves. Reproduce with `TestData/Html/azapi-view-secrets-plan.json` (`SENTINEL-171-AZAPI-VERSION`,
       `-VERSION-ONLY`, `-MOVED`).
    2. In a JSON text body, a list of plain values has one row per item (`addressPrefixes[0]`), and list objects are matched
       by position. Object bodies show one row and match by name.
    3. The demo's firewall application rule table is 38 px too wide at 1000 px (962 of 924 px). It was before this step.
    4. `scripts/update-test-snapshots.sh` regenerates only the markdown snapshots.
  - **Please recheck in the preview:**
    1. #12 `azapi-resources.html`: `web` (changed API version, `siteConfig` group, `appSettings` table), `nsg` (seven columns
       at the default width), `policy` (large value), `deployer` (condition), `account` (replacement, hidden
       `sensitive_body`).
    2. #13 `azapi-masked-values.html`: every hidden value reads `(sensitive)`, and the tables stay readable.
    3. #14 `azapi-large-values.html` and #15 `azapi-output-values.html`: the large values, and the output beside the body.
    4. #6, the demo: the container app.
  - **Next:** the Azure AD and MsGraph views, then Azure DevOps. Review #10 (Antigravity) from `4e77eabb`.

- **2026-12-21** — Maintainer feedback on the AzApi preview:
  - **Facts above the tables** (azapi resources and firewall rule collections): one aligned line per fact with quiet labels.
    The API reference is on the line of the type. The values sat too low because the 🔗 button had its box outside table
    cells; it has none in the facts now. Test: `ResourceFacts_ValuesAlignWithTheirLabels`.
  - **Full view of a large value:** a "Wrap lines" checkbox, off by default, for that value only, without scripts. Test:
    `FullView_WrapLines_FitsLongLinesIntoTheDialog`.
  - **Checked:** `scripts/test-2x.sh --all` 4,023 of 4,024 (`ExpandAll_…`, the known flaky one); the browser classes alone 54 of
    54; html-validate on 174 reports; the markdown of the 37 azapi plans is unchanged. The demo is 148,813 bytes.
  - **Decided by the maintainer:** HTML has no rule of its own for `sensitive_body` and `sensitive_output`; Terraform's marks
    decide in both formats. This supersedes item 1 of "Decided in passing" in the entry above. `AzApiSecretPolicy` is
    removed. Reason, from the azapi provider and Terraform sources (`main`, 2026-12-21): `sensitive_body` is write-only, so
    Terraform requires it to be null in every plan. `sensitive_output` exists only on `azapi_resource_action`, where the
    schema marks it sensitive, and Terraform copies that mark into the plan. Only hand-made test data had unmarked values.
    The test plans now look like real plans; a change of the secret shows as `sensitive_body_version`.
    Checked: `scripts/test-2x.sh --all` 4,010 of 4,023, all 13 failures browser tests; the browser classes alone 54 of 54;
    html-validate on 174 reports; the markdown of the 37 azapi plans is unchanged.

- **2026-12-21** — Maintainer feedback on the cards:
  - The address line (with its copy button) and the "Attributes" caption are removed from every card. The module heading has
    the module path and the card header has the type, name and instance key, so no information is lost. The table keeps the
    name for screen readers (`aria-label`). Copy buttons remain on full IDs.
  - A card that would now be empty says "No attributes." Test: `CardHeaders_IdentifyEveryInstance`.
  - **Checked:** `scripts/test-2x.sh --all` 4,023 of 4,024 (`Verdict_IsNeverFiltered`, known flaky); the browser classes alone
    54 of 54; html-validate on 174 reports; the markdown of the 37 azapi plans is unchanged. The demo is 145,007 bytes.

- **2026-12-21** — §3.7 step 4, Azure AD and MsGraph: all eleven resource types have HTML views and no longer show the
  "specialised view not yet available" notice. Commits `778eddfa` (payload model to neutral namespaces), `c192b550`
  (views), `2b6ced6b` (review #10 fixes), demos `83f5e47d` and `e9eb098f`.
  - **Gap check:** summary lines, formatted values, app role names and the identifier legend were already at parity. The
    built-in data has app role names but no descriptions. Missing were: a member table for `azuread_group` (markdown's
    joins inline and separate members; HTML showed raw lists), a readable MsGraph body (HTML had long flat paths) and
    "Provider settings" (HTML showed unchanged settings with a struck-through "Before", which read as a change). The other
    eight azuread types keep the generic card.
  - **Review #10:** REWORK, all findings valid and fixed except the file length Minor ([reviews.md](reviews.md)). The
    Blocker was a lost removed member when another member was known only after apply.
  - **Checked:** `scripts/test-2x.sh --all` 4,041 of 4,045 after the review fixes; the four failures were Chromium
    closing (`TargetClosedException`, protocol error), and the browser classes alone passed 57 of 57. html-validate
    11.29.0 passed on 179 reports, `dotnet format --verify-no-changes` is clean, the demo is 148,729 bytes and the
    1,000-resource size test passes. Markdown snapshots are unchanged; the demo markdown changed only in its header.
    Screenshots at 1,000 and 480 px, light and dark. Not run: Docker, NativeAOT, CoverageEnforcer.
  - **Decided in passing, to confirm:**
    1. The member table sits above the membership resources' own cards, which stay.
    2. A mapped member ID that is no GUID shows its name; markdown's member table shows the ID. With `--no-resolve-guids`
       the row shows name and ID.
    3. A changed group member list with an element known only after apply stays in the attribute table.
    4. MsGraph provider settings are facts below the body; a changed setting stays in the attribute table. Graph bodies
       keep a `properties.` prefix.
  - **Known gaps** (in markdown too unless said; not fixed because markdown must stay identical):
    1. `azuread_directory_role_assignment` summary reads `role_definition_id` instead of `role_id` and ends with "→".
    2. The delegated permission grant summary shows "🎯 (unknown)" (reads `resource_object_id`).
    3. An app role assignment with a principal known after apply shows "👤 (unknown)".
    4. The group member count shows members that the mapping resolves as ❓.
    5. On create, an unknown attribute absent from `after` has no row.
    6. HTML only: the drift section resolves no names or icons, for any provider.
    7. At 480 px the identifier legend and the summary's type table overflow slightly (as before this step).
  - **Please recheck in the preview:**
    1. #16 `azuread-resources.html`: users with a hidden password, the `platform` group's member table, the hidden member
       list, app role assignments.
    2. #17 `msgraph-resources.html`: body tables, `appRoles`, hidden values, Provider settings.
    3. #18 `msgraph-conditional-access.html`: long role and application lists, a member known after apply.
    4. #6, the demo.
  - **Next:** the Azure DevOps views. Review #11 (Codex) from `83f5e47d`.
- **2026-12-22** — §3.7 step 4, Azure DevOps: the last provider views are built. No resource of any provider shows the
  "specialised view not yet available" notice, and its code is removed. Commits `d82a4209` (views), `5c5e1d42`
  (duplicated `data-wrap`, also in the Azure AD member table), `b1f418f7` (demo) and `02598551` (review #11 fixes).
  - **Gap check:** variable groups and build definitions showed generic rows without the variables, Key Vault and block
    tables; groups and teams had no member or administrator table; membership resources showed raw descriptors. A real
    plan marks the whole `variable` set sensitive, so HTML hid every variable while markdown shows those that are no
    secret. User entitlements and the other types were already at parity and keep the generic card.
  - **Review #11:** REWORK, 1 Blocker and 3 Major, all valid and fixed ([reviews.md](reviews.md)).
  - **Checked:** after the review fixes `scripts/test-2x.sh --all` 4,037 of 4,056; all 19 failures were browser tests
    after Chromium died, and the browser classes alone passed 57 of 57. html-validate 11.29.0 passed on 186 reports,
    `dotnet format --verify-no-changes` is clean, the demo is 149,105 bytes and the 1,000-resource size test passes.
    Markdown snapshots are unchanged; the demo markdown changed only in its header. Screenshots at 1,000 and 480 px,
    light and dark, with and without a mapping and with `--no-resolve-guids`. Not run: Docker, NativeAOT (so the binary
    size gate), CoverageEnforcer.
  - **Decided in passing, to confirm:**
    1. HTML shows the variables that are no secret although Terraform marks the whole `variable` set, as markdown does
       (issue 167, decision D2). The generic rows hid them before.
    2. A changed build definition block stays as rows in the attribute table; only created, deleted and unchanged blocks
       are facts.
    3. With members known only after apply, an updated membership resource adds nothing to the group's member table.
    4. A variable's large value shows in its cell when the generic secret rule hides the row by its position.
  - **Known gaps:**
    1. Markdown (not changed here; no secret is shown): when only the `secret_value` of a build definition variable
       changes, the summary line names the variable but no table shows it. Proposed as a separate fix.
    2. At 480 px the identifier legend and the outputs table make the example reports scroll sideways by about 320 px,
       as before this step.
    3. §2.4 still open: output values are not formatted, and drifted IDs are not resolved to names
       ([specification.md](specification.md)).
  - **Please recheck in the preview:**
    1. #19 `azuredevops-variable-groups.html`: secret variables, a replaced group, Key Vault.
    2. #20 `azuredevops-build-definitions.html`: variables, the trigger, schedule and repository facts.
    3. #21 `azuredevops-groups-and-teams.html`: member and administrator tables with long descriptors.
    4. #22 `azuredevops-user-entitlements.html`; #6, the demo.
  - **Next:** beta preparation (§3.7 step 5). Review #12 (Antigravity) from `02598551`.
- **2026-12-22** — Beta preparation, parity (§3.7 step 5, first session): the markdown value bridge is gone, §2.4 has no
  open line, and the small gaps are fixed or listed. Markdown output is unchanged.
  - **Commits:** `dee810b1` (formatters return parts), `f0abf1ab` (outputs and drift), `0b51157f` (small gaps), `c812e467`
    (element table files split, no output changes), `82a75570` and `8e16b54c` (snapshot, ABAC tests), `d9d05c6e`
    (review #12 fixes), and the demo artifacts.
  - **Built:**
    - `MarkupDisplayParser` and `MarkdownValueDisplayFormatter` are deleted. The value formatters return parts, and
      `DisplayValueMarkdown` alone writes them as markdown (architecture.md §3.4).
    - Output values have icons, readable resource IDs with a full-ID popover, and resolved names. Drifted resources show
      their name, and drifted IDs resolve to names with a legend, for every provider.
    - An unmapped principal of a role assignment shows its type. A value known only after apply that names a resource is a
      compact chip (`⏳ vnet-new`) with the reference in its popover.
    - Below 36rem, the outputs, findings, plan input and summary tables and the identifier legend stack their cells. Rule
      tables use less padding at the default preview width.
  - **Checked:**
    - Markdown: every plan in `TestData` and `examples` (195), each plain, with all mappings, with `--no-resolve-guids`, and
      with `--render-target github --show-unchanged-values`: 780 runs without the
      "Generated by" line, 0 differences from `8914d0bb`.
    - HTML, same runs: 65 files differ in content. The kinds: formatted outputs; drift names and legends; principal types;
      known-after-apply chips; one placeholder for a drifted collection masked on one side; a popover for a role
      management policy scope "Tenant … root"; a name with `|` gets its icon; no empty code boxes in the summary of a role
      assignment without principal or scope. The rest is markup classes and the stylesheet.
    - Nothing widens the page at 480 and 1000 px (all 195 reports, all cards open; 42 did at 480 px before). Screenshots at
      both widths, light and dark.
    - html-validate 11.29.0 passed on 585 reports. The demo is 150,049 bytes (R8: 300,000). The 1,000-resource plan is
      4,111,060 bytes of 4,194,304: **98 % of the budget**, so the next change that adds markup per resource can break it.
    - After the review fixes, `scripts/test-2x.sh --all`: 4,073 of 4,075 passed. The two failures were browser tests after Chromium died, and
      the browser classes alone passed 63 of 63. `dotnet format --verify-no-changes` is clean.
    - Not run: Docker, NativeAOT (so the binary size gate), CoverageEnforcer, the PR Artifacts preview itself.
  - **Decided in passing, to confirm:**
    1. A changed role assignment description stays a diff row without markdown's extra paragraph: the row shows both texts.
    2. A drifted collection that is sensitive on one side hides both sides.
    3. Two identities with the same name show their IDs in the drift list and also have the ID popover.
    4. At the narrow width the summary and the findings show no column headers; severity, tool, attribute, finding and
       remediation keep their order.
    5. An updated output that Terraform marks sensitive only before the change shows its new value, as markdown does.
  - **Known gaps of all entries above, checked against the code:**
    - *Fixed before this step:* semantic icons, readable IDs and names (`5107536a` and later); Terraform 1.15 action details;
      summary lines; "Common solutions"; html-validate; rule attributes without a column; the policy group, role assignment,
      AzApi, Azure AD, MsGraph and Azure DevOps views; tints with literal alpha.
    - *Fixed now:* the bridge; outputs; drift names; unmapped principal type; known-after-apply identity label; page
      overflow at 480 px (findings, legend, outputs, summary and, not listed before, plan inputs); the demo's application
      rule table at 1000 px; HTML tests for an ABAC warning that opens the card and for a condition diff; outdated remarks
      about missing views.
    - *Accepted:* the description row (above); two `✳️` chips under one `Source` header of an NSG rule; list items of a JSON
      text body have one row each and match by position; the demo has no policy group and no ABAC condition (artifacts #7,
      #10 and #11 show them); two NSG test plans with long names scroll inside their own table at 1000 px.
    - *Open, HTML and repository:* `scripts/update-test-snapshots.sh` regenerates only markdown snapshots;
      `AzApiJsonTextExpander.cs` (324 lines) and `JsonPayloadListTableBuilder.cs` (356) are above the 300-line guideline.
    - *Open, both formats or markdown only (1.x fixes):* sensitive AzApi values in markdown (own task); a rule field that is
      sensitive only at a moved rule's old position (markdown); the Azure AD summary lines (directory role assignment,
      delegated permission grant, app role assignment, member count; own task); no row for an attribute that is unknown and
      absent from `after` on create; only a changed `secret_value` of a build definition variable is in no markdown table.
  - **Please recheck in the preview:**
    1. #23 `outputs-with-readable-ids.html` (new): output icons, readable IDs and the 🔗 popovers.
    2. #18 `msgraph-conditional-access.html`: the drift section with a resolved name and its legend.
    3. #10 and #11, the role assignment conditions: the principal type.
    4. #6, the demo, also in a narrow window: summary, findings, plan inputs, application rules.
    5. #7 to #9: the slightly tighter rule tables.
  - **Review #12:** REWORK, 1 Blocker (missing snapshot token) and 1 Major (a principal named only by the plan lost its
    name), all valid and fixed in `d9d05c6e` ([reviews.md](reviews.md)). It found no markdown difference and no leaked value.
  - **Next:** release readiness, the second beta session (§4, 2026-12-22). Review #13 (Codex) from `d9d05c6e` follows it.
- **2026-12-22 — Beta preparation, release readiness (§3.7 step 5, session 2).** The branch is ready for `2.0.0-beta.1`:
  full CI passed on `77ed33c2`. Nothing is published, tagged or versioned. Markdown output is
  unchanged: 195 plans with unchanged values shown, 0 differences between `f601704e` and `d3518142`.
  - **Commits:** `40f4d1dd` (Chromium in tests), `942aa80b` (release notes range), `40943ccf` and `3edc6eeb`
    (`scripts/prerelease-2x.sh`), `36881a64` (smaller reports), `f601704e` (docs, website), `6410ca3a` (filter test),
    `355c5d48` (demo), `78af6267` (review #13), `632ad154`, `dadcf6a2` and `77ed33c2` (CI), `d3518142` (smaller binary).
  - **CI:** [run 51089457443](https://github.com/oocx/tfplan2md/actions/runs/51089457443) on `77ed33c2`. Every job ran, none
    was skipped: change detection, website, build and test (4,056 of 4,056 tests, coverage, 176 reports valid in
    html-validate, no vulnerable packages), test image, guardrails, formatting, ARM64 image (1,987,272 bytes), smoke tests,
    20 Docker tests. UAT artifact validation and CodeQL passed too. The PR is a draft again.
  - **CI runs before it, and what they found:**
    1. [51073495138](https://github.com/oocx/tfplan2md/actions/runs/51073495138) failed: the ARM64 image had 2,013,272 bytes
       (limit 2,010,000), and `ubuntu-latest` is now Ubuntu 26.04, for which Playwright 1.57 has no Chromium. The browser
       test jobs now use `ubuntu-24.04`.
    2. 51077243209 was cancelled by the empty draft run 51077243897, which still showed `Validate PR` as passed. Draft and
       ready runs now have separate concurrency groups; the safe order is in [workflow.md](workflow.md) §1.1.
    3. [51082388042](https://github.com/oocx/tfplan2md/actions/runs/51082388042) failed in the HTML validation step:
       html-validate 11.29.0 does not run on Node 20. The job now uses Node 24.
  - **Chromium in full test runs:** it never crashed. TUnit ties the after-session hook to every test's timeout. When the
    1,000-resource test ran longer than the 10 s timeout under load, the hook closed the shared browser, and the browser
    tests open at that moment failed (`Verdict_IsNeverFiltered`, `ExpandAll_…`; no fault of their own). The browser now
    closes when the process ends, and an architecture test forbids such hooks. Three full runs in a row passed 4,076 of 4,076.
  - **Report size:** the 1,000-resource plan went from 4,111,060 to 3,810,619 bytes, 9.1 % below the budget (the goal was
    about 10 %). 140 reports at two widths, light and dark: same text, links and accessibility tree; pixels equal except for
    rasterisation noise. The demo is 139,552 bytes.
  - **Binary size:** the CI's ARM64 image is 1,987,272 bytes; 1.x ended at 1,734,804, so 2.0 adds 252,468 (R10 allows about
    250,000). Locally on amd64: 1,900,762 for 1.54.2, 2,183,897 now. `d3518142` saved 32,257 bytes there by replacing value
    tuples in queries and a dictionary sorted by number, which each compile their own copy of the framework's generic code;
    all 140 compared reports stayed byte-identical. The largest contributors to the growth before that commit, unpacked:
    report model and markdown code 372 KB, type and object data 298 KB, HTML views 183 KB, generic framework code 153 KB,
    strings with the stylesheet 117 KB. No run-time regular expression, `JsonSerializer` or Brotli came in.
  - **Release pipeline, checked for the tag `v2.0.0-beta.1`:** the tag runs `release.yml` from the tagged commit. A version
    with `-` becomes a GitHub pre-release, not "Latest"; Docker gets only the tag `2.0.0-beta.1`; Homebrew is skipped; the
    website and `CHANGELOG.md` are not touched. A release commit must not contain `[skip ci]`, because that also skips the
    tag's run; the script leaves it out. If a release job fails, use "Re-run failed jobs": a manual start would build `main`.
  - **Previews:** #6 to #23 are re-published under their names; their visible text is unchanged.
  - **Review #13 (Codex):** REWORK, 1 Blocker and 4 Major; four fixed, one rejected with reasons ([reviews.md](reviews.md)).
    Review #14 (Antigravity) starts from `3edc6eeb`; it has not seen the CI fixes and `d3518142`.
  - **To decide (maintainer):**
    1. The final binary limit: decided on 2026-12-22, 2,200,000 bytes (§4).
    2. Publishing `2.0.0-beta.1`. The command is `scripts/prerelease-2x.sh 2.0.0-beta.1 --push`; without `--push` it only checks,
       and all its checks pass on `77ed33c2`.
    3. The `--exclude-pre-releases` line of `942aa80b` also has to reach `main` before the first 1.x release after the
       beta. Without it, that release takes `v2.0.0-beta.1` as its previous version.
    4. The breaking changes listed in §2.7 are still marked "candidates, to be confirmed".
  - **Not verified:** attestation and SLSA provenance for a tag that is not on `main`; publishing PR Artifacts with a
    workflow's `GITHUB_TOKEN`.
  - **Known gaps:** `AzApiJsonTextExpander.cs` (324 lines) and `JsonPayloadListTableBuilder.cs` (356) are above the 300-line
    guideline; the 1,000-resource test can take longer than 10 s on a busy machine. The open 1.x markdown issues of the entry above are unchanged.
  - **After the limit decision:** `4de81894` sets the limit. Its CI run
    [51092422242](https://github.com/oocx/tfplan2md/actions/runs/51092422242) failed: two browser tests reached their 60 s
    timeout on a slow runner, because they started Chromium beside the tests that render every plan. `1fc626f0` runs the
    browser tests as their own group (slowest one on four cores: 1.7 s, before 17 s).
    [Run 51095720906](https://github.com/oocx/tfplan2md/actions/runs/51095720906) on `1fc626f0` passed with every job run:
    4,056 tests, ARM64 image 1,987,272 bytes. The fix of decision 3 is proposed for `main` in
    [oocx/tfplan2md#723](https://github.com/oocx/tfplan2md/pull/723).
  - **Next:** the decisions above, then the beta.
- **2026-12-23** — `main` (1.54.3, `772e980f`) is merged, and the HTML report follows the rule of 173: a sensitive value is
  hidden only in the state that marks it (§4). `8ecb46bc` is the merge, `6cec2ac6` the HTML rule.
  - **One set of rules for both formats:** the shared model masks each side, and HTML only shows what it gets. The HTML
    rules that hid both sides or decided by position are gone, and so is the Azure DevOps secret policy
    (`IAttributeSecretPolicy`). JSON inside a text body of an AzApi resource gets the marks of equal values too.
  - **Checked:** the markdown of 224 plans in four modes (plain, all mappings, `--no-resolve-guids`, GitHub target with
    unchanged values; 896 reports) is the same as that of 1.54.3. The HTML of the same runs differs from the branch before
    the merge only for the plans with sensitive values. `scripts/test-2x.sh --all`: 4,196 of 4,196 passed. All 896 HTML
    reports pass html-validate 11.29.0. The demo has 139,552 bytes.
  - **Tests in both directions:** `MovedValueInvariantTests` also renders HTML, `HtmlReportInvariantTests` checks that every
    `OPEN…` value of the secrets plans is visible and no `SENTINEL…` value appears.
  - **Review #14 (Antigravity):** REWORK, 1 Blocker, 1 Major, 2 Minor, all valid ([reviews.md](reviews.md)). It also covered
    `1d94fdc1` from `main`, which was released without a review. `31909d09` fixes the HTML findings; the markdown stays the
    same as that of 1.54.3 (checked again, 896 reports). `8d1eb78e` makes `MovedValueInvariantTests` cheaper: with code
    coverage it kept the thread pool busy, and tests that start a process reached their timeout.
  - **Final checks on `8d1eb78e`:** `scripts/test-2x.sh --all` 4,199 of 4,199; the Docker tests 20 of 20 against a freshly
    built image; `dotnet format` clean; coverage 95.94 % of lines and 88.73 % of branches. A 1,000-resource plan gives
    3,810,619 bytes of 4,194,304. The Docker tests reuse an existing `tfplan2md-test` image, so build it with
    `scripts/prepare-test-image.sh --force` first.
  - **CI:** [run 51388245636](https://github.com/oocx/tfplan2md/actions/runs/51388245636) on `0d47514c` passed with every
    job run. Native ARM64 image: 2,002,260 bytes of 2,200,000.
  - **Previews:** #13 `azapi-masked-values.html`, #16 `azuread-resources.html` and #17 `msgraph-resources.html` are
    re-published. The text of the others is unchanged.
  - **Known gaps, all also in 1.54.3:**
    1. Markdown leak: when an AzApi body is JSON text and only the new state marks it, the "Before" column shows secret values
       that did not change. HTML hides them. It needs a fix on `main`.
    2. Two variables with the same name in a variable group end the run with "Argument_AddingDuplicateWithKey".
  - **To decide (maintainer):** whether gap 1 is fixed before the beta, and publishing. The command is
    `scripts/prerelease-2x.sh 2.0.0-beta.1 --push`; the dry run passes.
  - **Next:** the beta. Review #15 (Codex) starts from `31909d09`.
- **2026-12-23** — `main` (1.54.4, `67f36d6f`) is merged as `db5ded41`; the demos are regenerated in `48f77476`. 1.54.4 fixes both known gaps
  of the entry above ([PR 726](https://github.com/oocx/tfplan2md/pull/726), `docs/issues/174-json-text-leak-and-duplicate-variables/`):
  unchanged secrets in AzApi JSON text, and the crash on variables with the same name.
  - **HTML:** `AzApiJsonTextExpander` uses the marks that the shared step now sets inside JSON text; its own step is gone.
    `AzureDevOpsVariableTable` pairs variables with `AzureDevOpsVariableMatches`, so each variable of a repeated name has its own
    row. When such a name has a value known only after apply, the generic table shows the variables.
  - **Checked:** `scripts/test-2x.sh --all` 4,223 of 4,223. The markdown of 224 plans in four modes is the same as that of
    1.54.4, and their HTML did not change, so no preview was re-published.
  - **CI:** [run 51416414101](https://github.com/oocx/tfplan2md/actions/runs/51416414101) on `48f77476` passed with every job
    run. Native ARM64 image: 2,024,220 bytes of 2,200,000. Coverage: 95.95 % of lines, 88.76 % of branches.
  - **Known gaps, both formats:** JSON text in resource types other than AzApi, and JSON text nested in a body value, is
    compared as one value, so a secret inside a changed text can show in the old value when only the new state marks it.
  - **Next:** the beta, `scripts/prerelease-2x.sh 2.0.0-beta.1 --push`; the dry run passes. Review #15 (Codex) starts from
    `31909d09` and includes this merge; the HTML part of it is not reviewed yet.
- **2026-12-23** — The recommended GitHub setup is documented in `docs/features.md`: a summary comment that links to the HTML
  artifact, from one run, for one plan and for several Terraform roots. The three workflows ran twice on GitHub runners with an
  image built from this branch and the normal `GITHUB_TOKEN`; the second run updated the comments. The trigger, the PR number
  and some names were changed for the test. **Not verified:** pull requests from forks, and readers without the PR Artifacts preview.
- **2026-12-23** — Review #15 (Antigravity instead of Codex, which had reached its limit) approved the branch; its findings are fixed in
  `654b708d`, the demos regenerated in `1901e258`. Suite: 4,232 of 4,232. Markdown is still the same as in 1.54.4 (224 plans, four modes).
  [Run 51444967711](https://github.com/oocx/tfplan2md/actions/runs/51444967711) on `1901e258` passed with every job run; native ARM64 image
  2,025,444 of 2,200,000 bytes; coverage 95.94 % of lines, 88.73 % of branches. The dry run for `2.0.0-beta.1` passes.
  - **Next:** publish the beta, then open and merge the pull request of `website/175-2-0-beta` (beta readme and web page), which links to it.
- **2026-12-24** — The navigator is redesigned (see §4), after `2.0.0-beta.1` was published. Two fixes came with it: a resource card
  with several findings showed the icon of the least severe one, and a clicked entry often highlighted the entry above it, because the
  scroll offset applied twice. Selecting an entry, or opening a link to a resource, also opens its card.
  - **Checked:** suite 4,254 of 4,254; markdown the same as in 1.54.4 (224 plans, four modes); html-validate on 176 reports; in Chromium
    the filters, search, both themes, no scripts, contrast, and a plan with 1,000 resources (1.13 MB, 4 % more than before).
  - **Known gap:** an entry whose card cannot scroll to the top (the last ones on the page) can still highlight a neighbour.
  - **Next:** the maintainer's look at the navigator, then review #16 (Codex), from "fix(html): keep unknown values of repeated variable names".
- **2026-12-25** — Terraform 1.16 and 1.17 plan support
  ([specification](specification-terraform-1-17.md)) is built in both formats: `e8b4020a` (code, tests, docs) and `545ee674`
  (the comprehensive demo). The pull request was ready for review, not a draft, when the work started.
  - **Model:** the new normalized action is `TerraformActions.ReplaceKeep` (`replace-keep`). `ChangeNotes`,
    `CheckReportBuilder` and `ActionFailureText` in `Reporting` hold the texts for both formats.
  - **Readings of the specification:** an object with `destroy = false` that leaves the configuration has the same reasons,
    worded "No longer managed because …". The `summary` template shows the Checks section too. If checks were only not
    evaluated, "Review before applying" says so; next to failed checks it counts only the failed ones. A checked object
    with `count = 0` counts as one passed check. Check results alone do not make a JSON file a plan, because state files
    have them too. A merged child row in markdown has the mark `♻️⏏️` and no reason, because it has no details there.
  - **Tests:** plans of Terraform 1.17.3 are in `TestData/tf117/`; only the two action plans are hand-written, and the
    deposed objects were added to the local state by hand. `ReplaceKeepTests` turns every update and replacement of all test
    plans into both kinds of replacement and requires the same report apart from the marks, in both formats.
  - **Markdown:** of 246 test and example plans in four modes, 15 changed, only by the lines the specification asks for:
    "Replacement forced by", "Destroyed because", and in `ephemeral-open-plan.json`, which has `create`/`forget` pairs, the
    new summary row, mark and note.
  - **Checked at `545ee674`:** suite 4,345 of 4,345; 20 Docker tests; html-validate 11.29.0 on 232 reports, and it rejects a
    broken file; coverage 96.07 % of lines and 88.96 % of branches; demo 150,390 bytes.
  - **Review #16** (Codex, REWORK) is handled in the commit "fix: handle the findings of review #16"; each finding and its fix is in
    [reviews.md](reviews.md). Two fixes change markdown: a replace path stops at a sensitive value, and on Bitbucket a `|` in a code
    span of a table row is escaped. A resource link now removes the filters and the search if they hide its target.
  - **Checked at `f0e0990d`:** suite 4,360 of 4,360; 20 Docker tests; html-validate on 232 reports; coverage 96.08 % of lines and
    89.01 % of branches; demo 151,039 bytes. Markdown is the same as at `545ee674` for 253 plans in four modes and on Bitbucket.
    `545ee674` passed the full CI (run 51843250204), with every job run.
  - **Open:** the action details in markdown write `**Config**` as a line of its own, which markdownlint reports (MD036).
    That is older than this feature, so the demo action has no config. On a phone the sticky toolbar wraps and covers the
    heading that a link jumps to. Without scripts, a link to a filtered resource still leads nowhere. An action whose triggering
    resource has no change in the plan is not shown; that was seen only with a hand-made plan.
  - **Next:** review #17 (Antigravity).
- **2026-12-25** — The known gap of 2026-12-23 is closed, in 2.0 only (maintainer decision; 1.x keeps the leak): when only the new state marks a
  JSON text, the old text showed the secrets in it that did not change. It showed in every attribute, nested block, map, list and in the drift
  section, in both formats, and for JSON text nested in an AzApi body.
  - **Fix:** `SensitiveSameValue` compares the values in every JSON text, and `SensitiveTextMask` replaces the hidden ones in the old text with
    `(sensitive)`. The rest of the text keeps its values and its format. AzApi payloads that are shown value by value work as before.
  - **Checked:** suite 4,377 of 4,377; markdown and HTML of 266 test and example plans are unchanged in four modes; 300 random plans show no unchanged
    secret and hide no other old value (the build before the fix leaks in 41 of 60).
  - **Known gap:** text in other formats, such as YAML (`yamlencode`) or a connection string, is still compared as one value.
  - **Next:** review #17 (Antigravity), from "fix: handle the findings of review #16", includes this fix. The full CI has not run on it.
- **2026-12-26** — Ten new views for the HTML report are specified and approved
  ([specification](specification-html-insights.md), [preview](preview-html-insights.html)). No code yet.
  - **Next:** delivery step 1: the options, 1 Change map, 4 Resource previews and 10 Value explanations. Review #17 (Antigravity) runs at the
    end of that step, still from "fix: handle the findings of review #16". `2.0.0-beta.2` is not prepared.
- **2026-12-26** — Delivery step 1 of the [new views](specification-html-insights.md) is built: the options, 1 Change map, 4 Resource
  previews and 10 Value explanations. Approved on 2026-12-26 (§4); steps 2 to 4 are not started.
  - **Options:** each option is added together with its view, so the seven options of the later views are unknown options until then. An option
    that is accepted and does nothing would hide a typing error or a wrong expectation. `CLI/HtmlViewSwitches` holds the table; add one line
    per new view. The renderer gets `HtmlViewOptions` inside `HtmlInsights`.
  - **Where to extend:** `IValueExplainer` and `PreviewRelation`, contributed by a provider through `IHtmlInsightProvider`. `PlanResourceIndex`
    finds the plan resource behind an ID, reference or name, and can serve the later views.
  - **Choices the specification leaves open:** a name links to a resource only when the attribute's configuration references exactly one plan
    resource that shows this name, so equal names never lead to the wrong one. A resource counts as the owner of a `principal_id` only when it
    also has a `client_id`. A data source that exists only in the prior state has no preview. Several changed ranges in one list are explained one
    by one and not compared, because the plan does not say which belong together. Cron names (`MON`), `7` for Sunday, and a day of the month
    together with a day of the week get no explanation. Drift and outputs have no explanations.
  - **Sources of the tables** (checked 2026-12-26, named in the code): replication types and the five addresses Azure reserves per subnet come
    from Microsoft Learn. Learn does not list cores and memory of the App Service plan sizes, so they come from the Azure pricing pages, except
    the `EP` sizes. `I1`–`I3`, `WS1`–`WS3`, `Y1` and `FC1` have no explanation, because no checked page states their values.
  - **Report size**, 1,000 resources (limit 4,194,304 bytes; before this step 3,859,347):

    | Plan | All off | Change map | Explanations | Previews | All on | Left |
    |---|---|---|---|---|---|---|
    | Test plan of R8 | 3,863,601 | +73,043 | +98,404 | +0 | 4,035,048 | 159,256 |
    | The same with 400 links between resources | 3,829,725 | +72,905 | +58,952 | +146,656 | 4,108,238 | 86,066 |

    The test plan of R8 has no links between resources, so it does not show what previews cost. The seven views to come have to fit into what is
    left. Possible saving, not done because it changes existing markup: `type="button"` on every popover button.
  - **Image size:** 2,116,452 bytes for the native ARM64 image (CI run 51941197893; limit 2,200,000). This step added 67,636 bytes and 83,548
    are left. Both limits need a decision before step 2.
  - **Test time:** two full CI runs reached the 360 seconds of the test step. Code coverage makes the suite about three times as expensive, so
    a new test that renders every test plan or a very large plan costs far more there than locally. The tests of this step were reduced: the
    comparison of all plans with the views on and off was done once by hand (see "Checked"), and the suite repeats it for the HTML plans only.
    `MovedValueInvariantTests` alone takes about a third of the CPU time of the suite.
  - **Before each push:** run html-validate as the CI step "Validate HTML reports" does. The local suite does not cover it, and the first full CI
    run of this step failed there (`<tbody>` missing in the previews).
  - **Review #17** (Antigravity): APPROVED, five small findings fixed ([reviews.md](reviews.md)).
  - **Checked:** markdown of 230 test and example plans is byte-identical to the build before this step, with the views on and off; with the
    views off, the body of the HTML report is identical too. With them on, no copyable value is lost and every link has its target. Chromium
    tests run without scripts, by keyboard, at 390 px, in both colour modes and in print.
- **2026-12-26** — Step 1 of the new views is approved, and both size limits are raised (§4). `MAX_IMAGE_BYTES` is 2,350,000 now.
  - **Next, before any new feature:** make the test suite faster, in its own session: one agent analyzes what to remove, merge, move to a
    cheaper test type or optimize, a second one implements it. The test step of CI took 324 of its 360 seconds.
  - **Then delivery step 2:** 2 Same change, 3 Replacement causes and the review notes. It starts with two leftovers: show that a report of
    5 MB displays as a PR Artifact and then set `LargePlanBudget` in `HtmlOutputSizeTests` to 5,000,000; and keep a long preview on the
    screen at 390 px (in the preview of step 1, `rp-2` can end 83 px below it).
- **2026-12-26** — The test suite is faster ([analysis, plan and result](test-speed.md)). The CI command takes 40 instead of 130 seconds on
  four local processors; the test step of CI takes 71 instead of 324 seconds (run 51968310366, every job ran). No test was removed, two were added.
  - **Cause:** not the tests. Threads that run the same code at the same time fight over the counters of the code coverage. Most of it came
    from `PatternMatchingRegistry.ResolveAll`, which tested every icon and format rule for every value.
  - **Changes:** the registry keeps the rules that match provider, type and attribute name, and each icon file is read once (`f4664bee`; users
    get faster reports too). 281 of 357 cases of `JsonCompatibilityTests` run in the test process (`3971b4a6`).
    `DriftIgnoreFilterTests.Build_WithDriftIgnore_PlannedChangesIdentical` no longer depends on the clock (`03483ca4`).
  - **Checked:** five full runs without a failure, 20 Docker tests, reports of 258 plans byte-identical, coverage the same (96.15 % of lines,
    89.40 % of branches).
  - **Rules for cheap tests:**
    1. When the suite gets slow, measure with coverage on four processors (command in `test-speed.md`). Durations in a `.trx` file include
       waiting, so run a slow class alone before you change it.
    2. Look for slow product code first. A small loop that runs for every value costs far more with coverage than without it.
    3. Start a process or a browser only when the test needs one. A test in the test process costs milliseconds, a process about 85 ms.
    4. A test that replaces the console, or makes the product write to it, needs `[NotInParallel("CLI")]` (`docs/testing-strategy.md`).
    5. A test that compares two reports renders them with `HideMetadata`, because the metadata line contains the time.
    6. A sweep over all plans is fine for sensitive values. For other questions, use the smallest plan that shows the behaviour.
  - **Left:** more browser pages at once (P4 in `test-speed.md`) would save about 6 seconds locally, but these tests were unstable in CI before.
    `SensitivePlanMarks.Share` has a step for changes without drift that no test needs: leaving it out makes no test fail. It is
    redundant: `SensitiveChildResource.Result` then hides old values in the same way for every resource. Checked with 189 random and 21
    chosen cases without drift: the reports hide the same values with and without the step. It stays as a second barrier.
  - **Next:** delivery step 2 of the new views, as described in the entry above.

- **2026-12-26** — Delivery step 2 of the new views is built: the groups of equal changes (`--html-same-changes`), the replacement causes
  (`--html-replacement-causes`) and the shared mechanism for review notes. Approved on 2026-12-26 (§4).
  - **Leftovers of step 1:** a preview now stays on a phone screen. Its position rules had never applied, because `value-popover.css` comes
    later in the bundle with the same specificity. The report of 5 MB is on the pull request as
    [artifact 32](https://github.com/oocx/tfplan2md/pull/722/artifacts/32). The Maintainer confirmed that it displays completely (1,245
    resources, last card `module.m9.azurerm_key_vault.r1239`), so `LargePlanBudget` and R8 are 5,000,000 bytes now.
  - **Where the code is:** `Reporting/SameChanges`, `Reporting/Causes`, `Parsing/ConfigurationModule` and `ConfigurationExpression`,
    `HtmlGeneration/PlanInsights` (what the views found, with ids, before anything is written), `ReviewNoteSource`. A view with review notes
    adds a source through `IHtmlInsightProvider.CreateReviewNoteSources`. Step 2 has no notes of its own, so a test source tests it.
  - **Choices the specification leaves open, equal changes:** an import, a move and actions count as changes. An attribute that changes without
    a row, such as a new empty block, counts too, so it is never hidden in a group. A resource with all changes of several groups is listed in
    each of them, and its card names the one it shares most with. A group whose resources have all changes of another group and more is one entry
    there. A resource that has only a part of a group's changes is not listed. With scripts, a link to a card that the
    new filter hides resets all filters, as every such link does; without scripts it shows this card.
  - **Choices, causes:** a cause counts only if the plan names no other source. If an attribute also refers to a local value, uses a part of an object
    or of several blocks, or has fewer new values than references, the report names the candidates and says that the plan does not say which
    one. So `"${local.prefix}-${test.a.id}"` has no proven cause: a conditional with both has the same references. A list with one new value per
    reference counts as proven. **Known limit:** a conditional that repeats one reference, such as `var.x ? [a.id, a.id] : [b.id]`, looks like
    such a list. A value from a
    resource that is read during apply or changed in place is named, but starts no chain. An added resource can start a chain. If the plan
    does not say which instance is meant, the instances share one node; an instance that is a cause by itself also has its own. More than
    twelve results of one resource are folded. The nodes have no resource previews. Each drawing has a closed table with the same data (rule 5), which the approved design does not show.
  - **Report size**, 1,000 resources (limit 4,194,304 bytes until artifact 32 is confirmed):

    | Plan | All off | Same changes | Causes | All on | Left |
    |---|---|---|---|---|---|
    | Test plan of R8 | 3,867,763 | +0 | +0 | 4,039,210 | 155,094 |
    | The same with 400 links between resources | 3,833,887 | +76,786 | +0 | 4,193,186 | 1,118 |
    | 600 equal changes, 210 replacements, 190 results in place | 1,723,777 | +115,729 | +247,183 | 2,338,630 | 1,855,674 |

    An equal resource costs about 190 bytes, a resource in a drawing about 620, of which its row in the table is 230. The plan with links has no room left below the old limit, so
    step 3 needs the new one.
  - **Checked:** markdown of 232 plans is byte-identical to the build of `f39f7294`; with the two views off, the body of the HTML report is
    identical too, and with them on, removing exactly their parts gives the same body. One test plan of the causes was made by Terraform 1.14.9
    from a configuration with every kind of reference (`replacement-causes-plan.json`).
  - **Image size:** 2,201,240 bytes for the native ARM64 image (limit 2,350,000). This step added 80,076 bytes and 148,760 are left for the
    five views of steps 3 and 4.
  - **CI:** run 51976131469 on `47b7f14d`, every job ran and passed. 4,611 tests in 88 seconds (71 before this step).
  - **Review #18** (Codex): REWORK, six findings, all fixed ([reviews.md](reviews.md)).
  - **Next:** delivery step 3: 5 Network map, 8 Conditional Access flow and 9 Lifecycle timeline, with their review notes. Review #19
    (Antigravity) starts at "fix(html): handle the findings of review #18".
- **2026-12-26** — Delivery step 3 of the new views is built: the network map (`--html-network-map`), the Conditional Access flow
  (`--html-conditional-access-flow`) and the lifecycle timeline (`--html-lifecycle-timeline`), with the first real review notes.
  **Approved by the Maintainer in the preview**, with these follow-ups, which are done:
  - **Space between storage rules:** a rule had no space above its title when the table before it was closed.
  - **Merging of child resources, both formats:** `ReportModelBuilder` matched a child to its parent by name only, so of two networks with the same name in
    different resource groups the first got the subnets of both. Routes, security rules and DNS records had the same error.
    `ReportModelBuilder.ParentMatching.cs` now compares the resource group and the resource ID, and then lets the reference and the module
    decide. A child that fits several parents equally well keeps its own card. `SharedScopeAttribute` moved from the drift
    matching to `ParentChildRelationship`, so both use the same one. No plan in the repository changes in markdown or HTML: only a plan with such equal names does. Release 1.x has the same error.
  - **Deletion with another start date:** a rule that deleted data 365 days after the last change and now does so 10 days after creation had no note.
    It now names both limits, without a range of days. There is no note if the old limit was always reached first. That follows from the order of the
    events: a change counts as an access, and nothing happens before the creation (`LifecycleNotes.CanBeFirst`).
  - **Deletion of more data:** a rule with a removed, changed or extended filter gets a note if it deletes data (`LifecycleFilters`). If its days change
    too, the note about them has one more sentence instead. The line above the drawing says "all prefixes", "any tags" or "all blob types" for a
    filter that is gone.
  - **Signs in the policy flow:** in a narrow step, ➕ and ❌ stay on the first line of the name.
  - **Where the code is:** `Providers/AzureRM/Networks` and `Lifecycle` (what the plan says and the notes), `Providers/AzureRM/Html/NetworkMap*` and
    `Lifecycle*` (the views), `Providers/Shared/ConditionalAccess` with `Providers/Shared/Html/PolicyFlowView` (one flow for `azuread` and
    `msgraph`). Shared by the views: `HtmlGeneration/Views/ScaleDrawing`, `DataTableView` and `RemarksView`, `HtmlGeneration/NoteText`,
    `Reporting/States/StateNode` (reads one side of a change and says why a part cannot be read) and `Reporting/Causes/UnknownSources`.
  - **Sources of the facts:** the Azure, Entra and `azurerm` rules were checked on Microsoft Learn and in the provider documentation on
    2026-12-26. Each is named in a comment at the code.
  - **Choices the specification leaves open, all three:** a view compares nothing if one of the two sides cannot be read, and says so. The table is open
    if a bar is too narrow for its name. A note names three items and counts the rest. "Review before applying" links to ten resources and
    folds the others, which have no previews there.
  - **Choices, network map:** a subnet belongs to a network that its configuration refers to, or else to the one with its network name and resource group. If
    that is not certain, the map says which subnets could belong to it. A note stands in the card of the network, or if it has no card, in that of a changed
    subnet or of the peering. The number of usable addresses is shown only for a subnet with a single IPv4 range.
  - **Choices, Conditional Access:** "newly excluded" is noted for users, groups, roles and guests, not for apps, platforms or locations, which the flow
    marks. Replacing "require multifactor authentication" by an authentication strength counts as a removed grant control, with the new one in the flow.
    `msgraph_update_resource` has no flow, because its body can be a part of the policy.
  - **Choices, lifecycle:** rules are paired by name. A rule with a new name and the same filters counts as renamed if only one fits. A new rule in
    an existing policy, or one that is switched on, is noted if it deletes data; a new policy for a storage account that is new too is
    not. A short stay in a tier is noted only if it is worse than before. A rule without visible change is only counted.
  - **Report size**, 1,000 resources (limit 5,000,000 bytes):

    | Plan | All views off | Network map | Conditional Access | Lifecycle | All views on |
    |---|---|---|---|---|---|
    | Test plan of R8 | 3,870,528 | +0 | +0 | +0 | 4,041,975 |
    | The same with 400 links between resources | 3,836,652 | +0 | +0 | +0 | 4,195,951 |
    | 100 networks with 400 subnets, 100 policies, 100 storage policies with 300 rules | 1,383,233 | +292,930 | +327,699 | +1,052,429 | 3,479,768 |
    | The same with 200 policies and 200 storage policies with 600 rules | 1,578,555 | +292,930 | +655,900 | +2,105,031 | 4,998,548 |

    A network with four subnets costs 2,900 bytes, a policy 3,300, a changed storage rule 3,500. The last plan needed 6,464,302 bytes at first; the
    drawings, their tables and the folded links in "Review before applying" are shorter now. The changes requested with the approval added 183 bytes to it. It has no room left, so step 4 has to
    measure its views in a plan of their own. The demo report has 174,406 bytes (limit 300,000).
  - **Checked:** markdown of 245 plans is byte-identical to the build of `6c1bebb3`. With the three views off, the body of the HTML report is identical
    too; with them on, nothing of it is missing. 2,700 randomly damaged plans end without an error. In the last 1,500 of them, each note that "Review
    before applying" counts is in a card. Hiding each of 380 values of the
    preview plan in turn and changing it changes nothing, except that a hidden value that did not change also hides its old value, as in the tables. The
    overlaps match a simple separate calculation for random ranges. After the follow-ups, a second separate calculation expected about 4,650 notes for 160 random
    plans, and another one 1,215 rules with more data among 2,081; the report has exactly these.
  - **Found on the way, fixed:** on a phone, a removed value in a stacked table had no line through it, and long addresses in "Review before
    applying" made the page wider than the screen.
  - **Image size:** 2,283,312 bytes for the native ARM64 image (limit 2,350,000). This step added 82,072 bytes, 7,072 more than its target of
    75,000: 76,180 at the approval and 5,892 for the changes requested with it. 66,688 are left for the two views of step 4.
  - **CI:** run 52005176025 on `6bc43eef`, every job ran and passed. 4,845 tests in 66 seconds, and 20 Docker tests. Coverage: 96.28 % of lines, 90.15 % of
    branches. CodeQL has no open alert for the pull request.
  - **Review #19** (Antigravity): REWORK, eleven findings, all handled ([reviews.md](reviews.md)).
  - **Preview:** [artifact 34](https://github.com/oocx/tfplan2md/pull/722/artifacts/34) on the pull request, from the invented plan
    `insight-resources-plan.json` with a widened storage rule and two networks of the same name added.
  - **Next:** delivery step 4 after the approval: 7 Access tree and 6 Traffic matrix. Review #20 (Codex) starts at the commit that handles
    review #19.
- **2026-12-26** — Delivery step 4, the last one of the new views, is built: the access tree (`--html-access-tree`) and the traffic matrix
  (`--html-traffic-matrix`), with their review notes. All ten views are done. Approved on 2026-12-27, after the fixes in the next entry.
  - **Where the code is:** `Providers/AzureRM/Traffic` (`Slices` cuts the addresses into parts that do not overlap, `Verdict` finds the deciding rule,
    `TrafficNotes` the notes) and `Access` (`AccessScopes` builds the tree, `AccessPlans` the notes). The views are `Html/TrafficMatrixView`,
    `TrafficHeaders`, `TrafficPopovers`, `AccessTreeSection` and `AccessIdentities`. `OwnerFinder` is shared with the network map. `CompactList`
    replaces `List<T>` for classes of the views, which saves 3 to 9 KB of native code for each class.
  - **Sources of the facts:** service tags, default rules, application security groups and scopes were checked on Microsoft Learn on 2026-12-26. Each is named
    in a comment at the code.
  - **Choices, traffic matrix:** equal rows and columns are joined, and equal neighbours in a row are one cell. The results are for IPv4 unless a rule
    names IPv6 addresses. ICMPv6 is always "Not certain", because the documentation says nothing about it. A private range is "Not certain" against
    `VirtualNetwork`, even if the plan has a network with that range. A service tag does not count as the Internet. A note says "to public addresses" if a rule
    names public ranges, and says so if the port may have been open before. A rule whose description changes counts as a changed rule.
  - **Choices, access tree:** it is a section of its own, "Who has access to what", with "Everyone" selected first. Scopes that an identity reaches are
    highlighted; the others are not dimmed as in the design preview, because that made the text too pale. "Inherited" is certain; "May inherit, the plan does
    not show it" is not. A scope names up to four inherited roles. It shows up to four scopes inside it that have no role assignment and
    counts the others. A new resource is placed only by a reference to an `.id`. A move to a scope known only after apply has no note about a wider scope.
  - **Very large groups:** a security group whose notes would need more than 20 million steps gets a remark instead of notes. 200 rules with 20 addresses
    on each side take 1.5 seconds, 5,000 role assignments 2 seconds.
  - **Report size**, 1,000 resources (limit 5,000,000 bytes):

    | Plan | All views off | Traffic matrix | Access tree | All views on |
    |---|---|---|---|---|
    | Test plan of R8 | 3,871,774 | +485,842 | +65,998 | 4,595,061 |
    | The same with 400 links between resources | 3,837,898 | +485,842 | +80,145 | 4,763,184 |
    | The largest plan of step 3 | 1,579,801 | +0 | +0 | 4,999,794 |
    | 150 changed security groups, 250 role assignments | 1,604,527 | +1,133,779 | +335,598 | 3,488,230 |
    | 300 changed security groups, 300 role assignments | 1,959,231 | +2,502,961 | +380,823 | **5,240,649** |

    A changed security group with six rules costs 4,200 bytes and more, a role assignment 500. **The last plan is over the limit by 240,649 bytes.** It was
    built to find the end: about 280 changed groups with different rules fit into one report. The demo report has 187,902 bytes (limit 300,000).
  - **Checked:** markdown of 243 plans is byte-identical to the build of `a97994b3`, and the body of the HTML report too with the two views off. With all
    ten off, both are identical to the build before the new views (`dccc8a63`). The matrix equals a separate check of single packets for 1,200 random groups
    in the test suite and for 5,000 more. The tree equals a separate calculation for 240 random plans in the suite and 3,600 more. More than 2,500 randomly damaged plans end without an error. Hiding each of 445 values and changing it does not
    change the two views. 33 of 35 deliberate mistakes in the code make a test fail; the other two have no visible effect.
  - **Review #20** (Codex): REWORK, seven findings, all handled ([reviews.md](reviews.md)). One was in the merging of child resources of step 3: it
    revealed whether a sensitive name of a parent was equal to another name.
  - **Image size:** 2,324,796 bytes for the native ARM64 image (limit 2,350,000). This step added 41,484 bytes; its target was 60,000. 25,204 are left.
  - **CI:** run 52022807713 on `e525c80a`, every job ran and passed. 5,016 tests in 89 seconds (66 after step 3), and 20 Docker tests. Coverage:
    96.44 % of lines, 90.65 % of branches. CodeQL has no open alert for the pull request.
  - **Preview:** [artifact 35](https://github.com/oocx/tfplan2md/pull/722/artifacts/35) on the pull request, from an invented plan with four security groups
    and thirteen role assignments.
  - **Known limits:** if a subnet of the plan is associated with the security group, that proves that the ranges of its network belong to
    `VirtualNetwork`. The matrix does not use this and says "Not certain". The network map does not name a destroyed subnet that may
    belong to a network.
  - **Next:** the approval. Then `2.0.0-beta.2`, if the Maintainer wants it. Review #21 (Antigravity) starts at the commit that handles review #20.
- **2026-12-27** — Fixes to delivery step 4 before its approval, and the print layout is removed. **Step 4 is approved.** All ten views are done and
  approved.
  - **A missing warning:** if UDP was already allowed at a port, opening the same port for TCP had no note. TCP and UDP are now checked separately. A port that
    opens for TCP always gets the note. A port that opens only for UDP gets it unless TCP can use the port or could before: SSH and WinRM use only TCP, and
    RDP begins with TCP, so UDP gives nobody new access. The same holds for "public addresses" and for "Whether that was so before is not certain", which
    now has a note of its own next to a certain one.
  - **IPv6 in the notes:** they have the same scope as the matrix, IPv4 unless a rule names an IPv6 address. "Never takes effect for IPv4" says that the plan
    does not show it for IPv6. This happens if the earlier rule has `0.0.0.0/0` and the later one `*` or a service tag.
  - **Popovers:** one without a free side ran out of the window, also at 1280 pixels. It now takes the free space of one side and scrolls.
  - **Wide matrix:** a result for several columns covered the name of its row when the matrix scrolled. The names are now on top, and the caption stays in view.
  - **Removed:** the print layout, with its layer, the `data-print` markers, the sentence about printing in the View panel and its tests; and ten CSS rules that can
    never apply at 1052 pixels or wider, with the attributes that only they read. Eight were only for phones. The other two (rule tables as cards, and the
    policy flow from top to bottom) were for paper. The narrowest place for them is a rule table in a child's card, with 46.6 rem; the limit was 46 rem.
    The CSS for the member table needed `display: flow-root` instead of its container, because margins collapsed without it.
  - **Checked:** the notes and the matrix equal the separate check of single packets for 25,000 random groups. It finds the old faults: with the old code, all 12
    seeds of the test suite fail. 52 of 54 deliberate mistakes make a test fail; the other two have no effect. Markdown of 243 plans is byte-identical. Screenshots of
    243 reports before and after the removal are the same, in light and dark mode, also with filters.
  - **Sizes before and after the removal:**

    | | Before | After | With the wide-matrix fix |
    |---|---|---|---|
    | Test plan of R8 | 4,595,070 | 4,475,341 | 4,475,450 |
    | The same with 400 links between resources | 4,763,193 | 4,640,149 | 4,640,258 |
    | The largest plan of step 3 | 4,999,803 | 4,939,547 | 4,939,656 |
    | 300 changed security groups, 300 role assignments | 5,240,658 | 5,122,093 | 5,122,202 |
    | Demo report | 187,902 | 180,078 | 180,187 |
    | Image, x64, built locally | 2,548,441 | 2,547,417 | |

  - **Image size:** 2,325,128 bytes for the native ARM64 image (limit 2,350,000); 24,872 are left. It was not measured between the fixes and the removal.
  - **CI:** run 52091433685 on `75741d04`, every job ran and passed. 5,045 tests in 122 seconds, and 20 Docker tests. Coverage: 96.45 % of lines, 90.70 % of
    branches. CodeQL has no open alert for the pull request.
  - **Preview:** [artifact 35](https://github.com/oocx/tfplan2md/pull/722/artifacts/35), a new version from `75741d04`.
  - **Known limits, unchanged:** at a height of 800 pixels the "Filters" panel can end below the window. The table of security rules of an azapi security group scrolls
    inside its card at 1280 pixels. If two rules name a service tag and its region (`Storage`, `Storage.WestUS`), the matrix can say "Not certain" although the
    result is certain.
  - **Next:** `2.0.0-beta.2`, if the Maintainer wants it. Review #21 (Antigravity) starts at the commit that handles review #20.

- **2026-12-27** — Two requests of the Maintainer: all size and time limits rise by half (§4), and names for networks and IP addresses.
  - **Limits:** 64 files. 5,065 tests passed locally with them. The image was not built again.
  - **Names:** [specification-network-names.md](specification-network-names.md) is a draft, with an example of the HTML report, the markdown report and the
    mapping file in `preview-network-names/`. The Maintainer decided before: a separate file; names in markdown and HTML; names from the plan in both; equal
    ranges in separate networks must work; a script that reads Azure, where people can add descriptions; a description made from the resource if there is none.
  - **Next:** the approval of the specification, then the implementation in one step.

- **2026-12-27** — Names for networks and IP addresses are implemented as specified, for markdown and HTML, with the script as a C# file.
  - **Where:** `Reporting/Networks` finds the names, `Platforms/Azure/NetworkMappingFile` reads the file, and the providers read the owners of
    addresses (`INetworkOwnerProvider`). Markdown adds names to the finished text of a resource, HTML to its display parts.
  - **Deviations and additions:** in the specification, "Changes during the implementation", §4 and §7.
  - **Checked:** 5,141 tests passed locally. Without names, markdown and HTML (apart from CSS, script and the search hint) equal the version
    before for all 237 example plans. An independent Python calculation gives the same names for 1,429 addresses in random plans (IPv4, and
    single IPv6 addresses). 40 random plans with sensitive values show nothing hidden. 10,000 entries add 0.1 seconds.
  - **Size:** each different named address adds about 400 bytes to the HTML report, because it gets a popover; the name alone is about 60.
  - **Image size:** 2,398,088 bytes for the native ARM64 image, 72,960 more than before (target: at most 80,000; limit 3,525,000).
  - **CI:** run 52103083212 on `8638b5ec`, every job ran and passed. 5,121 tests and 20 Docker tests. Coverage of branches 90.73 %. No open
    CodeQL alert for the pull request.
  - **Preview:** [artifact 36](https://github.com/oocx/tfplan2md/pull/722/artifacts/36).
  - **Not checked:** the script ran only against a stub of the Azure CLI. It needs one run against a real subscription.
  - **Reproduce the preview:** `tfplan2md plan.json --principal-mapping principals.json --network-mapping networks.json --report-title "Shop
    network" --output report.md --html-output report.html` in `preview-network-names/`.
  - **Approved** by the Maintainer on 2026-12-27. Review #21 covered this, too; its findings are fixed, and 5,153
    tests passed after that. **Next:** `2.0.0-beta.2`, if the Maintainer wants it.

- **2026-12-27** — Preparation of `2.0.0-beta.2`, as asked by the Maintainer. `main` is merged (three commits: readme and web page of the first beta).
  - **Release notes:** new for this beta, with what changed since beta.1 first and then 2.0 as a whole.
  - **Open, postponed by the Maintainer:** the run of `scripts/create-network-mapping.cs` against a real subscription. The release notes say so.
  - **Website:** the beta page and `README-2.0-beta.md` are updated on the branch `website/176-2-0-beta-2`, by Gemini as the Maintainer decided. It links to
    the release, so it is merged and deployed after publishing.
  - **CI:** the full run 52108874689 on the merged branch passed in all jobs. The ARM64 image has 2,396,628 bytes. After it, only documentation changed.
  - **Found while taking screenshots for the website:** in a preview, the attribute name "name" broke in two next to a long value. Fixed with a test.
    The full CI run 52112311435 passed after this fix. The ARM64 image has 2,397,548 bytes.
  - **Published** on 2026-12-27, after the Maintainer said so: tag `v2.0.0-beta.2` on `95bf4616`, release run 52126865388 passed in all jobs.
    GitHub marks it as a pre-release and still shows v1.54.4 as the latest release. Docker Hub has `2.0.0-beta.2` for amd64 and arm64; `latest`
    and `1` still point to 1.54.4. The published image reports its version and writes the HTML report of the comprehensive demo.
  - **Website:** pull request 728 is merged and deployed on 2026-12-27, after the Maintainer said so. Checked on the live page: the reports and
    screenshots equal the repository, all links work, and the layout and the enlarged screenshots work from 360 to 1280 px.
  - **Next:** merge `main` into this branch before the next pre-release (the release script requires it). Review #22 (Codex) starts from `d8bafd15`.

## 4. Maintainer decisions

When a decision changes, add a dated entry that names the superseded one and why it changed.

| Date | # | Decision |
|---|---|---|
| 2026-12-16 | — | One tfplan2md CLI with a shared semantic report model and independent Markdown and HTML renderers ("Option C"). |
| 2026-12-16 | — | Use our own HTML renderer built on the .NET runtime. Consider a library only if it is lightweight, modern and fully NativeAOT-compatible. |
| 2026-12-16 | — | Suspend the binary size limit for the prototype; define a new limit later. Partly superseded 2026-12-20 by R10 (the gate stays and is raised by the measured delta). |
| 2026-12-16 | — | Skip the regular staged workflow for the prototype and work in short iterations across models. Extended 2026-12-20 to all 2.x pre-release work (§1). |
| 2026-12-16 | — | Evaluate HTML designs against a complete tfplan2md report and keep the existing review features. |
| 2026-12-20 | Q1 | `--show-sensitive` together with HTML output is rejected in 2.0. Markdown-only runs keep it. |
| 2026-12-20 | Q2 | 2.0 may contain breaking changes for markdown users, limited to the list in §2.7. |
| 2026-12-20 | Q3 | Review state (mark reviewed, progress) is deferred past 2.0. |
| 2026-12-20 | Q4 | All 2.x work, including snapshot-neutral refactors, stays on the 2.x branch; rebase onto `main` before every pre-release. |
| 2026-12-20 | — | Target the latest stable Chromium-based browsers only. Interactivity uses modern CSS and declarative HTML wherever possible; JS only where CSS cannot do it (R5, R12, §3.5). |
| 2026-12-20 | — | Local development runs skip the markdown-specific tests. The full suite runs in CI and before every pre-release (§1.2). |
| 2026-12-20 | — | Periodic reviews alternate between Codex (`gpt-6.2-sol`) and Antigravity (`gemini-4-neon`), starting with Codex. `gpt-6.3-astra` only for really difficult reviews or decisions (§1.5). |
| 2026-12-20 | — | Implementation runs in one Opus session (high effort for first-of-a-kind steps, medium otherwise). Sonnet subagents take repetitive work that has a reference to copy, and mechanical tasks (§1.3). |
| 2026-12-20 | — | The PR Artifacts preview is enabled on the `oocx` account and is used for probing and UAT (§0, §1.4, §3.7 step 0). |
| 2026-12-20 | — | JS/CSS split after the PR Artifacts probe (§3.7 step 0, results below): CSS-first and complete without JS stay (R5), although scripts do run in the preview. Live filtered counts are CSS-only (counters + anchor positioning), with no JS fallback. Hover popovers use `interestfor`. JS covers search, clipboard and keyboard only, never uses `localStorage`/cookies (they fail in the null-origin sandbox), and has to tolerate being blocked. The report keeps its own hashed CSP meta, which works inside the preview's CSP. |
| 2026-12-20 | — | CSS architecture (§3.5.2): semantic HTML, one class per component root, one `@scope` per component, state from native attributes; no BEM modifiers or utility classes. Fixed layer order `reset, tokens, base, layout, components, state, utilities, print`, with no unlayered rules. Size, style and scroll-state container queries. `oklch()`/`light-dark()` tokens, system fonts only. Plain CSS files concatenated by the build, no CSS tooling dependency. Visual style is neutral and GitHub-compatible, with report tokens kept separate from the website's. |
| 2026-12-20 | — | Binary size gate during the HTML work: a generous temporary limit of 2,010,000 bytes for the native ARM64 image (the 1.x limit 1,760,000 plus the 250 KB of R10), so the steps do not hit the gate each time. Re-evaluated at the end of the HTML work (beta, §3.7 step 5); R10 stays the target. Supersedes the 1,800,000 limit of `5107536a`. |
| 2026-12-20 | — | CI is off for the draft PR while 2.x is early: PR Validation and UAT artifact validation skip draft PRs, so pushes start no CI runs and `Validate PR` passes as skipped. Full CI runs when the PR is marked ready for review, which every pre-release does (§1.1, §1.4). Supersedes "the full suite still runs in CI on the draft PR" in §1.2. Whether the skip stays after 2.0 is decided before the final merge (§1.7). |
| 2026-12-20 | — | Expand all / Collapse all (review #5's open Major): a few lines of script set or clear `open` on every resource card when the option is chosen, so each card can still be toggled afterwards and its exposed state matches what is shown; "As rendered" restores the written state. Without scripts the CSS `::details-content` override stays as the fallback. A deliberate exception to "JS only for search, clipboard and keyboard" (R5, architecture §3.4, §3.5.1). |
| 2026-12-20 | — | The six alpha.2 deviations from the plan are accepted as built: the live count from a hidden, flat tally list (not anchor positioning); no hover popovers in alpha.2 (superseded by the next row); "Changed attributes only" offered only with `--show-unchanged-values`; numbered filter slots (48 modules, 16 providers, 64 types); `Microsoft.Playwright` as a test-only dependency; html-validate's `wcag/h32` and `no-trailing-whitespace` rules off. |
| 2026-12-20 | — | Hover popovers (`interestfor`, confirmed in the PR Artifacts preview by the step 0 probe), all working without scripts, opening on keyboard focus, with accessible names and never a sensitive value (R7): the full ID of a resolved name (the identifier table stays); SARIF findings on the attribute row they name, with rule, severity and message (the findings section stays); a bounded preview of a large value (the full-view dialog stays; no second full copy, R8); and short, factual explanations of common network ports from a table compiled into the binary (R6). Markdown output is unchanged. Specification §2.5, architecture §3.5.1. |
| 2026-12-21 | — | AzureRM rule tables (preview feedback, first round, confirmed in the second): attribute tables keep the readable Azure ID form, and only rule table cells use the compact ID chip; wildcard ports stay visible (`✳️`); a rule's other attributes go into the Description cell, as in markdown; direction and access are merged into one "Access" icon column. |
| 2026-12-21 | — | Ports in HTML rule tables (option B of four rendered options): the protocol has its own column, and source and destination ports each have their own column beside their addresses, under one shared `Source` / `Destination` header (`colspan`). The Change column has no visible header text, but screen readers still read it. Supersedes the "addresses carry their ports" layout of the first round. |
| 2026-12-21 | — | HTML shows a value known only after apply as a compact chip: `⏳ known after apply`, or `⏳` plus the short name of the referenced resource, with the whole reference in a hover/focus popover. The readable Azure ID in HTML drops "in resource group" and "of subscription", and the 📁 and 🔑 icons carry their names. Markdown keeps both texts. |
| 2026-12-21 | — | The AzureRM HTML views are approved in the PR Artifacts preview after two feedback rounds. Step 4 continues with one provider per session: AzApi, then Azure AD/MsGraph, then Azure DevOps. |
| 2026-12-21 | — | Claude work on the branch uses Opus 5.6 and Sonnet 5.6 instead of the 5.5 versions. The split between Opus and Sonnet (§1.3) is unchanged. |
| 2026-12-21 | — | The AzApi HTML views are approved in the PR Artifacts preview, with these choices: Terraform's marks alone decide which values are hidden, in both formats (no HTML rule for `sensitive_body` and `sensitive_output`); the API documentation link is the report's only external link and opens a new tab (R4); a changed group shows only its changed rows; a list becomes a table from 3 values, with at most 7 columns, when it fits about 1000 px. |
| 2026-12-21 | — | Resource cards have no address line and no "Attributes" caption: the module heading and the card header already identify the resource. Copy buttons stay on full IDs. |
| 2026-12-22 | — | The Azure AD and MsGraph HTML views are approved in the PR Artifacts preview, with these choices: `azuread_group_member` resources keep their own cards below the group's member table; a mapped member ID that is no GUID shows its name; a changed member list with an element known only after apply stays in the attribute table; a changed MsGraph provider setting stays in the attribute table, and only unchanged ones are "Provider settings". |
| 2026-12-22 | — | The Azure DevOps HTML views are approved in the PR Artifacts preview, with these choices: variables that are no secret are shown although Terraform marks the whole `variable` set, as in markdown (issue 167, D2); a changed build definition block stays in the attribute table; an updated membership resource with members known only after apply adds nothing to the group's member table; a large plain value shows in its cell when the generic secret rule hides its row by position. |
| 2026-12-22 | — | Beta preparation (§3.7 step 5) runs in two sessions. (1) Parity: replace the markdown value bridge with native formatting, format output values, resolve names in drift, fix the narrow-screen overflow. (2) Release readiness: Chromium crashes in full test runs, 1.x fixes from `main`, binary size and the final limit (R10), docs/README/website, full CI, release pipeline check for pre-releases. The maintainer then decides on `2.0.0-beta.1`. |
| 2026-12-22 | — | The parity step of the beta preparation is approved, with these choices: a changed role assignment description shows only as a diff row, without markdown's extra paragraph; a drifted collection that is sensitive on one side hides both sides; identities with the same name in a drift list show their IDs and also have the ID popover; on narrow screens the summary and findings tables have no column headers; an output that was sensitive only before the change shows its new value, as in markdown. |
| 2026-12-22 | — | The binary size limit for 2.0 is 2,200,000 bytes for the native ARM64 image (`MAX_IMAGE_BYTES`). The image has 1,987,272 bytes at `77ed33c2`, so 212,728 are left. Supersedes the temporary 2,010,000 of 2026-12-20 and the +250 KB target of R10. |
| 2026-12-23 | — | Sensitive values are always hidden and values that are not sensitive are always visible, separately for each side of a change, in both formats (rule of 173, released in 1.54.3). A mark that is removed hides only the old value; a mark that is added hides only the new value, or both when the value is the same. Supersedes, of the 2026-12-22 parity decision, "a drifted collection that is sensitive on one side hides both sides", and makes the 2026-12-22 choice about large values in rows hidden by position obsolete, because no row is hidden by position any more. Unchanged: the mark on the whole Azure DevOps `variable` set is ignored, and API Management named values with `secret = false` stay visible. |
| 2026-12-24 | — | Navigator design "Quiet tree", chosen from six rendered ideas: the name leads and the type steps back, module headers stay in view and show their mix of changes as a bar, and a mark at the right edge shows the number of findings and their highest severity. The type leaves out only the most common provider prefix of the report; the tooltip is the full address. Selecting an entry also opens its card (a few lines of script, with a `:target` rule as the no-script fallback). |
| 2026-12-25 | — | 2.0 gets more features besides HTML: Terraform 1.16 and 1.17 plan support, specified in [specification-terraform-1-17.md](specification-terraform-1-17.md). Four parts: replacements that keep the old object, check results, reasons for replacements and deletions, action details. Deferred changes are out, and 1.x does not get the fix for replacements. Design approved from an HTML preview: "⏏️ Replace, keep old" uses the colour of a replacement with a dashed edge, and every destroyed resource shows its reason. |
| 2026-12-26 | — | Ten new views for the HTML report, specified in [specification-html-insights.md](specification-html-insights.md). Each has its own option, `--html-<name>` and `--no-html-<name>`, and all are on during the beta; before the first release candidate each one stays on, becomes opt-in or is removed. The options are rejected in a run without HTML output, review notes count in "Review before applying", and grouped resources keep their cards. Delivery in four steps, each with a preview for approval. |
| 2026-12-26 | — | Delivery step 1 of the new views (options, change map, resource previews, value explanations) is approved in the HTML preview. The size limits rise: the native ARM64 image to 2,350,000 bytes (supersedes 2,200,000 of 2026-12-22), and a report with 1,000 resources to 5,000,000 bytes once a report of that size displays as a PR Artifact (supersedes 4,194,304). Before more features are built, the test suite gets faster. |
| 2026-12-26 | — | Delivery step 2 of the new views (same change, replacement causes, mechanism for review notes) is approved in the HTML preview, with the choices in the Handoff section. A report of 5 MB displays completely as a PR Artifact, so the limit of 5,000,000 bytes for a report with 1,000 resources is in force. |
| 2026-12-26 | — | Delivery step 3 of the new views (network map, Conditional Access flow, lifecycle timeline) is approved in the HTML preview, with the choices in the Handoff section and the 1,180 bytes above the target for the native image. Requested changes, all in this step: more space between storage rules, child resources under the right one of several parents with the same name, notes for a deletion with another start date and for a rule that deletes more data, and signs that stay with the names in the policy flow. |
| 2026-12-27 | — | A report over 5,000,000 bytes for a plan with 300 changed security groups is accepted. The limit stays and applies to the agreed test plan with 1,000 resources (R8). A plan with more than about 280 changed security groups may make a larger report: it is written in full, no view is left out, and `--no-html-traffic-matrix` makes it smaller. This is only about the size; delivery step 4 is not approved with it. |
| 2026-12-27 | — | Phones are not a goal. The narrowest supported window is GitHub's default view of a PR Artifact, 1052 pixels wide. |
| 2026-12-27 | — | Printing on paper is not a goal either. Both are documented as non-goals ([specification.md](specification.md) §2.8). Both requirements were added by Claude, not by the Maintainer: phones in the specification of the new views (rule 5, and the success criterion with 390 pixels), print in R11, §2.5 and the same rule 5. |
| 2026-12-27 | — | The print layout of 2.0.0-beta.1 is removed from 2.0, and with it the CSS rules that can never apply at 1052 pixels or wider. |
| 2026-12-27 | — | Delivery step 4 of the new views (access tree, traffic matrix, their review notes) is approved in the HTML preview, with the choices in the Handoff section. All ten new views are done and approved. |
| 2026-12-27 | — | All file size and time limits rise by half, because work close to a limit often caused rework. Native ARM64 image 3,525,000 bytes (2,350,000 before), report with 1,000 resources 7,500,000 bytes (5,000,000), demo report 450,000 bytes (300,000), and the size guards of the single views. Time limits of tests, test scripts, reviews, UAT watchers and CI jobs too. So the image limit no longer finds a returned run-time regular expression, JsonSerializer or Brotli (ADR-015); compare the printed size with the last run. The limit of 1.x on `main` stays. |
| 2026-12-27 | — | Names for networks and IP addresses are approved as specified in [specification-network-names.md](specification-network-names.md), with one change: the script that reads Azure is a C# file for .NET 11 (`scripts/create-network-mapping.cs`), not Python. Markdown shows names from the plan without a new option, which adds an entry to the breaking changes (§2.7). |
| 2026-12-27 | — | The implementation of the names for networks and IP addresses is approved in the HTML preview, with the deviations in "Changes during the implementation" of the specification. The run of the script against a real subscription is still open. |

## PR Artifacts probe results (§3.7 step 0)

**2026-12-20.** The probe is `probe/pr-artifacts-probe.html`, with variants from
`probe/make-variants.py`. It was uploaded to draft PR #722 with
`gh pr-artifact publish` and viewed by the maintainer in the Artifacts tab (Edge 159 /
Chromium 159, Windows). Local check: `probe/check-probe.cs`, headless Chromium 143, scripts
on and off.

**Upload.** All five variants returned `PUT …/pulls/722/artifacts/<name>` → `201 Created`.
The 1, 3 and 4 MiB variants (4,194,304 bytes; 4.55 s for the PUT) behave like the small
ones. Reading them back with `gh pr-artifact view --json body` gives bytes identical to the
files, so the API does not sanitise or truncate. 4.75 MB (the third-party failure) was not
retried.

**The preview frame** (from the probe's diagnostics):

- It is served from `https://viewscreen.githubusercontent.com/view/embedded_html?url=client://sandbox`,
  framed in `github.com`.
- It is sandboxed with scripts allowed but without `allow-same-origin`: `origin` is
  `null`, and `localStorage` and `document.cookie` throw `SecurityError`.
- GitHub applies a CSP by header (the page had no CSP meta). It blocked `img-src` for the
  `<img>` and the CSS `url()`, and `connect-src` for `fetch()`, even with no CSP of ours. It
  also blocked a `connect-src` beacon to
  `viewscreen.githubusercontent.com/stats/timing/local/sandbox/`.
- The document in the frame is 47,853 bytes serialised; locally it is 23,480. The viewer
  adds about 24 KB of its own markup to the document.

**Results.** "Preview" is the maintainer's view in Edge 159. "Local" is headless Chromium
143, with JS on and off.

| Probe | Preview | Local |
|---|---|---|
| Inline `<style>` | PASS | PASS |
| Inline `<script>` | **PASS — scripts run** (contradicts the third-party report in §0) | PASS / `<noscript>` shown |
| `:has()` checkbox filters | PASS, toggling works | PASS (4 → 6 → 4 rows) |
| CSS counter of filtered rows, moved to the top by anchor positioning | PASS (shows 4, counter in the slot) | PASS (4, then 6) |
| `popover` + anchor positioning (click) | PASS | PASS |
| Hover popover (`interestfor`) | PASS | PASS |
| `<dialog>` + `commandfor` | PASS (click opens it) | PASS (opens and closes) |
| `::details-content` closed content, expand-all | PASS | PASS (0 → 3) |
| `<details name>` exclusive group | PASS | PASS |
| `localStorage` | **FAIL** (sandbox without `allow-same-origin`) | PASS |
| Remote `<img>`, CSS `url()`, `fetch()` | **blocked** (GitHub's CSP) | loaded from `file://` (no sandbox); blocked by our CSP in the CSP variant |
| `hidden="until-found"` / find in closed `<details>` | PASS (Ctrl+F) | `beforematch` supported |
| `light-dark()`, `interpolate-size`, `scroll-target-group`, `:target-current`, `content-visibility`, container queries, nesting, `@scope`, `@layer`, `:open`, `user-select: all` | all PASS | all PASS |
| CSP variant (our `default-src 'none'` + `sha256` style/script) | style, script and `:has()` PASS inside the preview | PASS; remote requests blocked by our CSP |
| 1 / 3 / 4 MiB bodies | all render | all render, end marker visible |

**Resulting JS/CSS split** (recorded in §4 above):

- CSS and declarative HTML do every interaction in §3.5. Each one worked in the preview,
  so none needs a JS fallback. That includes live counts: the "fallback" in specification
  §2.5 is dropped.
- JS stays an enhancement for text search, clipboard and keyboard shortcuts. Scripts run in
  the preview today, but R5 holds: the report is complete with scripts blocked, because
  the preview is still in preview, and the report is also opened from disk and in Azure
  DevOps.
- JS must not rely on `localStorage`, `sessionStorage`, cookies or the origin, and must
  catch their `SecurityError`. This matters for review state (Q3, deferred) and any
  remembered UI state.
- No network, ever. The preview enforces it, and the report's own CSP enforces it
  everywhere else. The report keeps its hashed CSP meta, which coexists with GitHub's header
  CSP.
- Size: 4 MiB is accepted and renders, so the R8 budget (≤ 4 MB for 1,000 resources)
  stands. The clipboard API in the null-origin frame is still to be probed with the alpha.2
  JS features.

## Sources

The architecture combines three independent proposals and an HTML prototype. They are local
to the maintainer's machine and are not part of the repository:

- Gemini proposal: `~/.gemini/antigravity/brain/5e180eff-d142-4195-a32b-4c7886934c94/html-support-architecture.md`
- `.tmp/html-output-architecture.md` (in this checkout, untracked)
- Codex arc42 proposal: `~/.codex/worktrees/offline-report-architecture/tfplan2md/docs/architecture/arc42/html-output-proposal.md`
- Prototype gallery and its note: `docs/prototypes/plan-review.html` and `docs/prototypes/html-report.md` (untracked)
- PR Artifacts findings (third-party, 2026-12-16/17): [Sulat: GitHub PR artifacts](https://news.sulat.com/2026/12/17/github-pr-artifacts/), [About GitHub Noodles](https://docs.github.com/en/github-noodles/about-github-noodles)
