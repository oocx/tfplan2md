# Feature 171: HTML output (tfplan2md 2.0) — architecture

**Status:** Approved by the maintainer 2026-12-20 · Work item 171 · Branch `feature/171-html-output`

Section numbers are shared by the four documents of this work item: [specification.md](specification.md) (§0, §2), [workflow.md](workflow.md) (§1), [architecture.md](architecture.md) (§3) and [decisions.md](decisions.md) (§4).

## 3. Architecture

### 3.1 Where the three proposals agree (adopted)

All three, independently, and the 2026-12-16 decision ("Option C") converge on:

- **One CLI, one parse and analysis pass, two independent renderers.** HTML is an
  `OutputFormat`, not a `RenderTarget` (render targets stay markdown dialects).
- **Server-rendered HTML** from a hand-written, encode-by-default `HtmlWriter`; JS only
  enhances. No Razor, Markdig, Scriban, JS framework, graph library or web font.
- **Masking before rendering**; neither renderer sees raw state.
- **CSS-first:** interactivity is declarative HTML plus modern CSS for current Chromium (§3.5).
  The JS asset stays small and only covers search, clipboard and keyboard.
- **Assets** are plain `.css`/`.js` files in the repo, embedded as UTF-8 bytes by a
  generalised `JsonEmbedGenerator`, which also emits CSP `sha256` hashes at build time
  (no runtime crypto — it would pull OpenSSL into the scratch image).
- **NetArchTest boundaries**, size gate kept, Playwright for behaviour, no-JS and
  no-network tests.

### 3.2 Where they differ, and the choice

| Question | Gemini | `.tmp` | Codex | **Choice** |
|---|---|---|---|---|
| Provider custom views | Format-neutral `SemanticSection` IR (5 closed block types) rendered by both formats | `IHtmlResourceView` per type + generic view + **markdown→HTML bridge** for unmigrated types | Providers contribute typed facts; HTML views "claim" fields; generic rows otherwise | **Codex/.tmp hybrid:** providers produce **format-neutral view models** (data only); each format has its own small renderer per view model; unclaimed fields always fall through to the generic HTML rows. No bridge, no universal section IR. |
| Order of work | Extract `Reporting` fully first (phases 0–2) before any HTML | HTML first on existing model, neutral namespace later | Extract a safe read model first, then a static slice | **Strangler:** HTML renderer starts on today's `ReportModel`; each pre-rendered markdown field is replaced by a structured value *when HTML first needs it*. Boundary `HtmlGeneration ↛ MarkdownGeneration` enforced by 2.0 final, not day one. |
| JSON data island | Full scrubbed model (search, graphs, identities) | Index only, no values | None unless needed; `data-*` attributes | **None in 2.0.** `data-*` attributes on rendered elements drive filtering. An index (never values) is added when the graph arrives. |
| Diagram layout | Vanilla JS layered DAG | C# layout → static SVG | Deterministic C# layouts | **C# → static SVG** (visible with scripts blocked — matters for PR Artifacts). Deferred past 2.0 anyway. |
| Review state | `localStorage` keyed by plan hash | `localStorage`, export to markdown checklist | No storage | **Deferred past 2.0** (Q3) |
| `--show-sensitive` + HTML | Allowed, warning banner | Same as markdown | Rejected in first release | **Rejected** (Q1) |

**Why no markdown→HTML bridge:** it is a throw-away 300-line markdown parser, produces
markdown-quality HTML for exactly the views that matter most (firewall, NSG, roles), and the
repo rule is one implementation per job. Pre-releases may ship with gaps flagged in the report
instead.

**Why no universal section IR (yet):** forcing today's markdown custom renderers through a
neutral block tree while keeping snapshots byte-identical is the most expensive part of the
Gemini plan and an abstraction nobody needs before the second format exists. The view-model
split shares what is expensive (matching, diffing, provider knowledge) and duplicates only
what is cheap (layout). If the HTML views turn out to be mostly the same tables, extract the
common blocks then.

### 3.3 Building blocks

```mermaid
flowchart LR
    CLI --> Parsing
    CLI --> CodeAnalysis
    Parsing --> Analysis["Analysis<br/>(ReportModelBuilder stages, masking,<br/>identity, drift, matching)"]
    CodeAnalysis --> Analysis
    Providers -. "view-model factories,<br/>filters, identity kinds" .-> Analysis
    Analysis --> Model[("Review model<br/>structured values, no markup")]
    Model --> MD["MarkdownGeneration<br/>+ RenderTargets"]
    Model --> HTML["HtmlGeneration"]
    Providers -. "markdown views" .-> MD
    Providers -. "HTML views (opt-in)" .-> HTML
```

| Namespace | Owns | May depend on |
|---|---|---|
| `Reporting` (new, grown by moving code out of `MarkdownGeneration`) | Review model, stages, masking, identity resolution, drift, structured values (`DisplayValue`, `ResolvedIdentity`) | Parsing, CodeAnalysis, Platforms (neutral parts) |
| `MarkdownGeneration` | Existing renderers, `MarkdownWriter`, PUA identity markers (ADR-014), target rewrites | Reporting, RenderTargets |
| `HtmlGeneration` (new) | `HtmlReportRenderer`, `HtmlWriter`, sections, generic resource view, diff view, asset registry, (later) diagrams | Reporting only |
| `Providers.*` | View-model factories (neutral), `Markdown/` and `Html/` view folders per provider | Reporting; their own format folders may use the matching writer |

New boundary tests: `Reporting ↛ {MarkdownGeneration, HtmlGeneration, Providers}`,
`HtmlGeneration ↛ {MarkdownGeneration, Parsing}`, `MarkdownGeneration ↛ HtmlGeneration`,
`HtmlWriter.TrustedRaw` callable only from `HtmlGeneration.Assets`.

### 3.4 Key mechanisms

- **Structured values.** The value formatters return `DisplayValue`: a list of `DisplayPart`s (text, code or
  separator, with the identity a part stands for), not markdown. `DisplayValueMarkdown` is the only place that turns parts
  into markdown; the markdown report uses it and its output is unchanged. HTML gets the same parts through
  `IValueDisplayFormatter` (`Reporting/Values`; implemented by `ValueDisplayFormatter`), so `HtmlGeneration` depends on
  neither `MarkdownGeneration` nor the providers. Nothing reads markdown back. A value that is masked never reaches a
  formatter; the caller writes the placeholder.
- **Outputs and drift.** Both formats format an output by the name of the output (`FormatOutput`) and resolve drifted IDs
  with `DriftIdentityFormatter`. In HTML, `DriftValues` holds the names, name collisions, popovers and the
  "🆔 Identifiers" legend of one drifted resource. A collection that is masked on one side shows one placeholder for both.
- **Identities.** HTML collects typed identity occurrences per section and writes the legend
  directly; no PUA markers in HTML. Same precedence and ambiguity rules (feature 147).
- **Completeness by construction (ADR-013).** Each resource starts from the complete set of
  eligible field rows. A provider HTML view claims a field only by rendering it in full;
  unclaimed fields render generically. The attribute-completeness invariant test runs against
  both formats.
- **`HtmlWriter`.** `Text()` and attribute setters always encode; no string-concatenation
  API; `TrustedRaw` only for embedded assets/SVG. Resource, module and large-value IDs come from addresses, so they can be
  linked; popovers and dialogs have short numbered IDs (`ElementIds.Next`), which only their own buttons use.
- **Security.** CSP `default-src 'none'; img-src data:; style-src 'sha256-…'; script-src
  'sha256-…'; base-uri 'none'; form-action 'none'`. JS uses `textContent`/`createElement`
  only, and does search, clipboard, keyboard and the Expand all / Collapse all state; the last is a
  deliberate exception (§4, 2026-12-20), because CSS cannot set `open`. Sentinel-secret test greps the whole output; hostile-input test covers
  `</script>`, quotes, `javascript:`, U+2028.
- **Links out of the report.** The only one is the API documentation of an azapi type
  (feature 033). `HtmlWriter.StartDocumentationLink` accepts only addresses below
  `https://learn.microsoft.com/`, from the mapping table built into the binary, and adds
  `target="_blank" rel="noopener noreferrer"`. The reader clicks it; the report requests nothing.
- **Rule and member tables.** `ElementTableBuilder` (`Reporting/Tables`) builds a neutral `ElementTable` from the masked
  state (`ElementState`) and the attribute rows (`ElementRowPaths`). `ElementTableView` writes the table,
  `ElementCellView` its values and `ElementChangeIcon` the change icons.
- **AzApi views.** `AzApiFacts` (`Providers/AzApi/Models`) and `JsonPayload` (`Reporting/Payloads`, written by
  `HtmlGeneration/Views/JsonPayloadView`, shared with MsGraph) are neutral models
  built from the attribute rows and the masked state. The view shows the unchanged metadata as
  facts, then the generic table, then one section each for `body` and `output`,
  with the ABAC condition of a role assignment after the body. Rows
  that share a path form a group. A list of simple objects becomes a table only when the table
  shows every row of the list and fits the default preview width. A payload given as JSON text is
  read as an object first. Terraform's marks alone decide which values are hidden, as in markdown.
- **MsGraph and Azure AD views.** `msgraph_resource` and `msgraph_update_resource` show `body` and `output` as payload
  sections and the settings the report set aside from the diff as "Provider settings" facts. `azuread_group` has one member
  table (`AzureAdGroupMembers`: the elements of the inline `members` row and the merged `azuread_group_member` resources,
  which keep their own cards). The other azuread types register a view without parts, because the summary line and the
  generic table already show what markdown shows.
- **Azure DevOps views.** `AzureDevOpsVariableTable`, `AzureDevOpsMembers` and `BuildDefinitionBlocks`
  (`Providers/AzureDevOps/Models`) are neutral models over the attribute rows and the masked state. The variable table
  shows the rows that the shared model already masks for both formats (`AzureDevOpsSecretRows`), so a
  plan that marks the whole `variable` set sensitive still shows the values of variables that are no secrets. A build
  definition block becomes facts only when it is one-sided or unchanged; a changed block stays in the attribute table.
  Groups, teams and membership resources share `MemberTableView` with `azuread_group`. Other types keep the generic card.
- **Composition.** `CompositionRoot` composes HTML services only when HTML is requested; the
  workflow renders requested outputs sequentially from one model and publishes both before
  returning the exit code.

### 3.5 CSS-first interactivity and CSS architecture (Chromium only)

#### 3.5.1 Interactivity techniques

The renderer writes state as real form controls and attributes (`data-action`,
`data-module`, …) and CSS reacts to them. There is no client-side state model.

| Need | Technique |
|---|---|
| Facet filters | Checkboxes in a `<form>` in the toolbar; `body:has(#fa-delete:not(:checked)) [data-action=delete] { display: none }`. The CSP is static, so open-ended values (modules, providers, resource types) get numbered slots (`data-fm`/`data-fp`/`data-ft`: 48, 16 and 64), and the stylesheet generator writes one rule per slot into the `state` layer; the last slot of each holds "N other …". A filter marks what it leaves out with the registered, non-inherited `--filtered: 1`, and `display: if(style(--filtered: 1): …)` turns the mark into display. A filtered card with merged children becomes `display: contents` and hides only its own parts (a `@container resource style(--filtered: 1)` query), so its matching children stay as cards of their own; the navigator does the same. Screen only: print shows everything |
| Filtered counts | CSS counters skip `display: none` elements. The counter runs over a flat, visually hidden "tally" list (one `aria-hidden` item per card, merged children included and not nested, with the card's facet attributes) placed before the toolbar, and the toolbar shows it with `::before { content: counter(shown) }`. Counters cannot reach out of size containers (`main` and the cards are `inline-size` containers), which rules out counting the cards themselves; with the tally in document order no anchor positioning is needed |
| Expand all / changed-only | A toggle plus `:has()`, which overrides `::details-content` visibility; `interpolate-size: allow-keywords` for animation. This override is the no-script fallback for Expand all / Collapse all: the script sets or clears `open` on every resource card instead (a click on the checked option applies it again, "As rendered" restores each card's written state) and marks the root `data-script`, which turns the override off, so each card's own toggle still works and its exposed state matches what is shown (§4, 2026-12-20) |
| Exclusive sections, tabs | `<details name="…">`, or radio groups with `:has()` |
| Identity and value popovers | `popover` on a button around the chip, positioned by the implicit invoker anchor and `position-area` with fallbacks. A shortened Azure resource ID gets a 🔗 button with the full ID. Every invoker (`ValuePopovers.Invoker`) has `interestfor` (opens on hover and keyboard focus) and `popovertarget` with `popovertargetaction="show"` (opens on click or tap; with the default toggle, a click after hovering closed the popover again). Invokers carry an `aria-label`; popovers carry `aria-label` and `role` `group` (identity, full ID: they hold a copyable value) or `tooltip` (text only) |
| Findings on attributes | The row header's severity marker is an invoker; its `popover="hint"` sits in the same `<th>` and lists rule, severity, tool and message of each finding on the attribute, worst first. Hidden in print, where the findings table has the same facts |
| Large-value preview | The "large value, shown below" link has `interestfor` (a click still follows the link). The preview is a `popover="hint"` written after the large-value section: the first lines, or for a change the first changed lines, at most 6 lines cut to 100 text elements. It is the only extra copy of a large value and is bounded whatever the value's size (R8, `HtmlHoverContentTests`) |
| Port explanations | `WellKnownPorts`, a static table compiled into the binary (R6), explains about 60 common ports. A value of an attribute whose last path segment has the word `port` or `ports` (`from_port`, `destination_port_ranges`, `targetPort`) is an invoker when it is a port, a range or a list that holds a well-known port; a range lists the first five and counts the rest. One `popover="hint"` per distinct value, written once at the end of the document (`PortPopovers`). A masked value is never looked at (R7) |
| Value explanations | `IValueExplainer`s describe one value; general ones (IPv4 range, ISO 8601 duration) are in `HtmlGeneration/Explanations`, provider ones come through `IHtmlInsightProvider`. `ExplanationPopovers` combines all explanations of a value, and those of a changed value's two sides, into one `popover="hint"` per distinct text for the whole report. A hidden side is neither explained nor compared (R7) |
| Resource previews | `PlanResourceIndex` finds the plan resource behind an ID, a reference or a name; masked values are not in the index. `ResourcePreviews` collects one popover per target for the whole report, and takes over what the replaced popover contained (full reference, full ID, identity). Printed like those popovers (`data-print`). If a preview fits on neither side of its link, `@position-try` rules give it the free space of one side, and it scrolls |
| Change map | Links in nested groups that hold what their squares share (module, action, type), so a square costs about 70 bytes. Filters mark what they leave out with `--filtered: 1`, and container style queries dim the squares; the same rules hide cards. The highlight is a radio group |
| Same changes | `Reporting/SameChanges` compares the rows of the report, and the raw states as a check: an attribute that changes without a row is a change too. A row with a hidden or unknown side has no key, so it equals nothing (R7). `PlanInsights` holds the groups with their ids, so cards and filters know them before the section is written. `data-same` marks the equal ones for the filter |
| Replacement causes | `Parsing/ConfigurationModule` reads the references of the configuration, `Reporting/Causes/ReferenceTracer` follows them through module inputs, outputs and `each.value`, and `CauseFinder` accepts a source only when the plan names no other one. The drawing is a nested list; a container query decides between left-to-right and top-to-bottom. `CauseTable` writes the same data as a table |
| Review notes | A `ReviewNoteSource` belongs to one view and finds `ReviewNote`s in the masked model. Providers contribute sources through `IHtmlInsightProvider`. The card shows each note, and the verdict counts them and links to the cards |
| Large-value dialog | The large value sits inside a `<dialog>` that CSS shows in place while it is closed; a `command="show-modal"` / `commandfor` button opens the same element as a modal, so the value is written once (R8) |
| Diff layout switch | One diff, written once: unchanged lines, then each run of changed lines as a hunk of `<del>`/`<ins>` lines with the changed words in `<mark>`. A radio sets `--diff: split` and a style container query lays each hunk out as a two-column grid. Content is never duplicated, which keeps R8. |
| Theme | `color-scheme` + `light-dark()`; a three-way radio overrides `prefers-color-scheme` |
| Navigation | `:target` highlight, `scroll-padding` under the sticky toolbar (no additional `scroll-margin`: the scroll-spy would highlight the card above), scroll-spy via `scroll-target-group` / `:target-current` |
| Large plans | `content-visibility: auto` + `contain-intrinsic-size` on resource cards |
| Layout | Container queries, nesting, `@layer`, `@scope` per component (§3.5.2) |

Rules: a control that is not native (`<input>`, `<button>`, `<details>`, `<dialog>`) needs
an accessible name and keyboard focus. Hidden-by-filter content stays in the DOM (it is not
removed), and the verdict banner is never filterable. Each technique gets a Playwright test
with scripts disabled.

The script (`Assets/js/report.js`, embedded with its SHA-256 in `script-src` like the
stylesheet) adds only search (it hides misses with `data-search="miss"`), copy buttons
(`navigator.clipboard`, falling back to selecting the text and `execCommand('copy')`), the
`j`/`k`/`e`/`/` keys, and the Expand all / Collapse all state described above. It reads and writes text with `textContent` and `createElement`, and uses
no storage, cookies or origin. Without it the search field and key help stay `hidden`, and
copyable values are `user-select: all`.

#### 3.5.2 CSS architecture and visual style

**Approach.** Semantic elements carry most of the styling. Only a component's root element
gets a class (`.resource`, `.attr-diff`, `.summary`), each component is styled inside its own
`@scope`, and state comes from what the HTML already carries: `[open]`, `:checked`,
`aria-current`, `[data-action=delete]`. There are no BEM-style modifier classes (`@scope`
already prevents the leaks BEM naming guards against) and no utility classes (they need a
build tool, against R10, and lengthen every element's markup, against R8).

**Markup.** `<header>` holds the summary banner, `<nav>` the table of contents, `<main>` the
report and `<search>` the filter and search form. Each module is a `<section
aria-labelledby>`, each resource an `<article>`, and collapsible parts use
`<details>`/`<summary>`. Attribute diffs are real `<table>`s with `<caption>` and
`<th scope>`, removed and added text uses `<del>`/`<ins>`, values use `<code>`, and metadata
uses `<dl>`. The report style guide's "Data is Code, Labels are Text" rule carries over:
values in `<code>`, labels as plain text.

**Cascade layers.** The stylesheet starts with one fixed order:

```css
@layer reset, tokens, base, layout, components, state, utilities, print;
```

- `state` sits above `components`, so filter rules
  (`body:has(#f-delete:not(:checked)) …`) win without `!important`.
- `print` comes last. It opens every `<details>` (through `::details-content`) and hides the
  toolbar and other controls.
- No rule sits outside a layer, because unlayered CSS beats every layer. A test checks the
  combined stylesheet for this.

**Scope.** One `@scope` per component. A component that can contain itself or another
component sets a lower boundary, so its rules stop there:

```css
@layer components {
  @scope (.module) to (.module) {     /* stops at nested child modules */
    :scope > header { position: sticky; }
  }
  @scope (.attr-diff) {
    del { background: var(--del-bg); }  /* plain element selectors, no leakage */
  }
}
```

**Container queries.**

- *Size:* `container-type: inline-size` on `<main>` and on each resource. In a narrow
  column, the three-column diff table (attribute, before, after) becomes stacked rows. This
  also covers the PR Artifacts iframe, whose width the report does not control.
- *Style:* the diff-layout and theme toggles set one custom property each (for example
  `--diff: inline`), and components read it with `@container style(--diff: inline)`. This
  keeps `:has()` checks out of the component files.
- *Scroll state:* `@container scroll-state(stuck: top)` gives the sticky header its shadow
  only once it is stuck.

**Tokens.** Colours are custom properties in `oklch()` with `light-dark()` and
`color-scheme`. Tints are derived with relative colour syntax
(`oklch(from var(--create) l c h / .15)`), not picked by hand. Animated values are
registered with `@property`. The action colours (create, update, replace, delete, read) use
the same meanings as the markdown emoji and always come with an icon or text, so colour is
never the only signal. A Playwright test checks text contrast of at least 4.5:1 in both
themes (R11).

**Motion and type.** `@starting-style` with `transition-behavior: allow-discrete` animates
popovers and dialogs as they open, and `interpolate-size` animates `<details>`. All motion
sits inside `prefers-reduced-motion: no-preference`. Fonts are `system-ui` and
`ui-monospace` only (web fonts cost size and would need a network request, against R4/R6),
with `tabular-nums` for counts and `text-wrap: pretty` for prose. Spacing uses logical
properties (`margin-inline`, `padding-block`).

**Visual style.** A neutral look that sits comfortably inside GitHub's PR Artifacts preview,
built from the report's own tokens; no Primer CSS is copied. The report's tokens are kept
separate from the website's, because the report must be self-contained. The website may
copy the values.

**Source and build.** Plain CSS under `HtmlGeneration/Assets/css/`: `reset.css`,
`tokens.css`, `base.css`, `layout.css`, one file per component in `components/` (named after
its root class), `state.css`, `utilities.css` and `print.css`. Native nesting means no
preprocessor. The build writes the `@layer` order statement first, appends the files in
layer order, strips comments, whitespace and other characters without a meaning, embeds the result as one `<style>` element and
puts its hash in the CSP (§3.4). There is no PostCSS or Lightning CSS (R10). Stylelint may
run in PR Validation next to `html-validate`, never in the .NET build.

**Beyond Baseline.** Style queries, `scroll-state()`, anchor positioning, `interestfor`,
`::details-content` and `scroll-target-group` are Chromium-only today, which R12 allows.
`@layer`, `@scope`, size container queries, nesting, `:has()`, `light-dark()`,
`@starting-style` and `popover` are Baseline.

### 3.6 Tests and gates on the branch

| Gate | Mechanism |
|---|---|
| Markdown unchanged | Existing snapshot suite (byte-identical) |
| HTML structure | HTML snapshot tests per section/view (normalised), same tooling as markdown snapshots |
| Completeness | Attribute-completeness invariant extended to HTML |
| Self-containment & leaks | Output parsing test: no external URLs, no `<link>`, no event attributes, CSP hashes match, no sentinel secrets |
| Validity | `html-validate` on the demo outputs in PR Validation (Node already present for markdownlint) |
| Stylesheet | Every rule of the combined stylesheet sits inside an `@layer`; text contrast ≥ 4.5:1 in light and dark themes (§3.5.2) |
| Behaviour | Playwright, **Chromium only** (it exists for screenshots). The primary run has scripts disabled: filters, toggles, popovers, dialogs, deep links. A second run with scripts covers search, copy and keyboard. Any network request fails the test. |
| Size | Binary gate raised by measured delta per pre-release; demo HTML size asserted (R8) |

### 3.7 Delivery order on the branch

0. **PR Artifacts probe:** a hand-written probe page tests inline script, `:has()` filters,
   CSS counters, `popover`, anchor positioning, `commandfor`, `::details-content`,
   `localStorage`, an external request (must fail), and bodies of 1, 3 and 4 MB. Upload it with
   `gh pr-artifact publish` to the draft PR on the `oocx` account and record the results in
   `decisions.md`. They decide the JS/CSS split. In the same step, add the review-script
   changes (§1.5) and `scripts/test-2x.sh`.
1. **Seams (snapshot-neutral):** `OutputFormat`, CLI options, output jobs, `HtmlWriter`,
   asset embedding + CSP hashes, empty `HtmlGeneration`, boundary tests. Start moving
   format-neutral stages into `Reporting`.
2. **alpha.1 — static report:** frame, summary, verdict, module navigator, generic resource
   view (all attribute features of §2.4), outputs, drift, findings, debug. Provider views
   fall back to generic rows, flagged as "specialised view not yet available".
3. **alpha.2 — interactivity:** quick wins (§2.5), CSS first.
4. **alpha.3+ — provider views:** one provider per step (AzureRM firewall/NSG/roles, AzApi,
   Azure AD/MsGraph, Azure DevOps), each with neutral view model + HTML view.
5. **beta:** parity checklist complete, size budgets set, `HtmlGeneration ↛ MarkdownGeneration`
   enforced, docs/website/README updated.
