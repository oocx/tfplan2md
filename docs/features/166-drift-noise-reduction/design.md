# Design: Drift Noise Reduction

Specification: [specification.md](specification.md). Section references (§1–§5) point to its
*In Scope* sections. Criterion IDs in the Test Plan (C*, R*, I*, O*) number the success
criteria in the order the specification lists them.

## Architecture & Trade-offs

The architecture choice is **not contested** (`arch_contested = false`). Every decision below
has one clearly better option. Rejected options are recorded with their reasons. No ADR: the
decisions stay inside the drift section and the parent-child relationship record, and nothing
outside this feature changes shape.

### Overview

Everything happens in the drift branch of `ReportModelBuilder`, after today's selection and
before today's grouping. Planned resource changes never pass through any new code.

```text
resource_drift ─► ResourceChangeStage ─► attribute filtering ─► display filtering ─► --drift relevant selection   (today)
                                                                                         │
                                              DriftResource (address, type, model, rows) ◄┘
                                                         │
             1. DriftIgnoreFilter ──────────────► IgnoredDriftModel (🔕)
                                                         │ remaining rows
             2. DriftCollectionClassifier ──────► CollectionAttentionDriftModel (🚩), MatchedCollectionDriftModel (🔁)
                │  uses PriorStateIndex (prior_state)    │ remaining rows (classified rows consumed)
                │  and ParentChildRelationship.DriftMatching
             3. ReadBackDriftGrouper ───────────► ReadBackDriftGroupModel (📖)
                                                         │ remaining rows
             4. GroupDrift / GroupCollectionDrift ─► DriftGroupModel, CollectionDriftModel (🌀, unchanged)
```

The order is the specification's: ignore rules remove rows before classification, read-back
detection and grouping (§3 *Effect*); classification consumes rows before read-back, so an
element attribute is never shown twice.

### 1. Where the drift pipeline lives

`ReportModelBuilder.PlanContext.cs` is already 452 lines and `ReportRenderer.cs` 612. Both
exceed the ~300-line rule, so the drift code moves out before it grows:

| New file | Content |
|---|---|
| `MarkdownGeneration/ReportModelBuilder.Drift.cs` | `BuildResourceDrift`, `DriftModels`, `SelectRelevantDrift`, `GroupDrift`, `GroupCollectionDrift`, moved unchanged from `PlanContext.cs`, then extended with the four steps above. |
| `MarkdownGeneration/Drift/DriftResource.cs` | `internal sealed record DriftResource(ResourceChangeModel Model, IReadOnlyList<AttributeChangeModel> Rows)` with `Type` and `Address` shortcuts. Each step returns new records with fewer rows; no `ResourceChangeModel` is mutated. |
| `MarkdownGeneration/Drift/*.cs` | The step classes (§2–§5). Namespace `Oocx.TfPlan2Md.MarkdownGeneration.Drift`. |
| `MarkdownGeneration/Rendering/DriftSectionRenderer.cs` | `RenderDriftSection`, `RenderScalarDriftGroup`, `EncodeDriftText`, `FormatDriftCode` moved from `ReportRenderer`, plus the 📖 and 🔕 entries and the section order (§4 of the spec). `CollectionDriftRenderer` keeps calling `EncodeDriftText`/`FormatDriftCode`, now on `DriftSectionRenderer`. |
| `MarkdownGeneration/Rendering/ClassifiedDriftRenderer.cs` | The 🚩 and 🔁 entries. |

`GroupDrift` and `GroupCollectionDrift` change their input from `ResourceChangeModel` to
`DriftResource` and read `Rows` instead of `AttributeChanges`. Their keys, order and output are
unchanged (R6, O2).

`ReportModel` keeps `Drift` and `CollectionDrift` (61 test references) and gains four
properties: `AttentionDrift`, `MatchedDrift`, `ReadBackDrift` and `IgnoredDrift` (nullable,
`null` when no rule matched). `ReportAssemblyStage` input passes them through like the
existing two. *Rejected:* one `DriftSectionModel` replacing `Drift` and `CollectionDrift`.
It is tidier, but it rewrites 61 test references for no behaviour change.

### 2. `prior_state` access (`PriorStateIndex`)

`TerraformPlan` gains `[property: JsonPropertyName("prior_state")] JsonElement? PriorState = null`.
`Drift/PriorStateIndex.cs` walks it on demand: `values.root_module.resources[]` and, recursively,
`child_modules[].resources[]`; only `mode == "managed"` resources with string `address` and
`type` and an object `values` are indexed. Every unexpected shape (missing property, wrong
kind) is skipped, never thrown. It exposes
`IReadOnlyList<PriorStateResource> ResourcesOfType(string type)`, where
`PriorStateResource(string Address, string Type, JsonElement Values, JsonElement? SensitiveValues)`.
The index is built lazily, only when at least one selected drift resource has a relationship
with `DriftMatching`.

*Options considered:*

| Option | Pros | Cons |
|---|---|---|
| **A. `JsonElement?` + defensive walker (chosen)** | Malformed or partial `prior_state` can never fail parsing; satisfies "never an error" (spec *Error behaviour*); no new source-generated types. | Walker code instead of declarative records. |
| B. Typed records (`PriorState`, `StateModule`, `StateResource`) in `Parsing` | Declarative; reusable. | A wrong JSON kind anywhere in `prior_state` throws during `TerraformPlanParser.Parse` and fails the whole report, which the spec forbids. |

### 3. Provider knowledge: `ParentChildRelationship.DriftMatching`

The seven relationships are already registered by the provider modules with `ParentIdAttribute`,
`ChildReferenceAttribute` and `InlineAttributeName`. Classification needs three more facts per
relationship, which are provider-specific and therefore stay in `Providers/<Provider>/`:

```csharp
// MarkdownGeneration/Models/DriftCollectionMatching.cs
internal enum DriftCollectionKind { Objects, Members }

internal sealed record DriftCollectionMatching(
    DriftCollectionKind Kind,
    string? ChildMemberAttribute = null,    // Members: child attribute holding the managed member(s): string or array of strings
    string? SharedScopeAttribute = null);   // Attribute that parent and child must share, e.g. resource_group_name
```

`ParentChildRelationship` gains `public DriftCollectionMatching? DriftMatching { get; init; }`
(`null` = not classified). The provider modules set it on their existing registrations:

| Module | Relationship | `DriftMatching` |
|---|---|---|
| `AzureRMModule` | `azurerm_virtual_network` → `azurerm_subnet` | `new(Objects, SharedScopeAttribute: "resource_group_name")` |
| `AzureRMModule` | `azurerm_route_table` → `azurerm_route` | same |
| `AzureRMModule` | `azurerm_network_security_group` → `azurerm_network_security_rule` | same |
| `AzureADModule` | `azuread_group` → `azuread_group_member` | `new(Members, ChildMemberAttribute: "member_object_id")` |
| `AzureDevOpsModule` | `azuredevops_group` → `azuredevops_group_membership` | `new(Members, ChildMemberAttribute: "members")` |
| `AzureDevOpsModule` | `azuredevops_team` → `azuredevops_team_members` | `new(Members, ChildMemberAttribute: "members")` |
| `AzureDevOpsModule` | `azuredevops_team` → `azuredevops_team_administrators` | `new(Members, ChildMemberAttribute: "administrators")` |

DNS zone relationships stay `null` (spec Out of Scope). The core classifier names no provider
type, so the provider-isolation rule holds.

`SharedScopeAttribute` implements the specification's "the parent's name in the same resource
group". The existing planned-change grouping matches by name only; it is not changed (Out of
Scope: parent-child tables in Resource Changes). In `prior_state`, two NSGs with the same name
in different resource groups are realistic, so classification checks the resource group.

*Options considered:*

| Option | Pros | Cons |
|---|---|---|
| **A. Descriptor on the existing relationship (chosen)** | Reuses parent and child reference attributes already registered; one place per relationship; three small init properties in provider modules. | `ParentChildRelationship` gains a field used only by drift. |
| B. Separate `IDriftCollectionClassifier` registry with one provider class per relationship | Fully separate from planned-change grouping. | Duplicates the reference attributes; seven classes doing the same comparison; more wiring in `CompositionRoot` and the module interface. |
| C. Hard-code the seven relationships in `MarkdownGeneration` | Least code. | Violates the provider-isolation hard stop. |

### 4. Ignore rules (§3)

**Rule model** (`Drift/DriftIgnoreRule.cs`, `Drift/DriftPathTokenizer.cs`):

- `internal static bool TryParse(string text, out DriftIgnoreRule? rule)`. The resource type is
  the text before the first `.` (Terraform types contain no `.`). It must be `*` or non-empty.
  The rest is the attribute path, tokenised by `DriftPathTokenizer` into segments: a bare
  name (`size`), an index (`[0]`), a quoted key (`["route-b"]`, with the escapes
  `TerraformKeyPath.FormatKey` writes) or the wildcard `[*]`. Invalid: no `.`, empty type,
  empty path, an empty segment (`a..b`), an unclosed `[` or `"`, a stray `]`.
- `Text` keeps the rule as written; it is the dedupe key and the 🔕 label.
- `bool Matches(string resourceType, string attributePath)`: type equal (ordinal) or `*`;
  the row path is tokenised the same way; the rule's segments are a prefix of the row's
  segments; `[*]` matches any index or quoted-key segment, not a bare name.
- The row path is `AttributeChangeModel.Name`, which is exactly what drift entries display
  (name-keyed per ADR-012). Collection rows (Feature 148) and order rows have the collection
  path as `Name`, so `azuread_group.members` and `azurerm_network_security_group.security_rule`
  match them.
- The expected-form text lives in one constant:
  `expected <resource type>.<attribute path>, for example azuredevops_git_repository.size`.

**Rule set** (`Drift/DriftIgnoreRuleSet.cs`): `internal sealed class DriftIgnoreRuleSet` with
`static Create(IEnumerable<DriftIgnoreRule> inOrder)`, keeping the first occurrence of each
`Text`, and `IReadOnlyList<DriftIgnoreRule> Rules`. `DriftIgnoreRuleSet.Empty` is the default.
`ReportModelBuilderOptions` gains `DriftIgnoreRuleSet? DriftIgnoreRules = null`.

**Filter** (`Drift/DriftIgnoreFilter.cs`): for every row of every selected `DriftResource`, the
row is removed when any rule matches. Each matching rule (not only the first) records the
resource address, so every rule line in the note is truthful. Output: filtered resources and
`IgnoredDriftModel { int ResourceCount; IReadOnlyList<IgnoredDriftRuleModel> Rules }` with
`IgnoredDriftRuleModel(string Rule, IReadOnlyList<string> Addresses)`, rules in rule-set order,
addresses ordinal; only rules that matched appear; `null` when none matched.
`ResourceCount` counts distinct addresses across all rules.

**CLI**:

- `CliParser`: `--drift-ignore <rule>` (repeatable) is validated with `DriftIgnoreRule.TryParse`
  at parse time; failure throws `CliParseException("Invalid --drift-ignore rule '<rule>': <expected form>")`.
  A missing value throws `--drift-ignore requires a rule argument.` `--drift-ignore-file <file>`
  (repeatable) collects paths; missing value → `--drift-ignore-file requires a file path argument.`
  `CliOptions` gains `IReadOnlyList<string> DriftIgnoreRules` and `IReadOnlyList<string> DriftIgnoreFiles`.
- `CLI/DriftIgnoreFileReader.cs`: `static IReadOnlyList<DriftIgnoreRule> Read(string path)`.
  Reads with `File.ReadAllText(path, Encoding.UTF8)` (BOM tolerated) and walks a `JsonDocument`
  by hand. Hand walking (not `JsonSerializer`) is what gives the spec's messages: unknown
  properties, entry indices and wrong kinds. `JsonException.LineNumber` and
  `BytePositionInLine` are zero-based and are reported plus one. Every failure throws
  `DriftIgnoreFileException` (new, `CLI` namespace) with the spec's message.
- `CompositionRoot` builds the rule set when it builds `ReportModelBuilderOptions`: command-line
  rules in order, then each file's rules in file order, files in the order given.
- `ProgramEntry.RunWithErrorHandling` catches `DriftIgnoreFileException`, writes
  `Error: <message>` to stderr and returns 1. Composition runs before input is read, so no
  report is written.
- `HelpTextProvider`: two lines, `--drift-ignore <rule>` ("Ignore drift matching
  <resource type>.<attribute path>; repeatable, e.g. azuredevops_git_repository.size") and
  `--drift-ignore-file <file>` ("Read drift ignore rules from a JSON file; repeatable").

*Rejected:* reading the file inside `CliParser`. Parsing stays free of file I/O, and file errors
would otherwise get the misleading "Use --help for usage information." suffix.

### 5. Collection classification (§1)

`Drift/DriftCollectionClassifier.cs` (+ `Drift/DriftValueComparer.cs` for JSON equality).
Input: filtered `DriftResource`s, `IParentChildRelationshipRegistry`, `PriorStateIndex`.
Output: attention entries, matched groups and remaining resources.

**Candidates.** For each drift resource and each relationship of its type with
`DriftMatching` and `InlineAttributeName = C`:

- *Objects*: the elements are the resource's `NamedElements` with `ListPath == C` and
  `ParentPath == null`. None → the collection does not qualify for name matching (or did not
  change by element) → skip; it renders as today (C14). An element participates only when at
  least one remaining row belongs to it: `row.Name == E.Path` or starts with `E.Path + "."` or
  `E.Path + "["`. Change kind: `ExistsBefore && !ExistsAfter` removed, `!ExistsBefore` added,
  otherwise changed.
- *Members*: the remaining row with `Name == C` and `Collection != null`. Skip when the
  collection has a masked element or `IsUnresolved` (renders as today). Elements are the
  `CollectionElementModel`s with status `Added` (after side) or `Removed` (before side);
  `Value` is the identity.

**Children of a parent.** Parent id = the parent's after JSON (refreshed state) at
`ParentIdAttribute`. Children = `PriorStateIndex.ResourcesOfType(ChildResourceType)` whose
`ChildReferenceAttribute` value equals the parent id (OrdinalIgnoreCase, as today's grouping)
and, when `SharedScopeAttribute` is set, whose scope attribute equals the parent's
(OrdinalIgnoreCase). Missing parent id → no children. Children in any module count (C16),
because the index walks every module.

**Managing child.** Objects: a child whose `name` equals the element name (ordinal, as Feature
158). Members: a child whose `ChildMemberAttribute` is a string equal to the value, or an array
containing it (OrdinalIgnoreCase: object IDs and descriptors are case-insensitive identifiers).
When several children qualify, the first by ordinal address is used.

**Classification** follows the spec table literally. `hasChildren` = at least one child of
this relationship belongs to the parent.

| Change | Condition | Class |
|---|---|---|
| added | managing child exists and (objects) shared attributes equal | Matches |
| added | managing child exists, (objects) a shared attribute differs | Differs |
| added | no managing child | NotManaged |
| changed (objects) | managing child exists and every changed top-level attribute equal on child | Matches |
| changed (objects) | managing child exists, a changed attribute missing or different on child | Differs |
| changed (objects) | no managing child | NotManaged |
| removed | `hasChildren` and no managing child | Matches (❌, "no child manages it any more") |
| removed | managing child still exists | Differs ("still managed by") |
| removed | `!hasChildren` | NotManaged ("removed; not managed by …") |

**Value comparison** (`DriftValueComparer`), on the raw JSON (never on masked display text):

- Objects are compared per top-level property of the element. For *added* elements, the
  element JSON (after side, found by `name` in the parent's after array) is compared with the
  child's `values`; only properties present on both and not "empty" are compared.
- For *changed* elements, the compared properties are the first path segment of every remaining
  row's `RelativeName` (so nested and collection rows compare their whole top-level property).
  The child "lacks" a property when it is absent from the child's `values` object.
- "Empty" = `null`, `""`, `[]` or `{}`. Two empty values are equal. Arrays whose elements are
  all primitives compare as multisets (Terraform sets carry no order); other arrays compare
  element by element; objects compare by property; numbers by decimal value; strings ordinal.

**Consumed rows.** When at least one element of `(parent, C)` is classified, every remaining row
under `C` on that parent is consumed: element rows, the member collection row, and an order row
(`Name == C`). Rows outside `C` (for example `tags`) stay (C13). Child resources' own drift is
never touched (C15), because only rows of the parent resource are consumed.

**Models** (`MarkdownGeneration/Models/ClassifiedDriftModels.cs`):

```csharp
internal enum DriftElementClass { Matches, NotManaged, Differs }
internal enum DriftElementChange { Added, Changed, Removed }

internal sealed record DriftAttributeLine(string RelativeName, string? Before, string? After,
    bool Differs, bool ManagedLacksAttribute, string? ManagedValue);   // display values, masked

internal sealed record ClassifiedDriftElement(DriftElementChange Change, DriftElementClass Class,
    string Label, string? ChildAddress, IReadOnlyList<DriftAttributeLine> Attributes);
    // Label: object → element path, e.g. route["route-c"] (🚩) or name route-c (🔁); member → display text

internal sealed record CollectionAttentionDriftModel(string ParentType, string ParentAddress,
    string Collection, string ChildType, DriftCollectionKind Kind, IReadOnlyList<ClassifiedDriftElement> Elements);

internal sealed record MatchedDriftParent(string Address, IReadOnlyList<ClassifiedDriftElement> Elements);
internal sealed record MatchedCollectionDriftModel(string ParentType, string Collection, string ChildType,
    IReadOnlyList<MatchedDriftParent> Parents);
```

`ManagedValue` is the child's value at the row's `RelativeName` (flattened with
`JsonFlattener`); it is shown as `(sensitive)` when the row is sensitive or the child's
`sensitive_values` marks the top-level property. Member labels use
`CollectionValues.ElementDisplayText`, as `CollectionDriftRenderer` does today.

Order: attention entries by parent type, address, collection (ordinal); elements by label.
Matched groups by parent type, then collection; parents by address; elements by label.

### 6. Read-back (§2)

`AttributeChangeModel` gains `internal bool IsNullToValue { get; init; }`, set only in
`ResourceChangeStage.BuildScalarAttribute`:
`hasBefore && beforeEntry.Value is null && hasAfter && afterEntry.Value is not null` and the
after path is not marked unknown. Because the flattener writes a key only for a leaf that is
present, this one condition gives every exclusion in §2 for free:

- an attribute of an added element or a new map key has no before key (`hasBefore` false);
- a whole block or map going from `null` to a value has before key `tags` but after keys
  `tags.owner`, so no single key is `null` → value;
- primitive collections are collection rows, not scalar rows;
- value → value transitions have a non-null before.

`WithElement` and the named-list row builders must carry the flag when they copy a row. Rows
rebuilt by provider factories (role assignments, APIM named values, MS Graph) do not carry it
and render as today; none of them has a realistic read-back attribute.

*Rejected:* re-walking the raw before JSON at `SourcePath` inside the drift builder. It needs a
second path navigator and duplicates the flattener's presence rules.

`Drift/ReadBackDriftGrouper.cs` takes the remaining scalar rows with `IsNullToValue`, groups by
`(Type, Name)` ignoring values, and emits
`ReadBackDriftGroupModel { ResourceType; AttributePath; IReadOnlyList<ReadBackDriftEntry> Entries }`
with `ReadBackDriftEntry(string Address, string? After)`. `After` is the row's display value,
already `(sensitive)` when masked (R4). Groups ordered by type, then `AttributePathComparer`;
entries by address. A single resource still forms a 📖 group. The rows are removed before
`GroupDrift`.

### 7. Rendering and wording (§1 Rendering, §4)

Icons: **🚩** for attention entries (see note), 🔁 matched, 📖 read-back, 🔕 ignored. Every
icon is followed by U+00A0, as the style guide requires. `writer.DetailsOpen` /
`DetailsClose` and `FormatDriftCode` / `EncodeDriftText` are reused for every value, path and
address.

> **Icon note.** The spec's illustrative ⚠️ is already the action icon for an unknown Terraform
> action (`TerraformActions` → `Unknown => "⚠️"`) and the "already imported" warning, which the
> spec rules out (§4: distinct from action, drift and import icons). 🚩 ("flagged for review")
> is unused in the report. Recorded as a visible open question so the Maintainer sees it at UAT.

Section order (`DriftSectionRenderer`): 🚩 entries; then today's per-type loop of 🌀 scalar
groups and collection entries; then 🔁; then 📖; then 🔕. The heading is written when any of
the six lists is non-empty or `IgnoredDrift` is not null; `--drift none` still yields all empty.

Summary lines (`n` = count, `{x}` = inline code via `FormatDriftCode`, plural rules exact):

| Entry | Summary |
|---|---|
| 🚩, all NotManaged | `🚩 {type} {address} — {n} {coll} {noun} not managed by any {child} in this state: {labels}` |
| 🚩, all Differs | `🚩 {type} {address} — {n} {coll} {noun} differs from its managed {child}: {labels}` (n>1: `differ from their managed {child} resources`) |
| 🚩, mixed | `🚩 {type} {address} — {n} {coll} {noun} need review: {labels}` |
| 🔁 | `🔁 {n} {type} resource[s] — {coll} drift matches managed {child} resources` |
| 📖 | `📖 {n} {type} resource[s] — {path}: no value → set, likely provider read-back` |
| 🔕 | `🔕 {n} resource[s] with ignored drift` |

`noun`: objects → none for 1, `elements` for more; members → `entry` / `entries`. Labels in
summaries are element names (objects) or member display values. The 🔕 summary does not name
`--drift-ignore`, because rules may come from a file and the note does not show sources.

Expanded lines:

- 🚩 element: `- {marker} {label}` plus, for Differs, ` — differs from managed {childAddress}`;
  for removed NotManaged ` — removed; not managed by any {child} in this state`; for removed
  Differs ` — removed, but still managed by {childAddress}`; for added/changed NotManaged in a
  mixed entry ` — not managed by any {child} in this state`. Object elements then list their
  remaining rows as `  - {relName}: {after}` (added), `  - {relName}: {before} → {after}`
  (changed) or `  - {relName}: {before}` (removed), with ` (managed resource has {value})` or
  ` (managed resource has no {relName})` on differing rows.
- 🔁 parent: `- {address}: ` + comma-joined `{marker} {name} ({childAddress})`, removed as
  `❌ {name} (no {child} manages it any more)`.
- 📖: `- {address}: {after}`. 🔕: `- {rule} — {k} resource[s]: {addresses}`.

Element markers are `ActionIcons.Add` (➕), `ActionIcons.Update` (🔄) and `ActionIcons.Delete`
(❌), as the named-element groups of Feature 158 use them; not the collection markers
`DefaultResourceRenderer.AddedMarker`/`RemovedMarker` (➕/➖). No new heading level is introduced. No string contains "manual", "ClickOps" or "out-of-band" (C10).

### 8. Documentation

`docs/features.md` (Drift Detected section: classification, read-back, ignore rules, order,
rules file format with example; CLI table rows), `docs/report-style-guide.md` (four icons, drift
order, wording), `README.md` (option table rows, drift description), `--help`. The Developer
also writes `uat-plan.json`/`uat-plan.md` (see UAT Plan).

## Test Plan

All tests are TUnit, in `src/tests/Oocx.TfPlan2Md.TUnit/`. Unit tests drive
`ReportModelBuilder.Build` with small inline plans (existing `CollectionPlanTestSupport` style)
unless a class is named; rendering tests render the model. New folder
`MarkdownGeneration/Drift/` holds the new test classes.

### Coverage matrix

| ID | Criterion | Tests | Type |
|---|---|---|---|
| C1 | Added object element matching child → 🔁, no per-attribute entries (×3 relationships) | `DriftCollectionClassifierTests.Classify_AddedRouteMatchingChild_GroupsAsMatched`, `…_AddedSecurityRuleMatchingChild_GroupsAsMatched`, `…_AddedSubnetMatchingChild_GroupsAsMatched`, `DriftSectionRenderingTests.Render_MatchedRoute_OmitsPerAttributeScalarGroups` | Unit |
| C2 | Subnet `security_group` only on element → matches; changed `security_group` → differs | `…_AddedSubnetWithElementOnlySecurityGroup_GroupsAsMatched`, `…_ChangedSubnetSecurityGroup_ClassifiesAsDiffers` | Unit |
| C3 | Changed element matching child → 🔁 | `…_ChangedRouteMatchingChild_GroupsAsMatched` | Unit |
| C4 | Removed, parent has children, none manages → 🔁 ❌ | `…_RemovedRouteNoChildLeft_GroupsAsMatchedRemoved`, `DriftSectionRenderingTests.Render_MatchedRemoved_SaysNoChildManagesItAnyMore` | Unit |
| C5 | Parent without children: added, changed, removed → 🚩 not managed | `…_ParentWithoutChildren_AddedElement_NotManaged`, `…_ParentWithoutChildren_ChangedElement_NotManaged`, `…_ParentWithoutChildren_RemovedElement_NotManagedRemoved`, `Render_RemovedNotManaged_SaysRemovedNotManaged` | Unit |
| C6 | Added/changed, parent with children, no child manages → 🚩 with type, address, collection, element, wording | `…_AddedRuleWithoutChild_NotManaged`, `Render_AttentionNotManaged_SummaryNamesTypeAddressCollectionAndElement` | Unit |
| C7 | Differs: value differs, attribute missing on child, removed but still managed → 🚩 with child address | `…_AddedRouteWithDifferentNextHop_Differs`, `…_ChangedAttributeMissingOnChild_DiffersWithLacksAnnotation`, `…_RemovedRouteStillManaged_Differs`, `Render_Differs_ShowsChildAddressAndManagedValue` | Unit |
| C8 | Four member relationships: listed → 🔁 with child; unlisted → 🚩; multi-member child | `DriftMemberClassificationTests.Classify_AzureAdMemberManaged_GroupsAsMatched`, `…_AzureDevOpsGroupMembershipListingSeveralMembers_MatchesEach`, `…_AzureDevOpsTeamMembersManaged_GroupsAsMatched`, `…_AzureDevOpsTeamAdministratorsManaged_GroupsAsMatched`, `…_MemberNotListedByAnyChild_NotManaged`, `…_RemovedMemberStillListed_Differs` | Unit |
| C9 | 🚩 first; 🔁 after unclassified, ordered by parent type then collection | `DriftSectionRenderingTests.Render_MixedDrift_OrdersAttentionScalarMatchedReadBackIgnored`, `…_MatchedGroups_OrderedByParentTypeThenCollection` | Unit |
| C10 | No "manual", "ClickOps", "out-of-band" | `DriftNoiseReductionSnapshotTests.Snapshot_DriftNoiseReduction_ContainsNoIntentWords` | Snapshot |
| C11 | Element in 🚩 and 🔁 shown exactly once | `…_ParentWithAttentionAndMatchedElements_ShowsEachElementOnce` | Unit |
| C12 | 🔁 lists every parent and every matched element | `…_MatchedGroupAcrossParents_ListsEveryParentAndElement` | Unit |
| C13 | Other attributes of classified parent render as today | `…_ClassifiedParentTagsDrift_RendersAsScalarGroup` | Unit |
| C14 | Non-qualifying object collection renders as today | `…_DuplicateRouteNames_RendersAsToday` | Unit |
| C15 | Child's own drift and planned changes unchanged | `…_ChildResourceDrift_RendersAsToday`, `…_ClassifiedParent_PlannedChangesUnchanged` | Unit |
| C16 | Children in a child module count | `PriorStateIndexTests.ResourcesOfType_ChildModuleResource_IsIndexed`, `…_ChildInChildModule_GroupsAsMatched` | Unit |
| R1 | Read-back groups by type and path despite different after values | `ReadBackDriftTests.Build_NullToValueOnTwoContainers_FormsOneGroupWithBothAfterValues` | Unit |
| R2 | Summary: type, count, singular/plural, path, label | `Render_ReadBackGroup_SummaryUsesPluralAndLabel`, `Render_ReadBackSingleResource_UsesSingular` | Unit |
| R3 | Never read-back: added element attribute, new map key, null collection/map → value, value → value | `Build_AttributeOfAddedElement_IsNotReadBack`, `Build_NewMapKey_IsNotReadBack`, `Build_NullMapToValue_IsNotReadBack`, `Build_NullListToValue_IsNotReadBack`, `Build_ValueToDifferentValue_IsNotReadBack`, `ResourceChangeStageTests.BuildScalarAttribute_ExplicitNullBeforeAndValueAfter_SetsIsNullToValue` | Unit |
| R4 | Sensitive after stays masked | `Build_SensitiveNullToValue_MasksAfterInReadBackGroup` | Unit |
| R5 | 📖 after 🚩, 🌀, 🔁 | covered by `Render_MixedDrift_OrdersAttentionScalarMatchedReadBackIgnored` | Unit |
| R6 | Non-read-back keeps Feature 145 grouping | `Build_ReadBackAndOtherAttributeOnSameResource_OtherKeepsScalarGroup`; existing `ReportModelBuilderPlanContextTests` pass unchanged | Unit |
| I1 | `azuredevops_git_repository.size` removes only that drift | `DriftIgnoreFilterTests.Apply_TypeAndPathRule_RemovesOnlyMatchingRows` | Unit |
| I2 | Repeatable option | `CliParserTests.Parse_DriftIgnoreRepeated_CollectsAllRules`, `DriftIgnoreFilterTests.Apply_TwoRules_BothApply` | Unit |
| I3 | `*`, `[*]`, prefix | `DriftIgnoreRuleTests.Matches_WildcardType_MatchesEveryType`, `Matches_WildcardIndex_MatchesNumericIndex`, `Matches_WildcardIndex_MatchesQuotedKey`, `Matches_WildcardIndex_DoesNotMatchBareName`, `Matches_ParentPath_MatchesDescendants`, `Matches_DifferentCase_DoesNotMatch`, `Matches_PartialSegment_DoesNotMatch` (`tags.own` vs `tags.owner`) | Unit |
| I4 | Fully ignored resource only in 🔕 | `Apply_AllRowsIgnored_ResourceHasNoEntryAndAppearsInNote` | Unit |
| I5 | Rule on classified collection removes 🚩/🔁; rule inside a Feature 148 entry removes only that path | `DriftCollectionClassifierTests.Classify_CollectionIgnored_ProducesNoClassification`, `DriftIgnoreFilterTests.Apply_CollectionPathRule_DropsOnlyThatPath`, `…_LastCollectionPathIgnored_DropsEntry` | Unit |
| I6 | Ignored drift never read-back, 🚩 or 🔁 | `Build_IgnoredNullToValue_IsNotReadBack`, `Classify_IgnoredElementRows_ElementNotClassified` | Unit |
| I7 | Planned changes identical with and without rules | `Build_WithDriftIgnore_PlannedChangesIdentical` | Unit |
| I8 | 🔕 note lists matching rules with count and addresses; absent without matches | `Render_IgnoredNote_ListsRuleCountAndAddresses`, `Build_RuleMatchingNothing_NoNote` | Unit |
| I9 | All ignored → heading + note; `--drift none` omits section | `Render_AllDriftIgnored_ShowsHeadingAndNoteOnly`, `Build_DriftNoneWithRules_OmitsSection` | Unit |
| I10 | Invalid rule exits non-zero, names rule and form, no report | `DriftIgnoreRuleTests.TryParse_InvalidRule_ReturnsFalse` (data rows: `size`, `.size`, `azuredevops_git_repository.`, `a..b`, `t.a[0`, `t.a["x]`, `t.a]`), `CliParserTests.Parse_InvalidDriftIgnoreRule_ThrowsWithRuleAndExpectedForm`, `ProgramMainTests.Main_WithInvalidDriftIgnoreRule_ReturnsErrorAndWritesNoOutputFile` | Unit / E2E |
| I11 | Example file ≡ three rules | `DriftIgnoreFileReaderTests.Read_SpecExampleFile_ReturnsThreeRulesInOrder`, `ProgramMainTests.Main_WithDriftIgnoreFile_MatchesEquivalentDriftIgnoreOptions` | Unit / E2E |
| I12 | Union, dedupe, order (CLI first, then files) | `DriftIgnoreRuleSetTests.Create_DuplicateRule_KeepsFirstPosition`, `CompositionRootTests`-style `ComposeServices_CliAndFileRules_CombinesInSpecOrder` (or via `ProgramMainTests` output) | Unit |
| I13 | `"rules": []` accepted | `Read_EmptyRulesArray_ReturnsNoRules` | Unit |
| I14 | Missing file, invalid JSON (line/position), each wrong shape, unknown property, invalid rule in file | `Read_MissingFile_ThrowsNotFound`, `Read_InvalidJson_ThrowsWithOneBasedLineAndPosition`, `Read_TopLevelNotObject_Throws`, `Read_RulesMissing_Throws`, `Read_RulesNotArray_Throws`, `Read_EntryNotObject_ThrowsWithIndex`, `Read_RuleMissing_ThrowsWithIndex`, `Read_RuleEmpty_ThrowsWithIndex`, `Read_RuleNotString_ThrowsWithIndex`, `Read_ReasonNotString_ThrowsWithIndex`, `Read_UnknownTopLevelProperty_Throws`, `Read_UnknownEntryProperty_Throws`, `Read_InvalidRuleInFile_ThrowsWithIndexAndForm`, `Read_FileWithBom_Parses`, `ProgramMainTests.Main_WithMissingDriftIgnoreFile_ReturnsErrorAndWritesNoOutputFile` | Unit / E2E |
| I15 | `reason` never in report | `DriftNoiseReductionSnapshotTests.Snapshot_DriftIgnore_DoesNotContainReasons` | Snapshot |
| I16 | `--help` lists both options with form and example; docs | `HelpTextProviderTests.GetHelpText_ListsDriftIgnoreOptions`; docs checked in review | Unit |
| O1 | `--drift relevant` classifies/groups/ignores only relevant drift | `Build_RelevantMode_ClassifiesOnlyResourcesWithPlannedChange` | Unit |
| O2 | Existing drift snapshots unchanged | existing `Snapshot_DriftSingleEntry_*`, `Snapshot_DriftMultipleEntries_*`, name-matched-lists and relevant-attrs snapshots pass with no snapshot edit | Snapshot |
| O3 | New fixture with all relationships, all classes and markers, read-back | `DriftNoiseReductionSnapshotTests.Snapshot_DriftNoiseReduction_MatchesBaseline` (`drift-noise-reduction-plan.json` → `drift-noise-reduction.md`) | Snapshot |
| O4 | Snapshot with both rule sources, `[*]`, 🔕 note | `Snapshot_DriftIgnore_MatchesBaseline` (`drift-ignore-plan.json` + `DriftIgnore/drift-ignore-rules.json` + one `--drift-ignore` → `drift-ignore.md`) | Snapshot |
| O5 | markdownlint clean; renders in GitHub and Azure DevOps | `MarkdownLintIntegrationTests.Lint_AllTestPlans_PassAllRules` picks up both new `TestData/*.json` plans automatically (the lint test reads every top-level `TestData/*.json` as a plan, so the rules file goes in a subfolder, e.g. `TestData/DriftIgnore/drift-ignore-rules.json`); plus `Lint_DriftIgnoreSnapshot_PassesAllRules` for the output rendered with rules (🔕 note); UAT | Lint / UAT |
| O6 | Docs describe the behaviour | Code Reviewer check | Review |

### Edge and error cases (additional tests)

| Case | Test |
|---|---|
| `prior_state` missing, `values` not an object, `resources` not an array, resource without `values` | `PriorStateIndexTests.ResourcesOfType_MalformedPriorState_ReturnsEmptyWithoutThrowing` (data rows); `Build_NoPriorState_ClassifiesAsNotManaged` |
| Same NSG name in two resource groups | `Classify_ChildInOtherResourceGroup_DoesNotManageElement` |
| Parent id missing in refreshed state | `Classify_ParentWithoutIdAttribute_TreatsAsNoChildren` |
| Two children with the same name | `Classify_TwoChildrenSameName_UsesFirstByAddress` |
| Empty-equivalent values (`null` vs `""`, `[]` vs `null`) | `DriftValueComparerTests.AreEqual_EmptyEquivalents_ReturnTrue` (data rows) |
| Primitive array order | `AreEqual_PrimitiveArraysDifferentOrder_ReturnTrue`; `AreEqual_ObjectArraysDifferentOrder_ReturnFalse` |
| Numbers `100` vs `100.0` | `AreEqual_NumbersSameValue_ReturnTrue` |
| Order-only change of a classified collection with no element change | `Classify_OrderOnlyChange_RendersAsToday` |
| Order row alongside a classified element | `Classify_OrderRowWithClassifiedElement_IsConsumed` |
| Masked member collection | `Classify_MaskedMemberCollection_RendersAsToday` |
| Sensitive child attribute in Differs annotation | `Render_DiffersOnSensitiveAttribute_MasksManagedValue` |
| Element label with special characters (`"`, `|`, `<`) | `Render_AttentionElementWithSpecialCharacters_EscapesInSummaryAndLines` |
| Rule matching a row twice (two rules) | `Apply_TwoRulesMatchSameRow_BothListedInNote` |
| `IsNullToValue` survives `WithElement` copy | `BuildScalarAttribute_NullToValueInsideNamedElement_KeepsFlag` |
| Rule path with escaped key `route["a\"b"]` | `TryParse_EscapedQuotedKey_ParsesAndMatches` |

## UAT Plan

UAT is required: the drift section gains four entry kinds, a new icon set and a new note, in
both render targets.

The Developer builds `docs/features/166-drift-noise-reduction/uat-plan.json` (one plan with
`resource_drift`, `resource_changes` and a `prior_state` holding every child below) plus
`uat-drift-ignore.json` (rules file), and renders it once with
`--drift-ignore-file uat-drift-ignore.json --drift-ignore '*.etag'` to `uat-plan.md`. The
UAT Tester runs `scripts/uat-run.sh` with `--platform both`.

### Required content of `uat-plan.json`

| # | Drift resource | Children in `prior_state` | Drift content | Validation focus |
|---|---|---|---|---|
| 1 | `azurerm_network_security_group.hub` | `azurerm_network_security_rule.deny_all` (`deny-all`) | ➕ `allow-any-inbound` (no child); 🔄 `deny-all` matching child; `tags.owner` changed | 🚩 entry with all attributes of the added rule; 🔁 line for `deny-all`; `tags` stays a 🌀 group |
| 2 | `azurerm_network_security_group.legacy` | none | ➕ `allow-rdp`; ❌ `allow-old` | 🚩 "not managed" plus "removed; not managed …" line |
| 3 | `azurerm_route_table.shared` | `azurerm_route.route_c` with `next_hop_in_ip_address = 10.0.0.4`; `azurerm_route.route_x` | 🔄 `route-c` to `10.0.0.5`; ❌ `route-x` | Mixed 🚩 "2 `route` elements need review"; managed value annotation; "still managed by" |
| 4 | `azurerm_route_table.hub` and `azurerm_route_table.spoke` | `azurerm_route.route_b` (in `module.network`); one other route of `spoke` | hub ➕ `route-b`; spoke ❌ `route-old` | One 🔁 group across two parents; child-module address; removed wording |
| 5 | `azurerm_virtual_network.core` | `azurerm_subnet.app` | ➕ subnet `app` with `security_group` set; 🔄 existing subnet `data` changes `security_group` (child `azurerm_subnet.data` exists) | Added subnet in 🔁; changed `security_group` in 🚩 with "managed resource has no `security_group`" |
| 6 | `azuread_group.admins` | `azuread_group_member.bob` | ➕ bob's object ID; ➕ an unlisted object ID | One member in 🔁, one in 🚩 "1 `members` entry" |
| 7 | `azuredevops_group.release_managers` | none | ➕ descriptor | 🚩 member entry, descriptor display as today |
| 8 | `azuredevops_team.platform` | `azuredevops_team_members.platform` listing two descriptors; `azuredevops_team_administrators.platform` | `members` ➕ both descriptors; `administrators` ➕ one listed | Multi-member child matches both; two 🔁 groups ordered by collection |
| 9 | `azurerm_storage_container.data`, `.logs`, `.backup` | — | `url`: `null` → three different URLs; `.backup` also `metadata.env` new key | One 📖 group with three addresses; `metadata.env` stays 🌀 |
| 10 | `azurerm_key_vault_secret.api` | — | sensitive `null` → value | 📖 entry shows `(sensitive)` |
| 11 | `azuredevops_git_repository.api`, `.infra`, `.web` | — | `size` changes | Ignored via file rule; listed in 🔕 |
| 12 | `azuredevops_build_definition.ci` | — | `repository[0].branch_name` changes | Ignored via file rule with `[*]` |
| 13 | `azurerm_storage_account.main` | — | `etag` changes, `tags.cost_center` changes | `etag` ignored via `--drift-ignore '*.etag'`; `tags` stays 🌀 |
| 14 | `azurerm_route.route_c` (child itself) | — | its own `next_hop_in_ip_address` drift | Child drift renders as a 🌀 group |

At least one planned change (`resource_changes`) on `azurerm_route_table.shared` keeps the
Resource Changes section realistic. Element names include one with a special character
(`allow-any-inbound|v2`) to check escaping in `<summary>`.

### Validation steps (GitHub and Azure DevOps)

1. Section order inside `🌀 Drift Detected`: 🚩, 🌀, 🔁, 📖, 🔕; no extra headings.
2. Every entry is collapsed; expanding shows the bullet lists; nested attribute bullets indent.
3. Icons 🚩 🔁 📖 🔕 render and stay on the same line as their text (non-breaking space).
4. Inline code in `<summary>` renders on both platforms; `→`, `—` and the escaped special
   characters display correctly.
5. Wording: "not managed by any `<child type>` in this state", "differs from managed …",
   "removed, but still managed by …", "no `<child type>` manages it any more",
   "likely provider read-back"; correct singular and plural throughout.
6. 🔕 note lists `*.etag`, then the file's rules in file order; no `reason` text anywhere.
7. Sensitive read-back value shows `(sensitive)`.

Bitbucket is covered by snapshot tests, not by UAT.

## Ordered Tasks

- [x] **Task 1: Move drift code out of oversized files** (P1, deps: none; O2)
  Move drift methods from `ReportModelBuilder.PlanContext.cs` to `ReportModelBuilder.Drift.cs`
  and drift rendering from `ReportRenderer.cs` to `DriftSectionRenderer.cs` (update
  `CollectionDriftRenderer` references). Introduce `DriftResource` and switch `GroupDrift` /
  `GroupCollectionDrift` to it. Pure refactor: every existing test and snapshot passes unchanged.
- [x] **Task 2: Ignore rule model** (P1, deps: none; I3, I10)
  `DriftPathTokenizer`, `DriftIgnoreRule` (`TryParse`, `Matches`, expected-form constant),
  `DriftIgnoreRuleSet` (dedupe, order). Tests: `DriftIgnoreRuleTests`, `DriftIgnoreRuleSetTests`.
- [x] **Task 3: CLI options and rules file** (P1, deps: 2; I2, I10–I14, I16)
  `CliParser` (`--drift-ignore`, `--drift-ignore-file`, `CliOptions` fields),
  `DriftIgnoreFileReader`, `DriftIgnoreFileException`, `ProgramEntry` catch, `CompositionRoot`
  wiring into `ReportModelBuilderOptions.DriftIgnoreRules`, `HelpTextProvider`. Tests:
  `CliParserTests`, `DriftIgnoreFileReaderTests`, `ProgramMainTests`, `HelpTextProviderTests`.
- [x] **Task 4: Apply ignore rules and render the 🔕 note** (P1, deps: 1, 2, 3; I1, I4, I5 (Feature 148 part), I7–I9)
  `DriftIgnoreFilter`, `IgnoredDriftModel`, `ReportModel.IgnoredDrift`, assembly pass-through,
  note rendering and heading rule in `DriftSectionRenderer`. Tests: `DriftIgnoreFilterTests`,
  rendering tests for I8/I9.
- [x] **Task 5: Read-back flag and grouping** (P1, deps: 1; R1–R6, I6 read-back part)
  `AttributeChangeModel.IsNullToValue`, set in `BuildScalarAttribute` and carried by row copies;
  `ReadBackDriftGrouper`, `ReadBackDriftGroupModel`, `ReportModel.ReadBackDrift`, 📖 rendering.
  Tests: `ReadBackDriftTests`, `ResourceChangeStageTests` additions.
- [x] **Task 6: `prior_state` index** (P1, deps: none; C16, edge cases)
  `TerraformPlan.PriorState` (`JsonElement?`), `PriorStateIndex` (defensive, lazy).
  Tests: `PriorStateIndexTests`, parser test that a malformed `prior_state` parses.
- [ ] **Task 7: Relationship descriptors in provider modules** (P1, deps: none; C1, C8)
  `DriftCollectionMatching`, `DriftCollectionKind`, `ParentChildRelationship.DriftMatching`;
  set on the seven registrations in `AzureRMModule`, `AzureADModule`, `AzureDevOpsModule`.
  Test: `ParentChildRelationshipRegistryTests` asserts the seven descriptors and that DNS
  relationships have none.
- [ ] **Task 8: Object collection classification** (P1, deps: 1, 4, 6, 7; C1–C7, C11–C16, I5, I6)
  `DriftValueComparer`, `DriftCollectionClassifier` (objects), classified models, consumed rows,
  `ReportModel.AttentionDrift` / `MatchedDrift`. Tests: `DriftValueComparerTests`,
  `DriftCollectionClassifierTests`.
- [ ] **Task 9: Member collection classification** (P1, deps: 8; C8)
  Members branch of the classifier. Tests: `DriftMemberClassificationTests`.
- [ ] **Task 10: Render 🚩 and 🔁 entries and the full section order** (P1, deps: 4, 5, 8, 9; C4–C7, C9–C12, R5)
  `ClassifiedDriftRenderer`, wording, plurals, markers, escaping; section order in
  `DriftSectionRenderer`. Tests: `DriftSectionRenderingTests`.
- [ ] **Task 11: `--drift relevant` and end-to-end checks** (P2, deps: 10; O1, I7)
  Tests for relevant mode and unchanged planned changes.
- [ ] **Task 12: Snapshots and lint** (P2, deps: 10, 3; C10, I15, O2–O5)
  `drift-noise-reduction-plan.json` / `.md`, `drift-ignore-plan.json` + rules file / `.md`;
  lint coverage per O5; regenerate with `scripts/update-test-snapshots.sh` and
  commit with `SNAPSHOT_UPDATE_OK`. Confirm the four existing drift snapshots are byte-identical.
- [ ] **Task 13: Documentation** (P2, deps: 10, 3; I16, O6)
  `docs/features.md`, `docs/report-style-guide.md`, `README.md` as listed in Architecture §8.
- [ ] **Task 14: UAT artifacts** (P2, deps: 12; O5)
  `uat-plan.json`, `uat-drift-ignore.json`, rendered `uat-plan.md` per the UAT Plan. Do not run
  UAT; the UAT Tester does after code review.
