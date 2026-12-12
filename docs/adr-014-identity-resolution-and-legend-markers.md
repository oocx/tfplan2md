# ADR-014: One Identity Resolver and Deferred Identity Markers for Name-Only Cells

## Status

Accepted (feature 147, [design](features/147-guid-display-name-resolution/design.md))

## Context

Feature 147 makes every displayed identity value pass through one resolver and changes how resolved
identities look: the table cell shows the icon and name only, and a collapsed per-resource
`🆔 Identifiers (N)` legend lists the full ID and where the name came from. Three rules make this
harder than a formatter change:

1. **Order of first appearance.** Legend rows follow the order in which identifiers appear in the
   resource's output: summary line, attribute table, member tables, `Large values`.
2. **Same name, different IDs.** When two different IDs shown in one resource resolve to the same
   name, each of them shows its ID inline. Whether a value collides is only known once every value
   of the resource has been formatted.
3. **Formatting happens in two phases.** Summary lines, resource-specific tables (role
   assignments, Azure DevOps build definitions), parent-child member rows and large-value
   classification are formatted at model-build time, stage by stage across all resources
   (`ReportModelBuilder`). Generic attribute tables, compact collections and drift are formatted at
   render time. Formatting goes through about a hundred static helper call sites that receive a
   `ValueFormatterRegistry`, never the resource they format for.

The codebase already solves a similar problem for sensitive values: `SensitiveValueTokens` places
opaque private-use-area tokens into masked state at build time and `MarkdownWriter.Build`
replaces them in the finished report (issue 167, scope D).

## Options Considered

### Option A: Deferred identity markers finalized per output scope (selected)

Formatters write the presentation text eagerly (icon and name, escaped by the existing helpers
for their context) and append an invisible **identity marker** (`<n>`) right after the
name. The marker refers to an entry in a run-scoped marker table holding the identifier, the name,
the source and whether the occurrence may receive an ID suffix. Each output scope (a resource's
`<details>` block, a drift entry) is finalized after it is rendered: the finalizer scans the
scope's text in order, builds the legend rows, finds names shared by different IDs, replaces each
marker with nothing or with ` (<id>)`, and inserts the legend at the scope's legend anchor.

- **Pro:** Works the same for build-time and render-time formatting, because it operates on the
  final text of a scope.
- **Pro:** Exact semantics: only values that reach the output are listed, in output order, and
  collisions are decided on what is shown.
- **Pro:** Escaping stays where it is. The deferred part is only the optional ID suffix, and IDs
  (GUIDs, keywords, descriptors) contain no character that needs escaping in markdown code spans,
  HTML `<code>` or fenced text.
- **Pro:** No signature changes at formatting call sites. Formatters reach the marker table through
  constructor injection, and static sites reach it through the `ValueFormatterRegistry` they already
  receive.
- **Con:** Strings carry invisible characters until finalization. Code that compares, measures or
  character-diffs formatted text must know about markers. This is mitigated by three rules:
  markers are interned per identity occurrence, so equal identities produce equal strings; length
  checks measure text with markers removed; character diffs treat a value containing a marker as
  one unit.
- **Con:** A marker that escapes every scope would be invisible garbage. `MarkdownWriter.Build`
  removes leftover markers and anchors as a safety net, as it does for sensitive tokens.

### Option B: Structured identity values in the report model

Replace formatted strings in view models (`AttributeChangeModel`, child rows, summary parts,
provider view models) with structured values that carry identity segments, and format them once
per resource at render time.

- **Pro:** No hidden characters; the model states what is an identity.
- **Con:** Touches every provider view model, row extractor and summary factory, plus the helpers
  that build them. That is a rewrite of most of the rendering layer for one feature, with a high
  regression risk across about 90 snapshots. Rejected for this feature; it remains possible later
  and would replace the markers without changing the output.

### Option C: Per-resource ledger on a resource-bound formatter registry

Bind a `ValueFormatterRegistry` view to the current resource and let identity formatters record
their results in that resource's ledger; decide collisions from a pre-pass over the resource's
state.

- **Pro:** No hidden characters.
- **Con:** Records calls, not output: `IsLargeValue` checks, compact-display probes and values that
  are later filtered out also call the formatters, so the legend would list values that are not
  shown, in call order rather than output order.
- **Con:** Build stages run across all resources stage by stage, and parent-child merging formats
  child rows for a different resource than the one being processed, so a "current resource" is not
  well defined at build time. Rejected.

### Option D: Plan-wide collision detection

Decide "same name, different IDs" across the whole plan instead of per resource, so formatters need
no resource context.

- **Con:** Shows IDs inline in resources where no collision is visible, which the specification
  does not ask for, and still needs a mechanism for the per-resource legend. Rejected.

## Decision

Adopt **Option A**.

1. **One resolver.** `IIdentityResolver` (core, `MarkdownGeneration/Identity`) decides
   eligibility (standalone GUID, or a keyword under a path hint), randomness (RFC 4122 version 4),
   path hints, source precedence (mapping file, plan resources, built-in catalogs) and ambiguity.
   Sources and path hints are abstractions; Microsoft Entra data lives in `Platforms/Azure/Identity`,
   resource-type knowledge comes from provider capabilities (`IIdentityKindProvider`).
2. **Existing resolvers keep choosing names.** Attribute-specific formatters (principals, roles,
   tenants, subscriptions, management groups, app roles, Azure DevOps entities) keep their lookup
   logic and report a `ResolvedIdentity` through the shared `IdentityPresenter`.
3. **Markers.** `IdentityPresenter` returns the eager text with a marker for name-only cells, the
   legacy inline format without a marker when `--no-resolve-guids` is set. Summary lines use the
   same marker as cells: name only, with the ID suffix on a same-name collision. A line takes the
   name from the formatter that writes the attribute's cell (`SummaryLineIdentity`), so the two
   cannot disagree; an ambiguous ID stays raw with its candidates marker. A name without a
   marker (it comes from the resource's own attributes) keeps its ID on the line, because no legend
   row lists it. (Until the UAT decision of 2026-12-12, summary lines kept their text and used a
   marker that never received a suffix.)
4. **Scopes.** `ReportRenderer` finalizes each resource and the drift renderers finalize each drift
   entry through `MarkdownWriter` identity scopes. The legend goes to the scope's legend anchor, or
   before the scope's closing `</details>` when the renderer emits no anchor.
5. **Safety.** `MarkdownWriter.Build` strips leftover markers and anchors. Character-level diff
   helpers do not split a value that contains a marker.

## Consequences

- `MarkdownGeneration` stays provider-agnostic; no new architecture exemption is needed.
- The attribute completeness invariant (ADR-013) keeps holding: a GUID that moves out of a cell is
  still inside the resource's `<details>` block, in its legend.
- With `--no-resolve-guids` no marker is created, so output matches the output before feature 147.
- New formatting code that writes identity text must go through `IdentityPresenter`; a formatter
  that writes a name without a marker produces a name-only cell with no legend row. Code review
  checks this, and the `--no-resolve-guids` baseline tests catch formatters that change legacy
  output.
- If Option B is ever adopted, markers can be removed without changing the output.
