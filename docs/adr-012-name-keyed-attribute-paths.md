# ADR-012: Name-Keyed Attribute Paths for Lists of Named Objects

## Status

Accepted (feature 158, [design](features/158-name-matched-object-lists/design.md))

## Context

Every report section that shows a resource's attributes is fed by one flat list of
`AttributeChangeModel` rows built in `ResourceChangeStage`. A row's `Name` is the flattened
JSON path, for example `http_listener[4].protocol`. Before and after values are paired by
that path, so list elements are paired by index.

Feature 158 pairs elements of qualifying lists by their `name` attribute and identifies them
as `http_listener["app-private-http"].protocol`. This changes the identity of a row, and the
same identity is consumed by the generic table, the resource summary, the large-value section,
drift (which reuses `ResourceChangeStage`), attribute filters, value formatters and icon rules,
code-analysis indicators, sensitivity masking and known-after-apply lookups.

The decision affects how any future report section, filter or formatter has to treat
attribute paths, so it is recorded here rather than only in the feature design.

## Options Considered

### Option A: Align once at flatten time; the name-keyed path becomes the row identity (selected)

A core helper walks `before` and `after` together, decides which lists qualify, pairs their
elements by name and flattens both sides into name-keyed paths. Because both sides now use the
same key for the same element, the existing key-union diff pairs elements by name without
further changes. Each row also carries the indexed path it came from (`SourcePath`), which is
the only path handed to registries, sensitivity maps and `after_unknown`.

- **Pro:** one place decides matching. Summary, large values, drift and filters receive the
  name-keyed path automatically, so they cannot disagree.
- **Pro:** registry lookups, masking and unknown detection keep using indexed paths, so their
  behaviour is unchanged and no path parser has to understand quoted keys.
- **Con:** every consumer must pick the right path: `Name` for display and identity,
  `SourcePath` for lookups. This is the rule this ADR establishes.

### Option B: Keep indexed rows; translate at each output

Rows stay indexed. The renderer, the summary builder, the large-value section and drift each
map indexed paths to names when they display them.

- **Pro:** no change to the row model.
- **Con:** pairing stays index-based, so an insertion still produces a cascade of false
  changes. Fixing that in each output means four independent matchers that can disagree.
  Rejected.

### Option C: Replace the flat row list with a tree model

`ResourceChangeModel.AttributeChanges` becomes a tree of elements and attributes.

- **Pro:** the grouped table maps directly onto the model.
- **Con:** every consumer of the flat list (about 20 files across core and providers, plus
  drift grouping and filters) would need rewriting, for a structure only the generic table
  needs. Rejected.

## Decision

Option A.

1. A row's `Name` is its display path and its identity. Elements of qualifying lists appear as
   Terraform key segments (`["name"]`). Elements of other lists keep `[n]`.
2. A row's `SourcePath` is the indexed path on the after side, or the before side when the
   element was removed. Value formatters, icon rules, attribute change filters, large-value
   classification and code-analysis indicators receive `SourcePath`, never `Name`.
3. Sensitivity and `after_unknown` are looked up per side with that side's indexed path. No
   code parses a name-keyed path, apart from splitting off the top-level attribute name, which
   always precedes the first key segment.
4. Names are written in Terraform key form by one helper, `TerraformKeyPath.FormatKey`, in the
   Parsing layer so that Parsing and MarkdownGeneration share it. Writing a path into Markdown
   goes through one escaping helper that neutralises Markdown inside key segments.
5. The grouping structure (which element a row belongs to, and the element's existence on each
   side) is carried next to the flat list, not instead of it.

## Consequences

- New code that looks up anything by attribute path uses `SourcePath`. Code that displays or
  groups paths uses `Name`.
- Indexed paths in existing output are unchanged byte for byte. Only lists that qualify for
  name matching change their paths.
- Drift reuses `ResourceChangeStage`, so drift paths become name-keyed with no drift-specific
  code.
- Resource-specific renderers that read raw plan JSON are unaffected by the path change.
