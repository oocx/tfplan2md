# Design: Name-Matched Object Lists and Firewall Policy Rule Collection Groups

Specification: [specification.md](specification.md). Requirement IDs (G1–G12, F1–F15, U1–U2)
refer to it. The path-identity decision is recorded in
[ADR-012](../../adr-012-name-keyed-attribute-paths.md) and is not repeated here.

## Architecture & Trade-offs

### Overview

```text
before/after/sensitive/after_unknown JSON
        │
        ▼
NamedListAlignment ──► name-keyed flatten, per-side source paths, elements, order changes
        │
        ▼
ResourceChangeStage ──► AttributeChangeModel rows (Name = keyed path, SourcePath = indexed)
        │                + ResourceChangeModel.NamedElements (element skeleton)
        ▼
AttributeFilteringStage, parent-child merging (rows and elements pruned together)
        │
        ▼
NamedElementTree (pure, built on demand) ──► element status, visibility, order
        │                      │                         │
        ▼                      ▼                         ▼
generic grouped table   changed-attribute summary   firewall policy RCG template
```

Drift reuses `ResourceChangeStage` and therefore needs no drift-specific code (G11).

The architecture choice is **not contested** (`arch_contested = false`). ADR-012 compares
three options; option A is the only one that pairs elements once for every output, keeps
registry and masking behaviour unchanged, and leaves the 20-odd consumers of the flat row list
intact. The sub-decisions below have one clearly better option each.

### 1. Terraform key form (`Parsing/TerraformKeyPath.cs`, new)

`internal static string FormatKey(string name)` returns `["<escaped>"]`. It escapes `\` → `\\`,
`"` → `\"`, newline/CR/tab → `\n`/`\r`/`\t`, other C0 controls → `\uXXXX`, `${` → `$${` and
`%{` → `%%{`. It lives in Parsing because both the nested configuration reference index (§11)
and MarkdownGeneration use it, and Parsing must not depend on MarkdownGeneration.

### 2. `NamedListAlignment` (`MarkdownGeneration/Helpers/NamedListAlignment.cs`, new)

Built once per resource change from `before`, `after`, `before_sensitive`, `after_sensitive`
and `after_unknown`. It walks both sides in parallel, the same way `PrimitiveCollectionDiffer`
does (objects by property union, arrays of objects element by element, lists of lists and
primitive arrays skipped).

**Qualification (G1).** An array at keyed path `P` qualifies when all of these hold over the
union of both sides:

- every element is a JSON object (a `null` element disqualifies);
- every element has `name` as a non-empty JSON string;
- names are unique within each side (ordinal comparison, so matching is case-sensitive);
- `after_unknown` marks neither the list, an ancestor of it, an element of it, nor an
  element's `name` as unknown;
- neither sensitivity map marks the list, an ancestor, an element or an element's `name` as
  sensitive (checked with each side's indexed path).

Each list is evaluated on its own. A non-qualifying list is walked by index, so a qualifying
list nested inside it is still keyed (`site_config[0].ip_restriction["x"]`).

**Pairing (G2).** Elements with equal names pair. Child keyed path is
`P + TerraformKeyPath.FormatKey(name)`. Unpaired names are added or removed elements.

**Outputs.**

| Output | Purpose |
|---|---|
| Flattened before and after: keyed path → (indexed path, value) | Replaces the two `JsonFlattener` calls in `BuildAttributeChanges`, so the existing key-union diff pairs by name. |
| `NamedElementModel` list (see §3) | The element skeleton. |
| Order changes: keyed list path, before names, after names | Input for order rows (§4). |
| `TryGetPairs(keyedListPath)` | Used by `PrimitiveCollectionDiffer.Detect` to walk qualifying lists by name, so compact collections (feature 148) inside moved elements compare the right elements. `DetectedCollection` gains `BeforePath` and `AfterPath` (indexed). |
| `ElementOf(keyedPath)` | The innermost element path and the name relative to it, for `AttributeChangeModel.ElementPath` and `RelativeName`. |

**Order change (G7).** Reported for a qualifying list only when no element is added or
removed, every pair has equal content (`CollectionValues.Compact` of each side's element),
and the name sequences differ.

### 3. Model additions

`AttributeChangeModel` (existing, `MarkdownGeneration/AttributeChangeModel.cs`):

| Property | Meaning |
|---|---|
| `Name` | Unchanged role: display path and identity, now name-keyed inside qualifying lists. |
| `SourcePath` (new, `required`) | Indexed path on the after side, or the before side for a removed element. Equals `Name` when no qualifying list is involved. Handed to every registry lookup (ADR-012). |
| `ElementPath` (new, nullable) | Keyed path of the innermost named element, or `null`. |
| `RelativeName` (new) | `Name` relative to `ElementPath`, or `Name` when `ElementPath` is `null`. |
| `IsUnchanged` (new) | `true` for rows kept only because of `--show-unchanged-values`. |

`NamedElementModel` (new, `MarkdownGeneration/Models/NamedElementModel.cs`, immutable record):
`Path` (keyed element path), `ListPath`, `ListName` (list path relative to the parent element,
or the full list path at root), `Name` (raw), `ParentPath` (nullable), `ExistsBefore`,
`ExistsAfter`, `BeforeSourcePath`, `AfterSourcePath`.

`ResourceChangeModel` gains `NamedElements` (`IReadOnlyList<NamedElementModel>`, empty by
default) and `NestedConfigurationReferences` (§11).

### 4. `ResourceChangeStage` changes

New partial file `Stages/ResourceChangeStage.NamedLists.cs`, because `ResourceChangeStage.cs`
is already over 300 lines.

- Build the alignment, flatten through it, and set `SourcePath`, `ElementPath`,
  `RelativeName` and `IsUnchanged` on every row, including compact collection rows.
- Sensitivity: call a new `SensitivityHelper.IsSensitiveAttribute(beforeKey, afterKey,
  beforeSensitive, afterSensitive)` overload that checks each side's map with that side's
  indexed path. `ReadSensitivity` for collections does the same with
  `DetectedCollection.BeforePath`/`AfterPath`. No code parses a keyed path for sensitivity.
- Known after apply: `AfterUnknownHelper` receives the after-side indexed path. The
  reference label still comes from the top-level attribute (unchanged behaviour, G8).
- Large-value classification and the value formatter consulted by it receive `SourcePath`.
- Emit one order row per reported order change (§2): `Name` = keyed list path,
  `RelativeName` = `ListName`, `Collection` = a `CollectionChangeModel` whose elements are the
  names on each side with statuses from `CollectionElementDiffer`. The generic renderer
  already shows it with the feature-148 `🔀 order changed` line, the summary counts it as one
  attribute, and drift lists it as a collection drift path.
- Copy the alignment's elements to `ResourceChangeModel.NamedElements`.
- `name` rows are kept in the model (drift and summaries need them). Only the grouped table
  omits them (G4).

### 5. `NamedElementTree` (`MarkdownGeneration/Models/NamedElementTree.cs`, new)

A pure function `NamedElementTree.Build(ResourceChangeModel change, bool includeUnchanged)`,
called on demand by the renderer, the summary builders and the template. Building it after
`AttributeFilteringStage` and parent-child pruning means the case-only Azure ID filter and
inline removal are reflected without extra bookkeeping.

**Status.** `!ExistsBefore` → Added. `!ExistsAfter` → Removed. Otherwise Changed when any row
in its subtree has `IsUnchanged == false`, or any descendant element is Added or Removed.
Otherwise Unchanged.

**Visibility.** Added, Removed and Changed nodes are shown. Unchanged nodes are shown only
with `includeUnchanged`. Rows are those already in the model, so a changed element without
`--show-unchanged-values` has only its changed rows (G5).

**Sibling order.** Top-level rows and element groups are interleaved. Rows sort by
`RelativeName` with `AttributePathComparer`. A group sorts by its `ListName` with the same
comparer, and groups of one list sort by `Name` ordinal. Name order is used rather than plan
order because it is stable when a set re-sorts and matches the text order of the rest of the
table (recorded as an assumption).

**Summary entries (G10).** `NamedElementTree.ChangedEntries()` returns the changed-attribute
entries in tree order:

- a top-level row → one attribute entry, counted as today;
- an Added or Removed element → one element entry; descendants are not visited;
- a Changed element → one element entry if it has an own row with `IsUnchanged == false`,
  then its children are visited;
- an Unchanged element → nothing.

### 6. Generic grouped table (G4–G6)

New partial `Rendering/DefaultResourceRenderer.NamedElements.cs`. `RenderAttributeTable`
calls it only when `change.NamedElements` is non-empty, so resources without qualifying lists
keep byte-identical output.

| Row | Update / replace (3 columns) | Create / delete / forget (2 columns) |
|---|---|---|
| Group header | `{indent}{marker} **{ListName}** {code(name)}` with empty value cells | `{indent}**{ListName}** {code(name)}` (no marker, G6) |
| Attribute | `{indent+1}{RelativeName}{finding indicator}` with values as today | same, single value |

- `indent` is `&emsp;&emsp;` per nesting level. Element markers come from `ActionIcons`
  (➕ 🔄 ❌ ⏺️).
- `ListName` and `RelativeName` go through `MarkdownHelpers.EscapeAttributePath` (§7). The
  element name goes through `MarkdownHelpers.FormatCodeTable`.
- Inside an element, a row whose `RelativeName` is `name` is skipped.
- Every value formatter, icon and finding-indicator lookup receives `SourcePath` (in
  `FormatCollectionCell` too), so formatting inside elements is what the indexed row showed
  before (G8).
- Large rows still go to the large-value section. Their element header still appears in the
  table, so the reader sees that the element changed.

### 7. Paths outside the table (G9)

- **Large-value section:** the heading already uses `Name`, which is now keyed.
- **Escaping:** `DefaultResourceRenderer.EscapeAttributeName` moves to
  `MarkdownHelpers.EscapeAttributePath`. Outside key segments it behaves exactly as today
  (`EscapeMarkdown` plus `][` → `]\[`). Inside a key segment it also escapes `<` and `>` as
  entities and backslash-escapes `` * _ [ ] ( ) ! # ~ ``, so a name cannot form a link,
  emphasis or HTML. Indexed paths render byte-identically.
- **HTML contexts** (summary `<code>`, drift `FormatDriftCode`) already HTML-escape, so they
  need no change.

### 8. Summaries (G10, F14)

`ResourceSummaryHtmlBuilder.BuildChangedAttributesSummary` takes the `ResourceChangeModel`
(today it takes rows and action) and renders `NamedElementTree.ChangedEntries()`:
attribute entries as today, element entries as `{marker} {ListName} <code>{name}</code>`
(`FormatCodeSummary`). The count is the entry count. All five callers switch to the new
signature (`ResourceChangeStage`, `AttributeFilteringStage`,
`ReportModelBuilder.ParentChildMerging`, `ReportModelBuilder.CodeAnalysis`,
`ReportModelBuilder.Summaries`). `ResourceSummaryBuilder.BuildUpdateSummary` and the changed
count in `BuildReplaceSummary` use the same entries, with element entries written as the keyed
element path through `EscapeAttributePath`.

The firewall policy template needs no summary code: its generic summary already names rules
and collections by these rules (F14), as shown in the approved mock-up.

### 9. Drift (G11)

No new code. The drift stage instance produces keyed `Name`s, so `GroupDrift` groups scalar
drift by keyed path across resources and `GroupCollectionDrift` lists keyed paths, including
order rows. A drift-added element produces rows only under its own keyed path.

### 10. Parent-child inline children (G12, U1)

- `RemoveInlineAttributeChanges` also removes `NamedElements` whose `Path` matches the same
  inline-attribute predicate, so no orphan group headers appear.
- `BuildInlineRows` skips unchanged inline rows on update and replace unless
  `_showUnchangedValues`. `HasMixedSources` is computed from the inline entries before that
  filtering, so the conflict warning never disappears. A group left with no rows is not
  added (U2), but its inline attribute name is still added to the removal set whenever inline
  entries exist.

### 11. Firewall policy rule collection group template (F1–F15)

All template code lives in `Providers/AzureRM/` (provider isolation).

| File | Responsibility |
|---|---|
| `Renderers/FirewallPolicyRuleCollectionGroupRenderer.cs` | Registered in `AzureRMModule.RegisterRenderers`. Fallback, group table, collection sections. |
| `Models/FirewallPolicyRuleCollectionGroupViewModel.cs` | Collection sections and rule rows (formatted cells). |
| `Models/FirewallPolicyRuleCollectionGroupViewModelFactory.cs` | Builds the view model from `NamedElementTree` plus raw rule JSON. |
| `Models/FirewallPolicyRuleCells.cs` | Column definitions per rule type, merged cells, kind markers, cell diffs. |
| `Models/FirewallPolicyKnownAfterApplyLabels.cs` | F10 labels from `NestedConfigurationReferences`. |

**Flow.**

1. Fallback to the generic renderer when `ResourceChange` is `null`, or when any of
   `nat_rule_collection`, `network_rule_collection`, `application_rule_collection`, or any
   collection's `rule` list, is non-empty in the raw JSON but has no `NamedElements` (it did
   not qualify, for example because of duplicate or unknown names).
2. Render through `DefaultResourceRenderer` with two additions to that class: an optional
   `excludeAttribute` predicate (rows under the three collection lists are left out of the
   attribute table and the large-value section) and the existing `renderAdditionalSection`
   callback for the collection sections. The "no attribute changes" message is evaluated on
   the unfiltered rows, so a group whose only changes are in collections does not print it.
   This gives F2 with the normal table.
3. Collection sections, ordered NAT, network, application, then ascending priority (after
   value, else before), then name (F11). Shown collections come from the tree (F12).

**Heading (F3).** `#### {marker} {NAT|Network|Application} rule collection {code(name)} —
priority {code(p)}, {action}`. A changed priority renders `{code(before)} → {code(after)}`;
a changed action renders its formatted before and after values the same way. The action value
is formatted with the existing `access`/`action` icon rule. Create and delete headings have no
marker.

**Rule table.** Shown rules of that collection from the tree, ordered by name. A Changed
collection with no shown rules gets the paragraph `No rule changes.` instead of a table (F5).
On create and delete, the Change column is omitted (F13).

**Columns and items (F6, F7, F8).** Each cell is a list of items. Kind markers:

| Source attribute(s) | Item display |
|---|---|
| `protocols` (network, NAT) | existing protocol formatting (`🔗 TCP`, `📨 UDP`, `📡 ICMP`, `Any`) |
| `protocols` (application, objects) | `{type}:{port}` |
| `source_addresses`, `destination_addresses`, `destination_address`, `translated_address` | `🌐 {value}` |
| `source_ip_groups`, `destination_ip_groups` | `🆔 {resource name}` from the Azure resource ID; the raw value when it is not an ID |
| `destination_fqdns`, `translated_fqdn` | `{value}` |
| `destination_urls` | `📄 {value}` |
| `destination_fqdn_tags` | `🏷️ {value}` |
| `web_categories` | `📚 {value}` |
| `destination_ports`, `translated_port` | existing port formatting (`🔌 53`) |
| `terminate_tls` | existing boolean formatting; `-` when null |
| `description` | `{value}`; `-` when empty |

The IP group shows the resource-name label (`🆔 ipg-app`) that the Azure resource ID formatter
produces, without resource group and subscription, as in the approved mock-up. This keeps
merged cells readable.

**Cells (F9).**

- An unchanged cell shows its items as inline code joined with `<br>`.
- A cell is changed when the tree has a row under the rule, with `IsUnchanged == false`,
  whose `RelativeName` belongs to one of the cell's attributes. A changed cell shows every
  before item prefixed `-` and every after item prefixed `+`. A new core helper
  `MarkdownHelpers.FormatItemListDiff(before, after, LargeValueFormat)` produces one line per
  item with the target's diff styling. `FormatDiff` prefixes only the first line of
  multi-line text, so it does not fit.
- Added and removed rules show single values only.
- Changed attributes that no column consumes (for example `http_headers`) are appended to the
  Description cell as `- {attribute}: {compact before}` / `+ {attribute}: {compact after}`
  lines through the same helper.
- A value marked sensitive on a side shows `(sensitive)` unless `--show-sensitive`, checked
  with that side's indexed path.

**Known after apply (F10).** Parsing gains
`ConfigurationReferenceResolver.BuildNestedBlockReferenceIndex(configuration)`. It walks
nested block arrays in `expressions`, keys a block by its `name.constant_value` through
`TerraformKeyPath.FormatKey`, skips blocks without a constant name (for example dynamic
blocks), and records attribute references in source order without duplicates. It is a
separate index from the existing one, because existing consumers iterate a resource's
references and must not see new entries. `ResourceChangeStage` attaches the resource's
entries as `ResourceChangeModel.NestedConfigurationReferences` (keyed attribute path →
references). Labels for one rule attribute:

1. Reduce its references to distinct resource-level references, in order, with
   `ReferenceSelector.SelectResourceLevelReference` applied to each one.
2. Whole attribute unknown: one item `(known after apply: {ref})` per distinct reference.
   With no resource reference, one item from `ReferenceSelector.SelectBestReference`, else
   `(known after apply)`.
3. Some elements unknown: references assigned by position when their count equals the count
   of unknown elements; the single reference for every unknown element when there is one;
   otherwise `(known after apply)` for each.

The generic table keeps its top-level reference lookup (G8 "unchanged"). Using nested
references there too is recorded as an open question.

### 12. Hiding unchanged items in existing tables (U1, U2)

On update and replace, each renderer drops rows whose change icon is `ActionIcons.Unchanged`
unless `IRenderContext.ShowUnchangedValues`, and omits the heading and table when no row
remains. The no-data fallback checks stay on the unfiltered view models.

| Table | File |
|---|---|
| Classic network and application rule collections | `Providers/AzureRM/Renderers/AzureRmResourceRenderers.cs` |
| NSG security rules | same file (`NsgRenderer`) |
| Variable group and build definition variables | `Providers/AzureDevOps/Renderers/AzureDevOpsResourceRenderers.cs` |
| Inline parent-child children | `ReportModelBuilder.ParentChildMerging.cs` (§10) |

The Azure DevOps renderers choose the table by action, not by which list is non-empty.
Otherwise an update whose variables are all hidden falls through to the create-style
"Variables" table.

### 13. Bitbucket

`BitbucketMarkdownPostProcessor` converts `&emsp;` to the U+2003 character so indentation
survives Bitbucket's markdown-only rendering. ASCII spaces would be trimmed from table cells.

### Consequences and risks

- **Intended snapshot changes:** summaries and drift of resources with named lists
  (for example NSG `security_rule`), generic tables of such resources, and every U1 table
  (unchanged rows disappear). Each changed snapshot is reviewed and justified in the commit
  (`SNAPSHOT_UPDATE_OK`).
- **Resources with resource-specific tables** (NSG, classic firewall) get name-keyed generic
  summaries and drift paths, while their tables are unchanged. This reads G12 as applying to
  layouts, not to the shared summary (open question).
- **Body JSON:** the azapi body renderer reads raw JSON and is unchanged. Its generic summary
  and drift paths, and msgraph bodies (which render through the generic table), follow name
  matching (open question).
- **File size:** `ReportModelBuilder.ParentChildMerging.cs` is already over 1,000 lines. This
  feature adds only a few lines to it. Refactoring it is out of scope.
- **Feature reference:** the specification cites "feature 127" for known-after-apply
  references. That feature is 102 (`docs/features/102-known-after-apply-rendering/`).

## Test Plan

All tests are TUnit, in `src/tests/Oocx.TfPlan2Md.TUnit/`. New generic tests go in
`MarkdownGeneration/NamedLists/`, template tests in `Providers/AzureRM/`. Test plans are
built inline with the helpers in `MarkdownGeneration/Collections/CollectionPlanTestSupport.cs`,
except the snapshot plans, which go in `TestData/`.

### Coverage matrix: generic name matching

| Success criterion | Test(s) | Type |
|---|---|---|
| Insert in middle → one ➕ group, others unchanged | `Build_ElementInsertedInMiddle_PairsRemainingElementsByName`; `Render_ElementInsertedInMiddle_ShowsOnlyAddedGroup` | unit, render |
| Remove from middle → one ❌ group | `Render_ElementRemovedFromMiddle_ShowsOnlyRemovedGroup` | render |
| Changed element: one 🔄 header, changed attributes only, relative names | `Render_ChangedElement_HeaderThenChangedRowsWithRelativeNames`; `Render_ChangedElement_NameRowNotRepeated` | render |
| Added/removed element shows all attributes with `-` | `Render_AddedElement_ShowsAllNonNullAttributesWithDashBefore`; `Render_RemovedElement_ShowsAllNonNullAttributesWithDashAfter` | render |
| Unchanged hidden; `--show-unchanged-values` shows ⏺️ and all attributes | `Render_UnchangedElement_HiddenByDefault`; `Render_ShowUnchangedValues_UnchangedElementWithMarkerAndAllRows`; `Render_ShowUnchangedValues_ChangedElementIncludesUnchangedRows`; `Build_ShowUnchangedValues_MarksRowsUnchanged` | render, unit |
| Nested lists matched at any depth, nested indented headers | `Build_NestedQualifyingList_ProducesNestedKeyedPaths`; `Build_ThreeLevelNesting_KeysEveryLevel`; `Render_NestedElements_HeadersIndentedOneLevelDeeper` | unit, render |
| Parent with only nested changes shows 🔄 and only nested changes | `Build_ParentWithOnlyNestedChanges_StatusChangedWithoutOwnRows`; `Render_ParentWithOnlyNestedChanges_ContainsOnlyNestedGroup` | unit, render |
| Non-qualifying lists keep index rows | `Build_DuplicateNameOnOneSide_ListKeepsIndexedPaths`; `Build_NameUnknownAfterApply_ListKeepsIndexedPaths`; `Build_ListUnknownAfterApply_ListKeepsIndexedPaths`; `Build_ElementUnknownAfterApply_ListKeepsIndexedPaths`; `Build_NullName_ListKeepsIndexedPaths`; `Build_EmptyName_ListKeepsIndexedPaths`; `Build_MissingName_ListKeepsIndexedPaths`; `Build_NameSensitiveOnEitherSide_ListKeepsIndexedPaths`; `Build_ElementSensitive_ListKeepsIndexedPaths`; `Build_NonObjectElement_ListKeepsIndexedPaths`; `Build_NullElement_ListKeepsIndexedPaths`; `Build_TwoLists_EvaluatedIndependently` | unit |
| Nested non-qualifying list: indexed rows, natural order, inside parent group | `Render_NonQualifyingNestedList_IndexedRowsInsideParentGroupInNaturalOrder` | render |
| Rename → one ❌ and one ➕ | `Build_RenamedElement_ProducesRemovedAndAddedElements`; `Render_RenamedElement_ShowsRemovedAndAddedGroups` | unit, render |
| Create/delete grouped without markers | `Render_Create_GroupHeadersWithoutMarkers`; `Render_Delete_GroupHeadersWithoutMarkers` | render |
| Order-only change reported, otherwise not | `Build_SameElementsReordered_ReportsOrderChange`; `Build_ReorderWithContentChange_ReportsNoOrderChange`; `Build_ReorderWithAddedElement_ReportsNoOrderChange`; `Render_OrderOnlyChange_ShowsOrderChangedRowAndNoElementGroups` | unit, render |
| Existing value rules inside elements | `Render_ElementAttributeFormatting_MatchesIndexedRowFormatting` (registry receives `SourcePath`); `Build_PrimitiveCollectionInMovedElement_ComparesElementsByName`; `Build_KnownAfterApplyInElement_UsesTopLevelReferenceLabel`; `Build_CaseOnlyAzureIdChangeInElement_RowSuppressedAndElementHidden`; `Build_LargeValueInElement_ClassifiedWithSourcePath` | unit, render |
| No sensitive value or name without `--show-sensitive` | `Build_SensitiveAttributeInElement_IsMasked`; `Render_SensitiveName_ListIndexedAndNameNeverRendered`; `BuildResourceDrift_SensitiveAttributeInElement_IsMasked`; `IsSensitiveAttribute_PerSidePaths_ChecksEachSideWithItsOwnPath` | unit, render |
| Large values under keyed paths | `Render_LargeValueInElement_HeadingUsesKeyedPath` | render |
| Summary counting and naming | `BuildChangedAttributesSummary_AddedAndChangedElements_NamesEachElementOnce`; `BuildChangedAttributesSummary_ParentWithOnlyNestedChanges_CountsNestedOnly`; `BuildChangedAttributesSummary_AddedElementWithNestedElements_CountsAddedElementOnly`; `BuildChangedAttributesSummary_ChangedParentWithOwnAndNestedChanges_CountsBoth`; `BuildChangedAttributesSummary_AttributesOutsideNamedLists_CountAsBefore`; `BuildChangedAttributesSummary_OrderOnlyChange_CountsListOnce`; `BuildUpdateSummary_NamedElements_UsesKeyedElementPaths`; `BuildReplaceSummary_NamedElements_CountsEntries` | unit |
| Drift per name, add/remove isolated | `BuildResourceDrift_ElementChangedByDrift_UsesKeyedPaths`; `BuildResourceDrift_ElementAddedByDrift_EntriesOnlyForThatElement`; `BuildResourceDrift_ElementRemovedByDrift_EntriesOnlyForThatElement` | unit |
| `--drift` modes and scalar grouping still work | `BuildResourceDrift_RelevantMode_SelectsByAddressWithKeyedPaths`; `BuildResourceDrift_NoneMode_NoEntries`; `GroupDrift_SameKeyedPathAcrossResources_GroupsTogether` | unit |
| Special-character names | `FormatKey_PlainName_ReturnsQuotedKey`; `FormatKey_QuoteAndBackslash_EscapesBoth`; `FormatKey_ControlCharacters_EscapesThem`; `FormatKey_TemplateSequences_EscapesThem`; `EscapeAttributePath_IndexedPath_UnchangedFromPreviousEscaping`; `EscapeAttributePath_KeySegmentWithMarkdownCharacters_EscapesThem`; `Render_NameWithPipeBacktickAngleBracketsAndLinkSyntax_TableHeadingAndSummaryIntact` | unit, render |
| Resource-specific and inline child tables keep layouts | existing snapshot tests (`firewall-rules.md`, `nsg-with-separate-rule-updates.md`, `ParentChildUatSnapshotTests`) change only by U1 hiding; `RemoveInlineAttributeChanges_InlineNamedList_PrunesNamedElements` | snapshot, unit |
| (regression) Resources without qualifying lists unchanged | `Render_ResourceWithoutNamedLists_OutputIdenticalToIndexedRendering`; all unaffected snapshots stay byte-identical | render, snapshot |

### Coverage matrix: firewall policy rule collection group template

| Success criterion | Test(s) | Type |
|---|---|---|
| Template used automatically for create, update, replace, delete | `Render_Update_UsesTemplate`; `Render_Create_UsesTemplate`; `Render_Replace_UsesTemplate`; `Render_Delete_UsesTemplate` | render |
| Heading: marker, type, name, priority, action; changed values before → after | `Render_CollectionHeading_ContainsMarkerTypeNamePriorityAndAction`; `Render_ChangedPriority_HeadingShowsBeforeAndAfter`; `Render_ChangedAction_HeadingShowsBeforeAndAfter` | render |
| Collection-level-only change: heading and "No rule changes." | `Render_CollectionLevelOnlyChange_HeadingAndNoRuleChangesText` | render |
| Matching by name within collection and type; insertion marks nothing else | `Render_RuleInsertedInMiddle_OnlyInsertedRuleShown`; `Render_CollectionInsertedInMiddle_OtherCollectionsHidden`; `Render_SameNameInDifferentCollectionTypes_MatchedWithinType` | render |
| F6 columns | `Render_NetworkRules_HaveNetworkColumns`; `Render_ApplicationRules_HaveApplicationColumns`; `Render_NatRules_HaveNatColumns` | render |
| Merged Source/Destination, kinds distinguishable | `BuildSourceCell_AddressesAndIpGroups_MergedWithKindMarkers`; `BuildDestinationCell_NetworkRule_MergesAddressesIpGroupsAndFqdns`; `BuildDestinationCell_ApplicationRule_MergesAllFiveKinds`; `BuildNatCells_DestinationAndTranslated_IncludeAddressFqdnAndPorts` | unit |
| IP groups by name | `BuildIpGroupItem_AzureResourceId_ShowsResourceNameLabel`; `BuildIpGroupItem_NotAResourceId_ShowsRawValue` | unit |
| Changed rule: every column, `-`/`+` in changed cells, single values elsewhere | `Render_ChangedRule_DiffsChangedCellsAndShowsSingleValuesInOthers`; `FormatItemListDiff_SimpleDiff_PrefixesEveryItem`; `FormatItemListDiff_InlineDiff_StylesEveryItem` | render, unit |
| Change without own column visible | `Render_HttpHeadersChange_VisibleInDescriptionCell` | render |
| Known-after-apply references | `BuildNestedBlockReferenceIndex_ConstantNames_IndexesKeyedPaths`; `BuildNestedBlockReferenceIndex_NonConstantName_SkipsBlock`; `BuildNestedBlockReferenceIndex_PreservesSourceOrder`; `ResolveLabels_WholeAttributeUnknownWithReferences_OneLabelPerReferencedResource`; `ResolveLabels_UnknownElementsMatchingReferenceCount_AssignsByPosition`; `ResolveLabels_SingleReference_UsedForEveryUnknownElement`; `ResolveLabels_NoReferences_PlainPlaceholder`; `ResolveLabels_CountMismatch_PlainPlaceholders` | unit |
| Unchanged rules and collections hidden; ⏺️ with `--show-unchanged-values` | `Render_UnchangedRulesAndCollections_HiddenByDefault`; `Render_ShowUnchangedValues_UnchangedRulesAndCollectionsWithMarker` | render |
| Collection order | `Render_Collections_OrderedNatNetworkApplicationThenPriorityThenName` | render |
| Create/delete: all shown, no Change column | `Render_Create_AllCollectionsAndRulesWithoutChangeColumn`; `Render_Delete_AllCollectionsAndRulesWithoutChangeColumn` | render |
| Summary names changed rules and collections | `BuildChangedAttributesSummary_RuleCollectionGroup_NamesRulesAndCollections` | unit |
| Same information for azuredevops, github, bitbucket | `FirewallPolicyRuleCollectionGroup_AzureDevOps_MatchesSnapshot`; `..._GitHub_MatchesSnapshot`; `..._Bitbucket_MatchesSnapshot` | snapshot |
| (robustness) Non-qualifying lists fall back | `Render_DuplicateRuleNames_FallsBackToGenericRenderer`; `Render_UnknownCollectionList_FallsBackToGenericRenderer` | render |
| (F2) Group attributes in normal table | `Render_GroupPriorityChange_ShownInAttributeTableWithoutCollectionRows`; `Render_OnlyCollectionChanges_NoAttributeChangesMessageAbsent` | render |
| (masking) Sensitive rule value | `Render_SensitiveRuleValue_MaskedWithoutShowSensitive` | render |

### Coverage matrix: existing resource-specific tables

| Success criterion | Test(s) | Type |
|---|---|---|
| Unchanged items hidden by default, shown with ⏺️ under `--show-unchanged-values` | `Render_ClassicNetworkRuleUpdate_UnchangedRulesHiddenByDefault` / `..._ShownWithShowUnchangedValues`; same pair for classic application rules, NSG, variable group, build definition; `BuildInlineRows_UnchangedInlineChild_HiddenByDefault` / `..._ShownWithShowUnchangedValues` | render, unit |
| Empty table omitted with heading | `Render_ClassicNetworkRuleUpdateAllUnchanged_RuleTableAndHeadingOmitted`; same for NSG, variable group, build definition; `BuildInlineRows_AllInlineChildrenUnchanged_GroupNotAdded`; `BuildInlineRows_HiddenUnchangedInlineRows_MixedSourcesWarningKept`; `Render_VariableGroupUpdateAllUnchanged_DoesNotFallBackToCreateTable` | render, unit |
| Create and delete unchanged | existing create/delete snapshots for these tables stay byte-identical | snapshot |

### Cross-cutting

| Concern | Test(s) | Type |
|---|---|---|
| Markdown validity | `MarkdownLintIntegrationTests` over the new snapshots | lint |
| Bitbucket indentation | `Process_EmSpaceEntity_ConvertedToEmSpaceCharacter` | unit |
| Provider isolation | existing `ArchitectureBoundaryTests` pass; no `azurerm`/`firewall` identifiers in `MarkdownGeneration/` | architecture |
| Snapshots | new `name-matched-lists.md`, `name-matched-lists-show-unchanged.md`, `firewall-policy-rule-collection-group{,-github,-bitbucket}.md`; intentional updates to existing ones | snapshot |

### Edge cases to include in fixtures

- A name containing `.`, `[`, `]`, `"`, `\`, `|`, a backtick, `<b>`, `](x)` and `*`.
- The same element name in two different lists of one resource.
- One side `null` or absent, the other side populated (create-like and delete-like lists).
- An element whose only attribute is `name` (header-only group).
- An element whose only change is a large value.
- A qualifying list nested in a non-qualifying one (`site_config[0].ip_restriction`).
- Names that differ only by case (removal plus addition).
- A list of ten or more elements, to prove name order rather than index order.

## UAT Plan

UAT is required: the change alters generic tables, summaries, drift, a new template and four
existing tables in every render target.

The Developer builds `uat-plan.json` (one plan) and renders it twice:
`uat-plan.md` (defaults) and `uat-plan-show-unchanged.md` (`--show-unchanged-values`). Both are
passed to `scripts/uat-run.sh` with `--platform both`.

### Required resources in `uat-plan.json`

| # | Resource | Action | Content | Validation focus |
|---|---|---|---|---|
| 1 | `azurerm_application_gateway.main` | update | 8 `http_listener` (insert `app-private-http` mid-list; add `firewall_policy_id` to `app-argocd-http`); `request_routing_rule` renamed; `backend_address_pool` with `ip_addresses` change; `frontend_port` reordered only; `ssl_certificate` with sensitive `password` change; one listener name `api|v2 <beta>` | One ➕ listener, one 🔄 listener, unchanged listeners hidden; rename as ❌+➕; compact collection inside group; `🔀 order changed` row; masked password; special-character name renders in table, summary and large-value heading; WAF policy ID formatted |
| 2 | `azurerm_web_application_firewall_policy.waf` | update | `custom_rules` (named) with nested `match_conditions` (unnamed) changed in one rule; a long `match_values` list to force a large value | Nested indexed rows inside a named group in natural order; large value heading `custom_rules["…"].match_conditions[0]…` |
| 3 | `azurerm_firewall_policy_rule_collection_group.a_to_b` | update | NAT, network and application collections. Network: rule inserted, rule whose `destination_ip_groups` move to new IP groups (known after apply, with configuration references), one unchanged rule. Network collection `E-to-F` with priority change only. Added and removed application collections. Application rule with `destination_fqdns`, `destination_urls`, `destination_fqdn_tags`, `web_categories`, `terminate_tls` and an `http_headers` change | T1 layout; heading markers, priority `170 → 175`; "No rule changes."; merged Source/Destination with distinguishable kinds; `🆔` IP group names; `(known after apply: azurerm_ip_group.new_a)`; `http_headers` in Description; NAT → network → application order; summary line |
| 4 | `azurerm_firewall_policy_rule_collection_group.created` | create | Two collections with rules | No Change column, no markers |
| 5 | `azurerm_firewall_policy_rule_collection_group.deleted` | delete | One collection | No Change column |
| 6 | `azurerm_network_security_group.nsg` | update | One changed rule, three unchanged | Only the changed rule shown; summary names `security_rule` element |
| 7 | `azurerm_firewall_network_rule_collection.classic` | update | One added rule, two unchanged | Unchanged rows hidden; layout otherwise unchanged |
| 8 | `azuredevops_variable_group.vars` | update | One changed variable, two unchanged | Unchanged hidden |
| 9 | `azurerm_lb.dup` | update | `frontend_ip_configuration` with a duplicate name | Indexed rows, no groups |
| 10 | resource drift on `azurerm_application_gateway.main` | drift | A listener added outside Terraform | Drift entry path `http_listener["…"]…` only for that listener |

In `uat-plan-show-unchanged.md` the tester checks the ⏺️ elements, rules, collections and
table rows, and that changed elements show their unchanged attributes.

### Platform checks (GitHub and Azure DevOps)

- `&emsp;` indentation is visible in group rows at depth 1 and 2.
- Group header bold and code spans render, and no cell or row is broken by special characters.
- Template headings render as h4 with code spans. Diff cells are coloured in Azure DevOps and
  `-`/`+` prefixed in GitHub, one item per line.
- The `<summary>` line shows element entries with code formatting.

Bitbucket is covered by snapshot tests, not by UAT.

## Ordered Tasks

Each task leaves the build green and its tests passing. "Tests" names test classes or the
matrix rows above.

- [ ] **Task 1: Terraform key form helper** (P1, deps: none)
  `Parsing/TerraformKeyPath.cs` with `FormatKey`. Tests: `TerraformKeyPathTests`
  (`FormatKey_*`). Covers G9, G19.

- [ ] **Task 2: Path escaping helper** (P1, deps: 1)
  Move `EscapeAttributeName` to `MarkdownHelpers.EscapeAttributePath` with key-segment
  escaping (§7). Replace both call sites. Tests: `EscapeAttributePath_*`. Existing snapshots
  must stay byte-identical. Covers G9, G19.

- [ ] **Task 3: `NamedListAlignment`** (P1, deps: 1)
  Qualification, pairing, keyed flattening with source paths, elements, order changes,
  `TryGetPairs`, `ElementOf` (§2). Tests: all `Build_*` alignment rows in the generic matrix.
  Covers G1, G2, G3, G7.

- [ ] **Task 4: Model additions** (P1, deps: 3)
  `AttributeChangeModel` properties, `NamedElementModel`, `ResourceChangeModel.NamedElements`
  (§3). `SourcePath` defaults to `Name` at every other construction site (factories that build
  rows, `MsGraph` secondary rows, code analysis). Tests: compile plus existing suite green.

- [ ] **Task 5: Stage integration** (P1, deps: 3, 4)
  `ResourceChangeStage.NamedLists.cs`, per-side sensitivity overload, `PrimitiveCollectionDiffer`
  alignment walk, `after_unknown` and registry lookups through source paths, order rows,
  `IsUnchanged` (§4). Tests: `Build_*` stage rows (sensitivity, known after apply, compact
  collection, large value, show-unchanged, order row), `IsSensitiveAttribute_PerSidePaths_*`.
  Covers G2, G5, G7, G8, G14.

- [ ] **Task 6: Registry lookups use `SourcePath`** (P1, deps: 5)
  Attribute change filters, finding indicators, `FormatCollectionCell` element formatting.
  Tests: `Render_ElementAttributeFormatting_MatchesIndexedRowFormatting`,
  `Build_CaseOnlyAzureIdChangeInElement_*`. Covers G8.

- [ ] **Task 7: `NamedElementTree`** (P1, deps: 4)
  Status, visibility, sibling order, `ChangedEntries` (§5). Tests:
  `NamedElementTreeTests` (status, visibility, parent with nested-only changes, order).
  Covers G5, G10.

- [ ] **Task 8: Grouped generic table** (P1, deps: 2, 6, 7)
  `DefaultResourceRenderer.NamedElements.cs` (§6). Tests: all `Render_*` rows of the generic
  matrix, `Render_ResourceWithoutNamedLists_OutputIdenticalToIndexedRendering`. Covers G4,
  G5, G6, G8, G15, G19.

- [ ] **Task 9: Summaries** (P1, deps: 7)
  New `BuildChangedAttributesSummary` signature and its five callers. Update and replace text
  summaries (§8). Tests: summary rows of the generic matrix. Covers G10.

- [ ] **Task 10: Parent-child pruning and drift verification** (P1, deps: 5, 7)
  Prune `NamedElements` in `RemoveInlineAttributeChanges` (§10, first bullet). Drift needs no
  code: add the drift tests (§9). Tests: `RemoveInlineAttributeChanges_*`,
  `BuildResourceDrift_*`, `GroupDrift_*`. Covers G11, G12.

- [ ] **Task 11: Bitbucket indentation** (P2, deps: 8)
  `&emsp;` conversion (§13). Tests: `Process_EmSpaceEntity_*`.

- [ ] **Task 12: Generic snapshots and existing snapshot review** (P1, deps: 8–11)
  `TestData/name-matched-lists-plan.json`, snapshots `name-matched-lists.md` and
  `name-matched-lists-show-unchanged.md`, markdownlint coverage. Regenerate the existing
  snapshots with `scripts/update-test-snapshots.sh`. Review every diff: only resources with
  qualifying lists may change, and only as G4–G10 describe. Commit with `SNAPSHOT_UPDATE_OK`
  and a per-file reason.

- [ ] **Task 13: Hide unchanged items in existing tables** (P1, deps: none; may run before
  Task 3)
  Renderer filtering and empty-table omission for classic firewall, NSG and Azure DevOps
  tables. Inline child filtering, `HasMixedSources` and the group skip (§10, second bullet;
  §12). Tests: existing-tables matrix. Snapshot updates as in Task 12. Covers U1, U2.

- [ ] **Task 14: Nested configuration reference index** (P2, deps: 1)
  `ConfigurationReferenceResolver.BuildNestedBlockReferenceIndex`, wired into
  `ResourceChangeStage` as `NestedConfigurationReferences` (§11 F10). Tests:
  `BuildNestedBlockReferenceIndex_*`. Covers F10.

- [ ] **Task 15: `FormatItemListDiff`** (P2, deps: none)
  Core helper for per-item `-`/`+` lines in both diff formats (§11 Cells). Tests:
  `FormatItemListDiff_*`. Covers F9, F15.

- [ ] **Task 16: `DefaultResourceRenderer` extension points** (P2, deps: 8)
  `excludeAttribute` predicate and no-changes message on unfiltered rows (§11 Flow 2).
  Tests: `Render_GroupPriorityChange_*`, `Render_OnlyCollectionChanges_*`. Covers F2.

- [ ] **Task 17: Template cells** (P2, deps: 14, 15)
  `FirewallPolicyRuleCells.cs` and `FirewallPolicyKnownAfterApplyLabels.cs`: columns, kinds,
  IP group labels, masking, unknown labels, other-attribute lines. Tests: `Build*Cell*`,
  `BuildIpGroupItem_*`, `ResolveLabels_*`. Covers F6–F10.

- [ ] **Task 18: Template view model and renderer** (P2, deps: 7, 16, 17)
  Factory, view model, renderer, registration, fallback, ordering, headings, "No rule
  changes." (§11). Tests: template `Render_*` rows, summary row. Covers F1–F5, F11–F14.

- [ ] **Task 19: Template snapshots** (P2, deps: 11, 18)
  `TestData/firewall-policy-rule-collection-group-plan.json` and the three target snapshots,
  markdownlint coverage. Covers F15.

- [ ] **Task 20: Documentation** (P2, deps: 12, 19)
  `docs/architecture.md` (named-list alignment in the staged pipeline, ADR-012 in the decision
  table), `docs/features.md` and `README.md` (new template, name matching, unchanged items
  hidden in resource-specific tables), `--show-unchanged-values` help text in
  `CLI/HelpTextProvider.cs` if it describes tables, and the comprehensive demo via the
  `generate-demo-artifacts` skill.

- [ ] **Task 21: UAT artifacts** (P2, deps: 20)
  `uat-plan.json`, `uat-plan.md` and `uat-plan-show-unchanged.md` as specified in the UAT Plan,
  with the per-report validation instructions for `scripts/uat-run.sh`. The Developer prepares
  them; UAT runs after code review.
