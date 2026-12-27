# Feature 171: HTML output (tfplan2md 2.0) — specification

**Status:** Approved by the maintainer 2026-12-20 · Work item 171 · Branch `feature/171-html-output`

Section numbers are shared by the four documents of this work item: [specification.md](specification.md) (§0, §2), [workflow.md](workflow.md) (§1), [architecture.md](architecture.md) (§3) and [decisions.md](decisions.md) (§4).

Addition to the 2.0 scope: [Terraform 1.16 and 1.17 plan support](specification-terraform-1-17.md), approved on
2026-12-25.

Second addition: [ten new views for the HTML report](specification-html-insights.md), each with its own option,
approved on 2026-12-26. It takes the cause chain, the NSG rule matrix, the role-assignment scope tree and
fingerprinting from the list in §2.6.

## 0. What GitHub actually ships (affects every decision below)

The feature that attaches HTML to a pull request is **Pull Request Artifacts** (public preview,
15 Dec 2026), shown in a PR's *Artifacts* tab. **GitHub Noodles** is a separate, invite-only
planning workspace announced the same day; it is not the PR attachment mechanism.

What is known from early third-party testing (not GitHub docs — verify against the changelog
before relying on it):

| Fact | Consequence for tfplan2md |
|---|---|
| Upload via `PUT /repos/{o}/{r}/pulls/{n}/artifacts/{name}` (type `embedded_html`) or `gh pr-artifact publish` | tfplan2md writes a file; the pipeline uploads it. tfplan2md itself never calls the API (no-network rule). |
| Body limit is undocumented; ~4 MB worked, 4.75 MB failed; on 2026-12-26 a report of 5 MB displayed completely | **Report size is a product requirement**, not a nicety. |
| HTML opens as source; preview is opt-in, in a sandboxed iframe. In one test **inline scripts did not run** | **The report must be complete and usable with JavaScript disabled.** JS may only enhance. |
| Artifacts can be pinned to a commit; stale ones get an "Outdated" badge | Embed plan/commit metadata; docs show how to pin to the PR head. |
| The preview is enabled per account | The maintainer's `oocx` account has it enabled, so the draft PR can carry test artifacts. Other viewers may not see the tab until they opt in too. |

The PR Artifacts probe (§3.7 step 0) ran against the `oocx` account on 2026-12-20. Inline
scripts **did** run in the preview. The frame is sandboxed without `allow-same-origin`, so
`localStorage` and cookies fail. GitHub's own CSP blocks every remote request, and a 4 MiB
body uploads and renders. R5 stays as it is: the report must still work without scripts
(opened from disk with scripts blocked, Azure DevOps, a future preview change). Results and
the resulting JS/CSS split are in [decisions.md](decisions.md#pr-artifacts-probe-results-37-step-0).

Azure DevOps has no equivalent; there the HTML is a pipeline artifact (or a build-results tab
via an extension — out of scope).

## 2. Specification for the initial 2.0 release

### 2.1 Goal

A reviewer can decide whether a Terraform plan is safe to apply faster in the HTML report
than in the markdown comment, using only inputs passed on the command line, in one
self-contained file that works offline.

### 2.2 Requirements

| ID | Requirement |
|---|---|
| R1 | `--format html` writes a complete HTML report to `--output` or stdout. Default stays `markdown`. The file extension never changes the format. |
| R2 | `--html-output <file>` adds an HTML report to a markdown run: one parse, both files. |
| R3 | **Parity:** every feature of the markdown report (§2.4) is present in HTML with at least the same information and quality. Markdown dialect features (`--render-target`) and the comment-size workarounds do not apply. |
| R4 | One file, no external references: inline CSS/JS/SVG, system fonts, no `http(s)` `src`/`url()`, and no `http(s)` `href` except the API documentation of an azapi type (a fixed `https://learn.microsoft.com/` address the reader may click; the report requests nothing), CSP meta tag denying everything except the embedded hashes. |
| R5 | **Complete without JavaScript, interactive with CSS.** Every fact is in the server-rendered HTML. Interactivity uses declarative HTML and modern CSS wherever possible (§3.5). JavaScript is reserved for what CSS cannot do: text search, clipboard, keyboard shortcuts, and keeping Expand all / Collapse all in step with each section's own toggle (§4, 2026-12-20). |
| R6 | No network calls from the CLI; all enrichment comes from files already supported (mappings, SARIF, drift-ignore). |
| R7 | Sensitive values follow the same masking as markdown and never appear anywhere in the file (hidden rows, attributes, scripts, data). Each side of a change is hidden exactly when its own state marks it; a value that is not sensitive stays visible (§4, 2026-12-23). `--show-sensitive` combined with any HTML output is rejected with an actionable error (Q1); markdown-only runs keep it. |
| R8 | Output size: comprehensive demo ≤ 450 KB; a 1,000-resource plan ≤ 7,500,000 bytes (Maintainer decision of 2026-12-27; 300 KB and 5,000,000 before). The Maintainer confirmed on 2026-12-26 that a report of 5 MB displays completely as a PR Artifact. A larger one was not tried. |
| R9 | Breaking changes for markdown users are allowed in 2.0 (Q2), but only those listed in §2.7. Everything else in markdown output and CLI stays compatible; snapshot changes reference their §2.7 entry. |
| R10 | Binary stays dependency-free (no new runtime NuGet packages). The native ARM64 image stays within 3,525,000 bytes (1.x: 1,760,000), enforced in CI. Decided 2026-12-27 (2,350,000 before); it replaces the target of +250 KB. |
| R11 | Accessible: semantic headings/tables/`<details>`, keyboard operable, never colour alone (icons + text, as in markdown), light/dark via `color-scheme` and `light-dark()`. |
| R12 | **Browser target: the latest stable Chromium-based browsers** (Chrome, Edge, and the Chromium engine of the PR Artifacts preview). Use any feature shipped in current stable Chromium, with no fallbacks or polyfills. Other browsers only have to show the content readably. |

### 2.3 CLI

```
tfplan2md plan.json --format html -o review.html
tfplan2md plan.json -o comment.md --html-output review.html --principal-mapping ids.json
```

- Shared options apply to both formats: `--show-unchanged-values`, `--hide-unchanged-outputs`,
  `--report-title`, `--hide-metadata`, `--principal-mapping`, `--no-resolve-guids`,
  `--code-analysis-*`, `--drift*`, `--ignore-azure-id-case-changes`, `--summary-name-attributes`,
  `--unresolved-guids`, `--debug`.
- `--details` sets the initial open/closed state of resource sections in HTML.
- `--render-target` and `--template` are markdown-only. With
  `--format html` they are rejected (explicit flags) rather than silently ignored. With
  `--html-output` they apply to the markdown file only; `--template summary` does not shorten
  the HTML.
- Rejected combinations, checked before reading stdin: two HTML destinations, the same
  path for both outputs, an output path equal to the input.
- Exit codes unchanged; both files are written before exit code 10 (SARIF threshold).

### 2.4 Parity checklist (derived from `docs/features/`)

Each line is "done" when the HTML shows the same facts and a snapshot test exists.

| Area | Features |
|---|---|
| Report frame | title (016), metadata line (087), plan status/errors/warnings and Terraform 1.15 actions (130), summary with type breakdown (004), no-op handling, debug section (026) |
| Structure | module grouping, parent-child grouping (046, 047, 097), imports/moves/forget/deposed (038), refactoring opportunities (118) |
| Attribute diffs | generic attribute tables and complete-attribute rendering (146, 163), unchanged values (010), large values with inline diff (013), known-after-apply (106), sensitive masking, compact collection diffs (148), name-matched object lists (158), replacement reasons and inline relevant attributes (011, 138), Azure ID case filter (107) |
| Values | consistent formatting and semantic icons (014, 035), Azure resource ID formatting (015, 042), tag badges, GUID/display-name resolution with legends (043, 086, 098, 147) |
| Provider views | firewall network/application/policy rules (002, 040), NSG rules (012), role assignments incl. ABAC conditions (005, 008, 159), AzApi body/outputs/doc links (028, 033, 034, 111), Azure AD/MsGraph incl. group members and app role assignments (036, 124), Azure DevOps variable groups, build definitions, group/team members and user entitlements (027, 096, 098, 123) — ✔ all done |
| Other sections | outputs (100), drift and drift noise reduction (145, 166), static analysis findings and tool column (037, 039), AzDO `HAS_CHANGES` variable (116 — CLI behaviour, format-independent) |

No line is open (checked against the code on 2026-12-22). Outputs are formatted by name and drifted IDs resolve to names,
as in markdown. Accepted differences are in the Handoff of 2026-12-22 ("Beta preparation, parity") in
[decisions.md](decisions.md).

### 2.5 Quick wins included in 2.0

Most of these are CSS-only on Chromium, so they also work if the PR Artifacts sandbox blocks
scripts. §3.5 lists the techniques. Every popover opens on keyboard focus as well as on hover, has an
accessible name, and is built from shown values only, so it never holds a sensitive value (R7).

| Quick win | HTML + CSS only | JS adds |
|---|---|---|
| Verdict banner (destroys, replacements, findings, plan errors), sticky summary | ✔ | — |
| Module/resource navigator with change counts, findings marks (number and highest severity), deep link per address, current-section highlight | ✔ (`:target`, scroll-spy) | — |
| Filter by action, module, provider, type, "has findings" | ✔ (checkboxes + `:has()`) | — |
| Live counts of the filtered set | ✔ (CSS counters + anchor positioning, verified in step 0) | — |
| Expand/collapse all; "changed only ↔ all attributes" | ✔ (toggle + `::details-content`) | Expand/collapse all set each section's `open`, so its own toggle still works afterwards |
| Inline ↔ side-by-side diff for large values (one table, two layouts), word-level highlight | ✔ | — |
| Identity chips: name shown, full GUID/ID in a popover on hover, focus or click; the identifier table stays | ✔ (`popover` + `interestfor` + anchor positioning) | — |
| Findings on attributes: the attribute row shows the worst severity, and its popover gives each finding's rule, severity and message on hover, focus or click; the findings section stays | ✔ (`interestfor` + `popover="hint"`) | — |
| Large-value preview: hovering or focusing the "large value" link shows the first lines (or first changed lines) of the value, at most 6 lines of 100 characters; the full value stays in its section and dialog (R8) | ✔ (`interestfor` + `popover="hint"`) | — |
| Port explanations: a port or port range in a port attribute's value explains its well-known ports (SSH 22, RDP 3389, SQL Server 1433, …) on hover, focus or click, from a built-in table (R6) | ✔ (`interestfor` + `popover="hint"`) | — |
| Full view of a large value in a dialog | ✔ (`<dialog>` + `commandfor`) | — |
| Theme toggle (light/dark/auto) | ✔ (radio + `:has()`, not persisted) | — |
| Find in page that opens collapsed sections | ✔ (Ctrl+F with `<details>` / `hidden="until-found"`) | — |
| Search box with filtering over addresses and summaries | — | ✔ |
| Copy resource ID | select all with one click (`user-select: all`) | clipboard button |
| Keyboard navigation (`j`/`k`, `/`, `e`) | Tab order and anchors | ✔ |

### 2.6 Deferred to 2.x (after 2.0)

Mark-as-reviewed with progress and saved review state (Q3), dependency graph / blast radius (C#-laid-out SVG), forced-replacement cause chain diagram,
firewall/NSG rule matrix and packet trace, role-assignment scope tree, `--context <file>`
(owners, notes, CIDR labels — the `network-map.json` experiment), `--previous-plan`
comparison, risk rules, cost adapter, the prototype's analysis ideas (count index-shift,
missing `moved {}`, fingerprinting, payload decoding). Each becomes its own pre-release item.

Added from the maintainer's preview feedback on the AzureRM views (2026-12-21), not scheduled yet:

- **Role permissions in a popover:** an Azure RBAC or Entra role chip shows the role's actions, not-actions and data
  actions on hover, focus or click. It needs the built-in role permissions compiled into the binary (R6 allows no
  lookup at run time). The role names alone are 36 KB today (`AzureRoleDefinitions.json`, 473 roles). With their
  permissions, the estimate is 0.6–1.3 MB of raw strings for Azure and Entra together, or about 80–150 KB if
  compressed, which is most of the +250 KB that R10 allowed for all of 2.0 at that time. Measure the NativeAOT delta with a
  prototype, and decide whether to compress or limit it to the roles a plan references (custom roles cannot be shown)
  before scheduling it.
- **Syntax highlighting of large values:** JSON- and XML-like large values (azapi bodies, policies, templates) get
  token colours in the line diff and the full view. The tokenizer is server-side C# without dependencies: detect the
  format from the value (it parses as JSON, or starts with `<` and is well-formed), then wrap tokens in elements whose
  colours come from theme tokens, so light and dark mode and the contrast check cover them. Other formats (YAML, HCL,
  PowerShell) only where the detection is reliable. Watch R8: the markup adds bytes to every highlighted line.

### 2.7 Breaking changes in 2.0

Allowed (Q2), each listed here with migration guidance for the release notes. Candidates, to
be confirmed one by one:

| Change | Migration |
|---|---|
| Remove the deprecated `--large-value-format` option (today it only throws a deprecation error) | Use `--render-target` |
| Markdown shows the names of networks and IP addresses from the plan without a new option: `10.20.4.0/24 (snet-app)` (approved 2026-12-27, [specification](specification-network-names.md)) | `--no-network-names` gives the old text |
| *(add further cleanups here as they are decided)* | |

### 2.8 Non-goals

The Maintainer decided on 2026-12-27 that the HTML report does not support these. Do not add requirements, rules or tests
for them, and do not report them as findings in a review.

- **Phones and other narrow windows.** The narrowest supported width is 1052 pixels, GitHub's default view of a PR
  Artifact.
- **Printing on paper.** There is no print stylesheet.
