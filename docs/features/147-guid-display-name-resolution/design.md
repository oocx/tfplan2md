# Design: Identity Resolution for Generic Resources

Specification: [specification.md](specification.md) (approved 2026-12-11; open questions 13 to 16
answered as assumed; question 15 was reversed by the Maintainer at UAT on 2026-12-12: summary lines
show names only, for every ID that the table cell names). Cross-cutting decision: [ADR-014](../../adr-014-identity-resolution-and-legend-markers.md).

## Architecture & Trade-offs

### Starting point and prerequisite

- Implementation starts only after the separate bug-fix work item (msgraph summary lines missing
  `displayName`, plus the other issue #674 item-9 defects) is merged to `main` and this branch is
  rebased on it. The msgraph summary additions (decision S3) build on the summary path that fix
  introduces. Task 0 checks this.
- Today, identity names come from attribute-specific `IValueFormatter`s registered per provider
  pattern in `ValueFormatterRegistry`: `PrincipalIdFormatter`, `RoleDefinitionFormatter`
  (`Providers/AzureRM`), `TenantIdFormatter`, `ManagementGroupIdFormatter`, `AppRoleIdFormatter`,
  `EnrichedAzureScopeFormatter` via `AzureResourceIdFormatter` (`Platforms/Azure`,
  `MarkdownGeneration/Services`) and the four `Azdo*Formatter`s (`Providers/AzureDevOps`).
  Resource-specific views format identities themselves (`RoleAssignmentViewModelFactory`,
  `BuildDefinitionFormatters`, the member row extractors). `msgraph` registers no value formatter,
  and drift renderers format raw values without the registry.
- Formatting happens in two phases: at model-build time, stage by stage across all resources
  (summaries, provider view models, parent-child rows, large-value classification), and at render
  time (generic table, collections, `Large values`, drift). Call sites receive a
  `ValueFormatterRegistry`, never the resource they format for.

### Decision 1: How resolved values reach the output (ADR-014)

The legend lists values in order of first appearance in a resource's output, and "same name,
different IDs" is decided on the values a resource shows. Both are only known once the resource
is fully formatted, across both phases.

| Option | Summary | Verdict |
| --- | --- | --- |
| A. Deferred identity markers | Write icon and name eagerly; append an invisible marker after the name; finalize each resource or drift entry after it is rendered (legend, ID suffix on collisions) | **Selected** |
| B. Structured identity values in the model | Replace formatted strings in view models with identity-aware values | Rejected: rewrites most of the rendering layer |
| C. Resource-bound registry ledger | Record formatter calls per resource | Rejected: records calls instead of output (large-value probes, filtered rows), and "current resource" is undefined in stage-by-stage build and parent-child merging |
| D. Plan-wide collisions | Decide collisions across the whole plan | Rejected: shows IDs where no collision is visible; still needs a per-resource legend mechanism |

Option A follows the existing `SensitiveValueTokens` precedent and leaves escaping where it is:
only the ID suffix is deferred, and IDs contain no character that needs escaping. Details in
ADR-014.

### Decision 2: Where the generic resolver plugs into formatting

| Option | Pros | Cons |
| --- | --- | --- |
| **a. Lowest-specificity formatter in `ValueFormatterRegistry` (selected)** | Every table, collection, `Large values`, azapi body and member-table call site already goes through the registry; existing attribute-specific formatters keep priority automatically (specificity order) | Ambiguous values need a marker without changing the default text, so the central helpers need one small hook |
| b. Explicit call at every site | Fully visible control flow | About a hundred call sites; any missed site silently skips resolution |

`GenericIdentityValueFormatter` is registered last (`MatchPattern(null, null, null, null)`) by
`ProviderContributionSet.CreateValueFormatterRegistry(IdentityServices?)`. For an ambiguous value it
returns `null`; the central helpers (`FormatAttributeValueTableWithRegistry*`,
`ResolvePlainLargeValue`, `FormatCompactTableValue`) append the ambiguity marker to the default
text through `ValueFormatterRegistry.TryGetIdentityMarker(context)`. `ReportModelBuilder` uses the
registry passed in `ReportModelBuilderServices` instead of creating its own, so build and render
share one registry (the private fallback stays for tests).

### Decision 3: Plan index data

The specification indexes resources of `prior_state` and `planned_values`. tfplan2md does not
parse `planned_values`; for managed resources it holds the same values as
`resource_changes[*].change.after`, which also covers fixtures that omit `planned_values`.
**Decision:** index `prior_state` (all modules, `managed` and `data` modes) plus every
`resource_changes` entry's `before` and `after`. Data sources are included because they appear in
both `prior_state` and `planned_values` and are the usual way configurations look up groups and
users. No parsing change.

### Decision 4: Mapping file sections

- `AzureMappingFileResult` today merges `users`, `groups` and `servicePrincipals` into one
  dictionary (last wins), which hides cross-section duplicates. **Decision:** keep the merged
  dictionaries for the existing resolvers (no name changes) and add `Sections`, a per-section list
  (`MappingSection(Name, Category, Entries)`), used only by the generic resolver.
- New `PrincipalMappingFile` properties `directoryRoles`, `applications`, `namedLocations` read
  through one tolerant `MappingSectionJsonConverter` that accepts both shapes in use today: an
  object map (`"id": "name"`) and an array of `{ "id", "displayName" }` (open question 18).
- `HasNestedSections` and `RecordNestedDiagnostics` include the new sections; `--debug` prints a
  count per new section like the existing sections.

### Decision 5: Built-in catalogs

- Entra role templates (about 130) and first-party applications (about 25) ship as embedded JSON
  (`Platforms/Azure/Identity/Data/EntraRoleTemplates.json`, `FirstPartyApplications.json`), loaded
  through a source-generated `JsonSerializerContext` like `AzureRoleDefinitions.json`. Each file
  records its source URL and retrieval date in a top-level `source` property.
- The three authentication strengths and the Conditional Access keywords are small fixed tables in
  code (`EntraWellKnownIdentities`).
- The existing catalogs (Azure RBAC built-in roles, Microsoft Graph application permissions) are
  adapted as sources, not copied.

### Decision 6: `--unresolved-guids` collection

| Option | Pros | Cons |
| --- | --- | --- |
| **Walk the report model after build (selected)** | Independent of rendering and of `--no-resolve-guids` (open question 10: identical file either way); the report is untouched by construction | Over-approximates slightly: includes values of rows the renderer hides (for example unchanged attributes of an update) |
| Collect from markers during finalization | Exactly the shown values | Needs markers for unresolved values and for `--no-resolve-guids`, which must create no markers |

`UnresolvedGuidCollector` walks `AttributeChanges`, `SecondaryAttributeChanges` and collection
elements of every resource whose output appears in the report (including children merged into a
displayed parent) and every drift entry, asks the resolver for each standalone GUID and records
unresolved ones with the full resource address and the row name (a collection element reports the
collection row's name). ADR-013's completeness contract guarantees that `AttributeChanges` covers
values shown by resource-specific views. A resource's own `id`, `object_id` and `client_id` are not
"considered" and are left out (open question 19). Masked values are never visited.

### Decision 7: Lookup script

`scripts/lookup-unresolved-guids.py`: Python 3, standard library only, calls `az rest` through
`subprocess` (`POST https://graph.microsoft.com/v1.0/directoryObjects/getByIds`, batches of 1,000),
then tries remaining IDs as application client IDs
(`GET /applications(appId='{id}')`, adds hits to `applications`). It writes users, groups,
service principals and applications in the object-map shape, never overwrites an existing entry,
creates the mapping file when missing and prints the IDs it could not find. Python 3 is already a
prerequisite of the user-facing `scripts/validate-azure-cli-commands.sh`; bash plus `jq` was
rejected because merging into existing JSON while preserving entries is error-prone, and PowerShell
because no repository test can run it. The `az` executable is looked up through `PATH` (or
`TFPLAN2MD_AZ`), so tests substitute a stub. The script is not added to the Docker image.

### Decision 8: Legend position and `Provider settings`

The specification places the legend after the attribute table and `Large values` and before
`Provider settings`. Today `MsGraphResourceRenderer` renders `Provider settings` as the
*additional section*, directly after the attribute table and before `Large values`, so both rules
cannot hold for an msgraph resource with `Large values`. **Decision (open question 17):**
`DefaultResourceRenderer` writes the legend anchor after `Large values` (and after child tables and
findings), before inline `Actions`; `MsGraphResourceRenderer` moves `Provider settings` to a new
`RenderTrailingSection` hook rendered after the anchor. Resulting order for every resource:
attribute table, other sections (tags, child tables, findings), `Large values`, legend,
`Provider settings` (msgraph only), `Actions`. Renderers that write no anchor get the legend before
the scope's closing `</details>`. The move applies with and without `--no-resolve-guids`; it changes
msgraph output only when a resource has `Large values`, and no snapshot on `main` contains msgraph
resources.

### Components

| Component | Location | Responsibility |
| --- | --- | --- |
| `ResolvedIdentity`, `IdentityCandidate`, `IdentityCategory`, `IdentityKind`, `IdentitySourceLabel` | `MarkdownGeneration/Identity/` | Records: ID as written, name, icon, kind, source label (`mapping: users`, `plan: <address>`, `built-in`, `built-in (path hint)`, `built-in keyword`) |
| `IIdentityResolver`, `GenericIdentityResolver` | `MarkdownGeneration/Identity/` | Eligibility, randomness, path hint, precedence, ambiguity, self-exclusion, memoization (see Resolution rules) |
| `IIdentitySource`, `IIdentityPathHintProvider`, `IIdentityKeywordCatalog` | `MarkdownGeneration/Identity/` | Abstractions the resolver consumes |
| `PlanIdentityIndex`, `PlanIdentitySource` | `MarkdownGeneration/Identity/` | Index of Decision 3; display identity from `ResourceDisplayIdentityResolver` (honouring `--summary-name-attributes` and sensitivity); kind and icon from `IIdentityKindProvider`; by-address lookup for known-after-apply |
| `IIdentityKindProvider` | `Providers/IProviderModule.cs` (capability), aggregated by `ProviderContributionSet` | Resource type (and state) to `IdentityKind` |
| `IdentityMarkers`, `IdentityMarkerTable` | `MarkdownGeneration/Identity/` | Create, intern, find (raw, HTML-encoded and JSON-escaped forms) and strip markers `<n>` and the legend anchor `` |
| `IdentityPresenter` | `MarkdownGeneration/Identity/` | `Table`, `Summary`, `Plain`, `Drift` presentation per mode (Presentation rules) |
| `IdentityLegendFinalizer`, `IdentityLegendRenderer` | `MarkdownGeneration/Identity/` | Scope finalization; legend `<details>` with Name, ID, Source table, written through the same writer helpers as `Provider settings` |
| `IdentityServices` | `MarkdownGeneration/Identity/` | Run-scoped bundle: options (`Enabled`), resolver, marker table, presenter, plan index; created by `CompositionRoot` |
| `GenericIdentityValueFormatter` | `MarkdownGeneration/Identity/` | `IValueFormatter` and `IDisplayValueFormatter` over the resolver |
| `KnownAfterApplyReference`, `KnownAfterApplyIdentityLabels` | `MarkdownGeneration/Identity/` | Structured reference on `AttributeChangeModel`; cell text for named references |
| `UnresolvedGuidCollector`, `UnresolvedGuidReport`, `UnresolvedGuidsJsonContext` | `MarkdownGeneration/Identity/` | Decision 6; sorted, de-duplicated JSON |
| `MappingFileIdentitySource`, `MappingSectionJsonConverter` | `Platforms/Azure/Identity/`, `Platforms/Azure/` | Mapping sections as a source; tolerant section shapes |
| `EntraBuiltInIdentitySource`, `EntraWellKnownIdentities`, catalog JSON | `Platforms/Azure/Identity/` | Role templates, first-party apps, authentication strengths, keywords; adapters for RBAC roles and Graph app permissions |
| `EntraPathHints` | `Platforms/Azure/Identity/` | Path hint table (camelCase and snake_case) and keyword categories |
| `MsGraphObjectKinds`, `MsGraphSummaryComposer`, `MsGraphIdentityKindProvider` | `Providers/MsGraph/` | URL to kind, Conditional Access state, cross-tenant identity in summary lines; plan kinds for msgraph resources |
| `AzureAdIdentityKindProvider` | `Providers/AzureAD/` | `azuread_user` 👤, `azuread_group` 👥, `azuread_application` and `azuread_service_principal` 💻, `azuread_named_location` 📍, `azuread_directory_role` and `azuread_custom_directory_role` 🛡️ |
| CLI | `CLI/CliParser.cs`, `CliOptions`, `HelpTextProvider`, `ProgramEntry`, `CompositionRoot` | `--no-resolve-guids`, `--unresolved-guids <file>` |

Provider isolation: provider-specific knowledge (msgraph URL kinds, Conditional Access state,
resource-type kinds) stays under `Providers/<Provider>/`; Microsoft Entra data shared by `msgraph`,
`azuread` and `azapi` lives in `Platforms/Azure/Identity/`; the resolver, markers and legend are
provider-neutral in `MarkdownGeneration/Identity/`. No new architecture exemption.

### Resolution rules (`GenericIdentityResolver`)

Input: `IdentityQuery(Value, AttributePath, ResourceType, ProviderName)`.

1. **Eligible values.** The trimmed value equals a hyphenated 8-4-4-4-12 GUID
   (case-insensitive), or it is a keyword of the path hint's category. Everything else is not
   eligible (GUIDs inside larger text, resource IDs, partial GUIDs).
2. **Path hint.** Take the last named segment of the path (drop `[n]` and `["key"]`), remove
   underscores, compare case-insensitively: ends with `users`, `groups`, `roles`,
   `applications`, `locations`; equals `tenantid`; the path ends with
   `authenticationStrength.id`, or the segment is `authenticationstrengthpolicyid`.
3. **Random GUID** (open question 9): version digit `4` and variant digit `8`, `9`, `a` or `b`.
   A non-random GUID without a hint is not eligible. A non-random GUID under a hint only accepts
   candidates of the hinted category.
4. **Mapping file.** Collect every section containing the ID. One section: resolved. Several: the
   hinted section if exactly one matches the hint; otherwise **ambiguous**, which stops
   resolution (raw cell, candidates in the legend as `mapping: <section> (ambiguous)`).
5. **Plan.** Candidates from `PlanIdentityIndex`, excluding self: a candidate whose resource type
   equals the query's resource type and that was indexed under the query's top-level attribute
   (`id`, `object_id`, `client_id`). All remaining candidates agree on the name: resolved
   (`plan: <first address>`). They disagree: ambiguous with `plan: <address> (ambiguous)` rows
   (open question 12).
6. **Built-in.** Random catalog IDs resolve anywhere (`built-in`); non-random ones need a hint of
   their category (`built-in (path hint)`); keywords need their category (`built-in keyword`).
7. Results are memoized per run by (lower-case value, hint category, resource type, top-level
   attribute); the cache is cleared when the plan index is reloaded.

Section and source categories for hints:

| Hint | Mapping sections | Plan kinds | Built-in |
| --- | --- | --- | --- |
| users | `users`, flat `principals` | User | keywords `All`, `None`, `GuestsOrExternalUsers` |
| groups | `groups`, flat `principals` | Group | – |
| roles | `directoryRoles` | DirectoryRole | Entra role templates |
| applications | `applications` | Application | first-party apps; keywords `All`, `None`, `Office365`, `MicrosoftAdminPortals` |
| locations | `namedLocations` | NamedLocation | keywords `All`, `AllTrusted` |
| tenantId | `tenants` | – | – |
| authentication strength | – | – | the three authentication strengths |

Kinds and icons: 👤 user, 👥 group, 💻 application or service principal, 🛡️ directory role, Azure
RBAC role or Graph app permission, 🔑 authentication strength, 📍 named location, 🏢 tenant, 🔑
subscription, 🗂️ management group, Azure DevOps icons as today, keywords none. A plan resource
without a declared kind uses no icon; one without a display identity is named by its address.

### Presentation rules (`IdentityPresenter`)

| Mode | Resolved value | Ambiguous value | `--no-resolve-guids` |
| --- | --- | --- | --- |
| `Table` (attribute tables, member tables, compact collections, azapi body) | `` `<icon> <name><marker>` `` | default text plus marker (no suffix, candidate rows) | legacy text from the existing formatter; generic: `null` (default formatting) |
| `Plain` (`Large values` lines) | `<icon> <name><marker>` | default text plus marker | legacy |
| `Summary` (resource summary lines, HTML `<code>`) | `<code><icon> <name><marker></code>`, no ID; a name without a marker (from the resource's own attributes) keeps its ID | – | today's text, no marker |
| `Drift` (HTML `<code>`) | `<code><icon> <name><marker></code>` | raw code plus marker | raw (as on `main`) |

- Markers are interned per occurrence kind: the same identity in the same mode gets the same
  marker, so equal identities give equal strings and different IDs never compare equal.
- Finalization (per resource `<details>` block, per drift entry): scan markers in order; legend rows
  keyed by (ID case-insensitive, name, source), first appearance wins; names (compared
  case-insensitively) shared by two or more different IDs collide, and each suffix-allowed marker
  of a colliding ID becomes ` (<id as written>)`; every other marker becomes empty; the legend
  `🆔 Identifiers (N)` replaces the anchor; no rows, no legend.
- `MarkdownWriter.BeginResource` (and a new `BeginIdentityScope` for drift entries) records the
  buffer offset and runs the finalizer on dispose. `MarkdownWriter.Build` strips leftover markers
  and anchors.
- Length checks (`IsLargeValue`, compact display) measure text with markers removed.
  `DiffComputation` and the inline character diff render a value that contains a marker as one
  unit (no intra-value highlighting), so a marker is never split.
- The legend is collapsed regardless of `--details` and uses `MarkdownWriter.DetailsOpen` like
  `Provider settings`, so it degrades for Bitbucket the same way.

### Existing resolutions (decision R3; questions 13, 14, 15, 16)

Each existing resolver keeps choosing the name and now also reports the identifier and source.

| Site | Today | With this feature (default) | Legend ID / Source |
| --- | --- | --- | --- |
| `PrincipalIdFormatter` (azurerm `principal_id`, `user_principal_id`, `object_id`; azuread `principal_object_id`, `resource_object_id`) | `👤 Jane Doe (guid)` | `👤 Jane Doe` | GUID / `mapping: users\|groups\|servicePrincipals\|principals` (type from `PrincipalMapper`) |
| `RoleDefinitionFormatter` | `🛡️ Owner (guid)` | `🛡️ Owner` | role GUID (from the resource ID) / `built-in` or `mapping: roles` |
| `AppRoleIdFormatter` | `🛡️ User.Read.All (guid)` | `🛡️ User.Read.All` | GUID / `built-in` |
| `TenantIdFormatter` (attribute) | `🏢 Contoso Corp (guid)` | `🏢 Contoso Corp` | GUID / `mapping: tenants` |
| `TenantIdFormatter` (any-GUID fallback) | as above | defers to the generic resolver when enabled (hint and ambiguity rules apply); unchanged when disabled | – |
| `ManagementGroupIdFormatter` | `🗂️ Production Workloads` | unchanged text plus marker | management group ID / `mapping: managementGroups` or `mapping: tenants` (root rule) |
| `subscription_id` (semantic formatting path) and `EnrichedAzureScopeFormatter` in tables | `Production (guid)`, `… of subscription 🔑 Production (guid)` | `🔑 Production`, `… of subscription 🔑 Production` | subscription ID / `mapping: subscriptions` |
| Tenant root management group in scopes (`EnrichedAzureScopeFormatter`, `RoleAssignmentViewModelFactory`) | `🗂️ Tenant Contoso (guid) root` | `🗂️ Tenant Contoso root` in cells and summary lines | tenant ID / `mapping: tenants` |
| IDs that were raw on a summary line although the cell names them | raw ID | icon and name of the cell, through `SummaryLineIdentity` | as the cell |
| Scopes and other values in summary lines | `👤 My App (guid)`, `… in subscription 🔑 Production (guid)` | `💻 My App`, `… in subscription 🔑 Production`; principal icon from the mapped kind | as above |
| `RoleAssignmentViewModelFactory` table | `` `👤 Jane Doe (User)` [`guid`] ``, `` `🛡️ Reader` (`guid`) `` | `` `👤 Jane Doe` ``, `` `🛡️ Reader` `` | as principal and role rows |
| `Azdo*Formatter`s, `AzureDevOpsDescriptorRowExtractor`, `BuildDefinitionFormatters` repository table | `👥 Platform Team (vssgp…)`, `🗃️ Infrastructure-Platform [guid]` | `👥 Platform Team`, `🗃️ Infrastructure-Platform` | descriptor or GUID / `mapping: azdoUsers\|azdoGroups\|azdoProjects\|azdoRepositories` |
| Feature 163 F2 (long resolved descriptor: display value in table, display plus descriptor in `Large values`) | as described | a resolved long value is not large; name-only cell, descriptor in legend | – |

With `--no-resolve-guids` every row above renders exactly as today (open question 16). Values an
existing resolver cannot name render as today in both modes. The ABAC condition section keeps its
presentation and creates no markers.

### msgraph summary lines (decision S3)

`MsGraphSummaryComposer` extends the summary that the prerequisite fix produces for
`msgraph_resource` and `msgraph_update_resource`:

- `MsGraphObjectKinds` maps the `url` (case-insensitive, leading `/` and API version ignored, one
  trailing segment dropped when the remaining prefix matches) to one of the seven kinds; other URLs
  give no kind. A masked `url` gives no kind.
- Conditional Access state from `body.state` (after state; before state for delete): 🟢 On,
  🧪 Report-only, ⚪ Off, other values as written, masked or unknown omitted; an update that
  changes it shows `before → after`.
- Cross-tenant partner identity: `body.tenantId` through the resolver with path `body.tenantId`,
  presented in `Summary` mode as `🏢 <name>`; unresolved, or with
  `--no-resolve-guids`, the full tenant ID.
- Kind, name and state are separate `<code>` spans; the import marker and changed-attribute list
  keep their position. Kind, name and state ignore `--no-resolve-guids`.
- `MsGraphObjectKinds` also backs `MsGraphIdentityKindProvider` for the plan index.

### Known-after-apply values

- `AttributeChangeModel` gains `KnownAfterApplyReference` (`Address`, optional `Attribute`), set by
  the three producers of `(known after apply: <reference>)` labels
  (`ResourceChangeStage.Helpers`, `MsGraphResourceViewModelFactory`,
  `FirewallPolicyKnownAfterApplyLabels`) when the selected reference is a static resource reference.
  The attribute comes from the most specific configuration reference of that resource
  (`msgraph_resource.named_location[0].id` gives `id`). The label string stays as today.
- At render time the table value helpers (`DefaultResourceRenderer.FormatTableValue`,
  `AzApiBodyRenderer` helpers) ask `KnownAfterApplyIdentityLabels` for the referenced resource's
  identity in the plan index (module-relative address resolved within the referencing resource's
  module). With an identity:
  `` `<icon> <name>` (known after apply: <attribute> of `<address>`) ``, without attribute
  `` `<icon> <name>` (known after apply: `<address>`) ``. No marker, no legend row. Otherwise, with
  a masked value, `each.*`, `count.index`, `local.*` or `--no-resolve-guids`: unchanged.

### Drift

- `DriftSectionRenderer`, `ClassifiedDriftRenderer` and `CollectionDriftRenderer` format values
  through `IdentityPresenter` in `Drift` mode (path from the drift entry), get the services from
  `IRenderContext.Identity`, and open a `BeginIdentityScope` per entry with the anchor written
  before the entry's closing `</details>`, so the legend sits inside the expanded entry.
- Per-resource drift entries show the resource's display identity after the address
  (`ResourceDisplayIdentityResolver` on the drift state plus kind icon), as the summary line of a
  planned change does. All of this is off with `--no-resolve-guids`.

### ABAC conditions (feature 159, question 4)

`ConditionReferenceResolver` receives the generic resolver and the `Enabled` flag; references of
kind `Other` resolve through it (no path, so only random GUIDs) and keep the section's existing
presentation (name in the summary table, name and GUID in `Referenced IDs`). With
`--no-resolve-guids` they stay `not resolved`. The XML comment in `ConditionReferences.cs` that
names `--resolve-all-guids` is rewritten.

### Sensitivity and escaping

- Masked values never reach a formatter as GUIDs (sensitive tokens or `(sensitive)`); the plan
  index skips sensitive `id`, `object_id`, `client_id` values and masked display identities; the
  collector skips masked values. `--show-sensitive` makes values ordinary.
- Names are escaped by the existing helpers for their context at formatting time; the legend
  renderer escapes Name and Source for a markdown table cell and puts IDs in code spans; the summary
  composer HTML-encodes. The deferred ID suffix needs no escaping.

### Behaviour with `--no-resolve-guids`

| Area | Default | `--no-resolve-guids` |
| --- | --- | --- |
| Generic resolution, ambiguity legend rows, drift names, known-after-apply names, ABAC `Other`, cross-tenant summary identity | on | off |
| Existing resolutions | name-only plus legend | today's inline formats, no legend |
| msgraph kind, display name, state | on | on |
| `--unresolved-guids` file | computed | computed identically |
| msgraph `Provider settings` position | after legend | after `Large values` (Decision 8 applies in both modes) |

### Is the architecture contested?

`arch_contested = false`. Option A is the only option that handles build-time and render-time
formatting with the exact semantics the specification requires; B is a rewrite and C and D do not
meet the specification. The remaining choices (Decisions 2 to 8) have one clearly better option
each. Open questions 17 to 19 record the visible interpretations.

### Risks and mitigations

| Risk | Mitigation |
| --- | --- |
| A formatter writes a name without a marker (name-only cell, no legend row) | `IdentityPresenter` is the only way to produce name-only identity text; unit tests per existing formatter assert a legend row; completeness invariant (ADR-013) fails when a GUID disappears from a resource's card |
| A path bypasses `CompositionRoot` and renders legacy output | Components built without `IdentityServices` behave like `--no-resolve-guids`; snapshot and end-to-end tests use production composition (Task 8 checks the test helpers) |
| Markers split by diffs or counted in lengths | Rules in Presentation rules, with dedicated tests |
| Large snapshot churn hides regressions | Frozen `main` baselines rendered with `--no-resolve-guids` (Task 1) |

## Test Plan

All tests are TUnit, named `MethodName_Scenario_ExpectedResult`. New test classes live under
`src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Identity/`, `Platforms/Identity/`,
`Providers/` and `CLI/`. Plans used by several tests go to `TestData/identity-resolution/`
(based on [design-sample-plan.json](design-sample-plan.json) and
[design-sample-principals.json](design-sample-principals.json), extended per scenario).

### Coverage matrix

| Criterion | Tests | Type |
| --- | --- | --- |
| Random GUID matching a mapping entry resolves in any path and resource type, including `msgraph_resource`, `msgraph_update_resource`, `azapi_resource` bodies | `GenericIdentityResolverTests.Resolve_RandomGuidInUsersSection_ReturnsUserIdentity`; `IdentityResolutionRenderingTests.Render_MsGraphResourceBodyGuid_ShowsNameOnly`; `…Render_MsGraphUpdateResourceBodyGuid_ShowsNameOnly`; `…Render_AzApiBodyGuid_ShowsNameOnly`; `…Render_AzurermArbitraryAttributeGuid_ShowsNameOnly` | Unit / Render |
| Every GUID-keyed section can be a source | `MappingFileIdentitySourceTests.Find_EachGuidKeyedSection_ReturnsCandidateWithSectionLabel` (parameterised over `users`, `groups`, `servicePrincipals`, flat `principals`, `subscriptions`, `tenants`, `managementGroups`, `roles`, `azdoUsers`, `azdoProjects`, `azdoRepositories`, `directoryRoles`, `applications`, `namedLocations`) | Unit |
| Plan resource `id`/`object_id`/`client_id` resolves without mapping | `PlanIdentityIndexTests.Load_PriorStateAndResourceChanges_IndexesIdObjectIdClientId`; `…Load_DataSource_IsIndexed`; `IdentityResolutionRenderingTests.Render_GuidOfPlanGroup_ShowsGroupNameWithPlanSource` | Unit / Render |
| Mapping wins over plan and built-in | `GenericIdentityResolverTests.Resolve_GuidInMappingAndPlan_UsesMapping`; `…Resolve_GuidInMappingAndBuiltIn_UsesMapping` | Unit |
| `…0004` under `authenticationStrength.id`, raw elsewhere | `GenericIdentityResolverTests.Resolve_PhishingResistantIdUnderAuthStrengthPath_ResolvesWithPathHintSource`; `…Resolve_PhishingResistantIdInUnhintedPath_NotEligible` | Unit |
| `00000003-…` under `includeApplications`, raw elsewhere | `…Resolve_MicrosoftGraphAppIdUnderIncludeApplications_ResolvesMicrosoftGraph`; `…Resolve_MicrosoftGraphAppIdInUnhintedPath_NotEligible` | Unit |
| Authentication strengths, role templates (Global Administrator, Security Administrator, Directory Synchronization Accounts) and the four named first-party apps offline | `EntraBuiltInIdentitySourceTests.Find_ThreeAuthenticationStrengths_ResolveUnderHint`; `…Find_NamedRoleTemplates_Resolve`; `…Find_FourNamedFirstPartyApplications_Resolve`; `…Catalogs_LoadFromEmbeddedResources_ContainAtLeast120RolesAnd20Apps` | Unit |
| Keywords under hint; `clientAppTypes = all` unchanged | `EntraPathHintsTests.Keyword_AllUnderIncludeUsers_ReturnsAllUsers` (parameterised over the nine keywords); `GenericIdentityResolverTests.Resolve_AllUnderClientAppTypes_NotEligible` | Unit |
| New sections resolve; user entry overrides built-in | `MappingFileIdentitySourceTests.Find_DirectoryRolesApplicationsNamedLocations_Resolve`; `GenericIdentityResolverTests.Resolve_DirectoryRoleMappingForBuiltInTemplate_UsesMappingName`; `…Resolve_ApplicationMappingForFirstPartyApp_UsesMappingName` | Unit |
| `roles` stays Azure RBAC | `GenericIdentityResolverTests.Resolve_GuidInRolesSectionUnderIncludeRoles_NotTreatedAsDirectoryRole`; `RoleDefinitionFormatterTests.TryFormat_CustomRoleFromRolesSection_ResolvesRbacRole` | Unit |
| Ambiguous without hint stays raw, legend lists both; hint selects | `GenericIdentityResolverTests.Resolve_GuidInUsersAndServicePrincipals_ReturnsAmbiguousWithTwoCandidates`; `…Resolve_AmbiguousGuidUnderUsersHint_ResolvesUser`; `IdentityResolutionRenderingTests.Render_AmbiguousGuid_RawCellAndTwoAmbiguousLegendRows` | Unit / Render |
| Mapping files without new sections behave as before | `AzureMappingFileParserTests.TryParse_ExistingNestedFile_ResultUnchanged`; `…TryParse_FlatFile_ResultUnchanged`; `…TryParse_NewSectionsObjectMapAndArrayShapes_BothParsed` | Unit |
| Case-insensitive match; legend shows ID as written | `GenericIdentityResolverTests.Resolve_UpperCaseGuid_Resolves`; `IdentityLegendFinalizerTests.Finalize_UpperCaseIdInPlan_LegendShowsIdAsWritten` | Unit |
| Non-GUID, partial GUIDs, resource IDs, embedded GUIDs unchanged | `GenericIdentityResolverTests.Resolve_NonEligibleValues_NotEligible` (parameterised: text, 35-char GUID, unhyphenated GUID, Azure resource ID, GUID in sentence, URL with GUID) | Unit |
| `--debug` reports new section counts | `PrincipalMapperDiagnosticsTests.Load_NewSections_RecordsCountPerSection`; `DiagnosticMarkdownFormatterTests.Format_NewSectionCounts_Listed` | Unit |
| snake_case hints | `EntraPathHintsTests.GetCategory_SnakeCasePaths_MatchGraphCounterparts` (parameterised); `IdentityResolutionRenderingTests.Render_AzureAdConditionalAccessPolicy_IncludedUsersAllAndAuthStrengthResolved` | Unit / Render |
| Random built-ins without hint | `GenericIdentityResolverTests.Resolve_GlobalAdministratorUnderRoleDefinitionId_ResolvesBuiltIn`; `…Resolve_RbacBuiltInRoleInArbitraryAttribute_Resolves`; `…Resolve_GraphAppPermissionInArbitraryAttribute_Resolves` | Unit |
| Plan resource without display identity shows address; own IDs raw | `PlanIdentityIndexTests.Load_ResourceWithoutDisplayIdentity_NamedByAddress`; `GenericIdentityResolverTests.Resolve_OwnObjectIdOfSameResourceType_ExcludesSelf`; `…Resolve_ServicePrincipalClientIdMatchingApplication_ResolvesApplication`; `…Resolve_PlanCandidatesDisagree_Ambiguous`; `…Resolve_PlanCandidatesAgree_Resolved` | Unit |
| Name only in table, compact element, indexed row, `Large values`; unresolved in full | `IdentityResolutionRenderingTests.Render_ResolvedInTableCell_NameOnly`; `…Render_CompactCollectionElements_NameOnly`; `…Render_IndexedRows_NameOnly`; `…Render_LargeCollectionLines_NameOnly`; `…Render_UnresolvedRandomGuid_ShownInFull` | Render |
| One collapsed legend after tables and `Large values`, before `Provider settings`, columns, order, N | `IdentityLegendFinalizerTests.Finalize_MarkersInOrder_LegendRowsInFirstAppearanceOrder`; `…Finalize_RepeatedIdentifier_ListedOnce`; `…Finalize_RowCount_MatchesSummaryN`; `IdentityResolutionRenderingTests.Render_MsGraphWithLargeValues_OrderTableLargeValuesLegendProviderSettings`; `…Render_SummaryLineValue_FirstLegendRow` | Unit / Render |
| Source labels | `IdentityLegendFinalizerTests.Finalize_AllSourceKinds_SourceColumnLabels` (mapping, `principals`, plan, built-in, path hint, keyword, ambiguous) | Unit |
| No legend when nothing resolved | `IdentityLegendFinalizerTests.Finalize_NoMarkers_NoLegendAndAnchorRemoved` | Unit |
| Same name, different IDs inline, both in legend | `IdentityLegendFinalizerTests.Finalize_TwoIdsSameName_BothGetIdSuffix`; `…Finalize_SameNameDifferentCase_TreatedAsCollision`; `…Finalize_CollisionBetweenSummaryLineAndTable_BothSuffixed`; `IdentityResolutionRenderingTests.Render_RemovedAndAddedJohnSmith_IdsInlineAndTwoLegendRows` | Unit / Render |
| Compact diff keeps one ➖ and one ➕ | `IdentityResolutionRenderingTests.Render_CollectionSwapsTwoSameNameGuids_OneRemovedOneAdded` | Render |
| Legend collapsed with `--details open`; Bitbucket | `IdentityLegendRenderingTests.Render_DetailsOpen_LegendStaysCollapsed`; `…Render_BitbucketTarget_LegendDegradesLikeProviderSettings` | Render |
| Markdown lint and platform rendering | `MarkdownLintIntegrationTests.Lint_IdentityResolutionSnapshots_GitHubAzureDevOpsBitbucket_Pass`; UAT | Integration / UAT |
| Existing resolutions name only with legend row | `PrincipalIdFormatterTests.TryFormat_Mapped_NameOnlyWithLegendRow`; `RoleDefinitionFormatterTests.TryFormat_BuiltIn_NameOnlyWithRoleGuidRow`; `AppRoleIdFormatterTests.TryFormat_Known_NameOnly`; `TenantIdFormatterTests.TryFormat_Mapped_NameOnly`; `ManagementGroupIdFormatterTests.TryFormat_Mapped_TextUnchangedWithLegendRow`; `MarkdownHelpersAzureScopeFormattingTests.FormatScope_MappedSubscriptionInTable_NameOnly`; `SemanticFormattingTests.Format_SubscriptionIdMapped_KeyIconNameOnly`; `AzdoFormatterTests.TryFormat_UserGroupProjectRepository_NameOnly` (parameterised); `AzureDevOpsDescriptorRowExtractorTests.ExtractRow_MappedDescriptor_NameOnly`; `BuildDefinitionFormattersTests.RepositoryTable_MappedRepository_NameOnly` | Unit |
| `rg_reader` table and 3-row legend | `ComprehensiveDemoTests.Render_RgReaderRoleAssignment_NameOnlyCellsAndThreeRowLegend` | Render |
| Names equal `main`'s | `ExistingResolutionParityTests.Render_ComprehensiveDemo_EveryLegendRowNameAndIdAppearInNoResolveGuidsOutput` | Render |
| Unresolvable values as on `main` | `ExistingResolutionParityTests.Render_UnmappedPrincipalAndSubscription_SameAsNoResolveGuids` | Render |
| Summary lines of existing types: names only, kind icon, IDs kept where no legend row lists them | `SummaryLineLegendTests`; `ExistingResolutionParityTests.Render_AllSnapshotPlans_SummaryLinesOnlyDropOrNameIdsTheLegendLists` | Render |
| Summary line and table cell agree: named, ambiguous, own, sensitive and unknown IDs; tenant root cells | `SummaryLineCellAgreementTests`; `EnrichedAzureScopeFormatterIdentityTests` | Render, unit |
| ABAC other GUIDs default on, off with flag | `ConditionReferenceResolverTests.Resolve_OtherGuidMappedUser_Resolved`; `…Resolve_OtherGuidWithResolutionDisabled_NotResolved`; `RoleAssignmentConditionSnapshotTests.Snapshot_OtherGuidsResolved_MatchesBaseline` | Unit / Snapshot |
| Seven msgraph kinds with and without trailing ID; none otherwise | `MsGraphObjectKindsTests.Resolve_SevenUrls_ReturnKind` (parameterised, with and without trailing ID and API version); `…Resolve_OtherUrl_NoKind` | Unit |
| Conditional Access state and transition | `MsGraphSummaryComposerTests.Compose_StateValues_OnReportOnlyOff`; `…Compose_StateChanged_ShowsTransition`; `…Compose_Delete_ShowsPriorState`; `…Compose_UnknownOrMaskedState_Omitted`; `…Compose_OtherStateValue_AsWritten` | Unit |
| Cross-tenant partner tenant name or full ID | `MsGraphSummaryComposerTests.Compose_CrossTenantMappedTenant_ShowsTenantName`; `…Compose_CrossTenantUnmappedTenant_ShowsFullId`; `…Compose_ResolutionDisabled_ShowsFullIdKeepsKindAndName` | Unit |
| Known-after-apply naming | `KnownAfterApplyIdentityLabelsTests.Format_ReferenceWithAttribute_NameAndAttributeOfAddress`; `…Format_ReferenceWithoutAttribute_NameAndAddress`; `…Format_ReferencedResourceWithoutIdentity_Unchanged`; `KnownAfterApplySnapshotTests.Snapshot_AllScenarios_MatchesBaseline` (regenerated) | Unit / Snapshot |
| `each.value` / local stays | `KnownAfterApplyIdentityLabelsTests.Format_EachValueOrLocalReference_Unchanged` | Unit |
| Drift values resolve including `members` example; display identity | `DriftIdentityRenderingTests.Render_CollectionDriftMembers_SamPatelNameOnly`; `…Render_ScalarDriftGuid_NameOnly`; `…Render_ClassifiedDriftEntry_ShowsDisplayIdentity` | Render |
| Drift legend inside entry; none without resolution | `DriftIdentityRenderingTests.Render_DriftEntryWithResolvedValue_LegendInsideEntry`; `…Render_DriftEntryWithoutResolvedValue_NoLegend` | Render |
| Unresolved file content, sorting, empty, byte-identical report | `UnresolvedGuidCollectorTests.Collect_RandomUnmappedAndHintedNonRandom_Collected`; `…Collect_AmbiguousAndOwnIds_Excluded`; `…Collect_MaskedValue_Excluded`; `…Collect_CollectionElement_ReportsCollectionPath`; `UnresolvedGuidReportTests.Serialize_SortedLowerCaseUniquePaths`; `…Serialize_Empty_WritesEmptyList`; `ProgramEntryTests.Run_WithUnresolvedGuids_ReportByteIdentical`; `…Run_WithNoResolveGuids_SameUnresolvedFile` | Unit / End-to-end |
| Unwritable path fails | `ProgramEntryTests.Run_UnwritableUnresolvedGuidsPath_NonZeroExitAndMessage`; `CliParserTests.Parse_UnresolvedGuidsWithoutValue_Throws` | End-to-end / Unit |
| Lookup script merges | `LookupUnresolvedGuidsScriptTests.Run_FoundObjects_AddedToSectionsWithoutOverwriting`; `…Run_MissingMappingFile_CreatesIt`; `…Run_NotFoundIds_Reported`; `…Run_RemainingIdsTriedAsClientIds_AddedToApplications` (runs `python3` with a stub `az` on `PATH`; skipped when `python3` is missing, like the Docker tests) | Integration |
| No network access | `ArchitectureBoundaryTests.MainAssembly_ShouldNotDependOn_NetworkClients` (no dependency on `System.Net.Http`, `System.Net.WebClient`, `System.Net.Sockets.Socket`, `System.Net.Sockets.TcpClient`) | Architecture |
| `--no-resolve-guids` equals `main` | `NoResolveGuidsBaselineTests.Render_ChangedSnapshotCases_MatchFrozenMainBaselines` (every snapshot case whose default output changes, rendered with the flag, compared with `TestData/Snapshots/no-resolve-guids/`); `CliParserTests.Parse_NoResolveGuids_SetsOption` | Snapshot / Unit |
| Masked mapped GUID | `IdentityResolutionRenderingTests.Render_MaskedMappedGuid_PlaceholderNoLegendRow`; `UnresolvedGuidCollectorTests.Collect_MaskedValue_Excluded`; `IdentityResolutionRenderingTests.Render_ShowSensitiveMappedGuid_Resolves`; `PlanIdentityIndexTests.Load_SensitiveDisplayIdentity_ContributesNoName` | Render / Unit |
| Special characters safe | `IdentityResolutionRenderingTests.Render_NameWithPipeBacktickAngleAmpersand_SafeInCellLegendSummaryDrift`; `MarkdownInvariantTests` cases extended with such names | Render / Invariant |
| Docs describe options, sections, precedence, hints, legend, summary, script | `IdentityDocumentationTests.ReadmeAndFeatures_DescribeOptionsSectionsAndScript` (checks headings and option names) and Code Reviewer | Docs |
| No abandoned option outside history | `IdentityDocumentationTests.Repository_NoResolveAllGuidsMentionOutsideWorkItems` (same pattern and exclusions as the specification's `git grep`) | Docs |
| Compact-collection statement updated | `IdentityDocumentationTests.Features_CompactCollections_NoAnnotationsBesideRawValues` | Docs |
| No old inline format in README and `features.md` | `IdentityDocumentationTests.ReadmeAndFeatures_OldInlineFormats_OnlyAllowedHits` (the specification's regex; allowlist: same-name exception, `--no-resolve-guids` description, `azdoGroups` keys) | Docs |

### Edge cases

- Marker in an inline character diff (Azure DevOps member update): `MarkdownHelpersFormatDiffTests.FormatDiff_SideContainsIdentityMarker_NoIntraValueHighlighting`.
- Marker counted in a length check: `MarkdownHelpersLargeValueTests.IsLargeValue_MarkerNearThreshold_MeasuredWithoutMarker`.
- HTML-encoded and JSON-escaped markers: `IdentityMarkersTests.Find_EncodedForms_Found`; leftover markers: `MarkdownWriterTests.Build_LeftoverIdentityMarkerAndAnchor_Stripped`.
- Renderer without anchor: `IdentityLegendFinalizerTests.Finalize_NoAnchor_LegendBeforeClosingDetails`.
- Same ID with two names in one resource (hint narrowing): `IdentityLegendFinalizerTests.Finalize_SameIdDifferentNames_TwoRows`.
- Tenant ID also root management group: `GenericIdentityResolverTests.Resolve_TenantAlsoManagementGroupUnderTenantId_ResolvesTenant`.
- Empty or whitespace value, `null`, `(known after apply)`: `GenericIdentityResolverTests.Resolve_EmptyOrPlaceholder_NotEligible`.
- Parent with merged members (azuread group): `IdentityResolutionRenderingTests.Render_GroupWithMergedMembers_MembersInParentLegend`.
- Components built without `IdentityServices`: `GenericIdentityValueFormatterTests.TryFormat_NoServices_LegacyBehaviour`.
- Memoization reset between plans: `GenericIdentityResolverTests.Resolve_AfterPlanReload_UsesNewPlanIndex`.
- Attribute completeness invariant still passes for all fixtures: existing `AttributeCompletenessInvariantTests` (no change expected).

## UAT Plan

The change touches rendering everywhere identities appear. The Developer creates
`docs/features/147-guid-display-name-resolution/uat-plan.json`, `uat-principals.json` and the
generated `uat-plan.md`; the UAT Tester runs it after code review on GitHub and Azure DevOps
(`scripts/uat-run.sh --platform both`), plus the comprehensive demo regression comment.

### Required `uat-plan.json` content

1. **Conditional Access policies (`msgraph_resource`, module `ca`)** from the sample plan:
   create `require_phish_resistant_admins` (15 role template IDs including the custom
   `directoryRoles` entry, `excludeUsers`, `excludeGroups`, authentication strength `…0004`,
   `state = enabled`); update `block_legacy_auth` adding a group to `excludeGroups` (collection
   diff); update `require_mfa_guests` changing state from report-only to on; create
   `require_compliant_admin_portals` with the four first-party apps in `includeApplications` and
   `MicrosoftAdminPortals` in `excludeApplications`, and `excludeLocations` set directly from
   `msgraph_resource.named_location[0].id` (known-after-apply naming).
2. **Named location** `msgraph_resource.named_location[0]` (kind 📍) with a long `ipRanges` list
   so the resource has `Large values`, to check the order `Large values`, legend, `Provider settings`.
3. **Cross-tenant partner** `msgraph_update_resource.cross_tenant_partner["fabrikam"]` with a mapped
   tenant, and a second partner with an unmapped tenant ID.
4. **`azuread_conditional_access_policy`** with `included_users = ["All"]`,
   `excluded_groups`, `included_roles`, `included_applications`, and
   `authentication_strength_policy_id = 00000000-0000-0000-0000-000000000004`.
5. **Edge cases in one policy body:** an ambiguous GUID (in `users` and `servicePrincipals`);
   two different users both named `John Smith` (one removed, one added); a user whose name contains
   `|`, a backtick, `<`, `>` and `&`; a masked attribute whose value is a mapped GUID; an
   unresolved random GUID.
6. **`azapi_resource`** whose body contains a mapped principal GUID and a built-in Azure RBAC role
   GUID in arbitrary properties.
7. **Drift:** `azuread_group.ca_exclusion` with the unmanaged member `40404040-…` (Sam Patel), and
   a scalar drift of a mapped GUID.
8. **Existing resolutions:** an `azurerm_role_assignment` like the demo's `rg_reader` (mapped
   subscription in scope, built-in role, mapped user), an `azurerm_key_vault` reference scope with
   a mapped subscription (`key_vault_id`), a resource with `tenant_id`, an
   `azuread_app_role_assignment` (`app_role_id`), and an `azuredevops_group_membership` plus an
   `azuredevops_build_definition` with a mapped repository.
9. **Summary lines of existing types** (UAT rework): the `azuread_app_role_assignment` of item 8, one
   whose target is named only by `resource_display_name`, an `azurerm_role_assignment` replaced
   between two users both named `John Smith`, an `azurerm_role_management_policy` scoped to a
   mapped subscription, an `azuread_directory_role_assignment` with a built-in Entra role and an
   `azuread_group_member`, both with a group that only the plan names, and a role assignment and a
   role management policy at the tenant root management group.
10. Mapping `uat-principals.json`: design-sample entries plus `directoryRoles`, `applications`,
   `namedLocations` (array shape for one section, object map for another), the ambiguous and
   same-name entries, the special-character name, subscriptions and an Azure DevOps group.

### Validation focus

- Legends collapsed on both platforms, nested correctly inside resource and drift `<details>`,
  and the table inside renders.
- Name-only cells; same-name values show IDs inline; the ambiguous GUID stays raw with two legend
  rows; the special-character name does not break any table, summary or legend.
- Summary lines: kind, name and state as separate code spans; `🧪 Report-only → 🟢 On`; tenant
  name for the mapped partner, full ID for the unmapped one.
- Summary lines of existing types (UAT decision on question 15): `azuread_app_role_assignment`
  shows `💻 Deployment Pipeline` → `🛡️ User.Read.All` → `🎯 Microsoft Graph` without IDs, and the
  legend lists the three IDs.
- `Large values` lines with names; legend after `Large values`; `Provider settings` last.
- Known-after-apply cell `` `📍 Corporate egress` (known after apply: id of `…`) ``.
- Azure DevOps inline diffs in member tables are intact (no broken spans).

### Test instructions for the UAT rework (summary lines)

Use these as `--instructions` for `uat-plan.md`, in addition to the validation focus. All
resources are in module `existing_azure`:

1. `azuread_app_role_assignment.graph_user_read`: the summary line reads `💻 Deployment Pipeline` →
   `🛡️ User.Read.All` → `🎯 Microsoft Graph`, without IDs and with 💻 (before: 👤), matching the
   `principal_object_id` cell. The three IDs are in the resource's `🆔 Identifiers (3)` legend.
2. `azuread_app_role_assignment.unmapped_target`: the name `Partner API` comes from the resource's
   own `resource_display_name`, so its ID `8c8c8c8c-…` stays on the summary line and has no legend
   row. `Deployment Pipeline` shows no ID.
3. `azurerm_role_assignment.same_name`: two users named `John Smith`. The summary line and both
   `principal_id` cells show the name with its ID, and the legend lists both.
4. `azurerm_role_management_policy.reader_activation`: the summary line names subscription
   `🔑 Production` without its ID, which is in the legend.
5. `azurerm_role_assignment.rg_reader` and `subscription_reader`: summary lines look as before.
   `subscription_reader` still lists three IDs that only its summary line uses.
6. `azuread_directory_role_assignment.operators_admin`: the summary line reads
   `👥 Platform Operators` → `🛡️ Global Administrator`, the same as the cells (before: two raw
   IDs). The legend names the sources `plan: …azuread_group.platform_operators` and `built-in`.
7. `azuread_group_member.operators_jane`: the summary line reads `👥 Platform Operators` →
   `👤 Jane Doe`. The mapping file does not contain the group; its name comes from the plan.
8. `azurerm_role_assignment.tenant_root_reader` and
   `azurerm_role_management_policy.tenant_root_activation`: the summary line and the `scope` cell
   show `🗂️ Tenant Fabrikam Ltd root` without the tenant ID, which is in the legend.
9. The comprehensive demo is the regression check: no summary line lost an ID that its legend
   does not list. `azurerm_subscription.demo` keeps its own ID.

## Ordered Tasks

- [x] **Task 0: Confirm prerequisite** (P0, deps: none). The issue #674 item-9 bug-fix work item is
  merged; rebase this branch on `origin/main` (`git-rebase-main` skill). Acceptance: msgraph
  summary lines on `main` show `displayName`; build and tests green.
- [x] **Task 1: Freeze `main` baselines** (P0, deps: 0). Before any output change, copy every
  snapshot file the feature will change (start with the 10 listed in the specification plus
  `known-after-apply-all-scenarios.md`) to `TestData/Snapshots/no-resolve-guids/`; add
  `NoResolveGuidsBaselineTests` (initially rendering with default options, which equals `main`).
  Acceptance: test passes; criterion "`--no-resolve-guids` equals `main`" has its guard.
- [x] **Task 2: CLI options and identity services shell** (P0, deps: 1). `--no-resolve-guids`,
  `--unresolved-guids <file>` in `CliParser`, `CliOptions`, `HelpTextProvider`; `IdentityServices`
  with `Enabled`; `CompositionRoot` creates it and passes the shared `ValueFormatterRegistry` to
  `ReportModelBuilderServices`; `IRenderContext.Identity`, `ValueFormatterRegistry.Identity`.
  Tests: `CliParserTests.*NoResolveGuids*`, `*UnresolvedGuids*`. Acceptance: no output change.
- [x] **Task 3: Mapping sections** (P0, deps: 2). `MappingSectionJsonConverter`, three new
  properties, per-section `Sections`, `HasNestedSections`, diagnostics counts. Tests: parser,
  diagnostics, `MappingFileIdentitySourceTests` (after Task 4's interface). Acceptance: existing
  mapping tests unchanged.
- [x] **Task 4: Resolver core** (P0, deps: 2). Records, `IIdentitySource`,
  `IIdentityPathHintProvider`, `IIdentityKeywordCatalog`, `GenericIdentityResolver` (rules 1 to 7)
  with in-memory test sources. Tests: `GenericIdentityResolverTests` (all rows above).
- [x] **Task 5: Entra platform data** (P0, deps: 3, 4). `EntraPathHints`, `EntraWellKnownIdentities`,
  catalog JSON files and source-generated context, `EntraBuiltInIdentitySource` with adapters for
  RBAC roles and Graph app permissions, `MappingFileIdentitySource`. Tests:
  `EntraPathHintsTests`, `EntraBuiltInIdentitySourceTests`, `MappingFileIdentitySourceTests`.
- [x] **Task 6: Plan index and kind providers** (P0, deps: 4). `PlanIdentityIndex` (Decision 3),
  `IIdentityKindProvider` capability and aggregation, `AzureAdIdentityKindProvider`,
  `MsGraphObjectKinds` and `MsGraphIdentityKindProvider`; `ReportModelBuilder.Build` loads the index
  first. Tests: `PlanIdentityIndexTests`, `MsGraphObjectKindsTests`, self-exclusion and Q12 cases.
- [x] **Task 7: Markers, presenter, finalizer** (P0, deps: 2). `IdentityMarkers`,
  `IdentityMarkerTable`, `IdentityPresenter`, `IdentityLegendFinalizer`, `IdentityLegendRenderer`,
  `MarkdownWriter.BeginResource` finalization, `BeginIdentityScope`, `Build` safety strip, marker
  rules in `DiffComputation` and length checks. Tests: `IdentityMarkersTests`,
  `IdentityLegendFinalizerTests`, `IdentityLegendRenderingTests`, writer and diff edge cases.
- [x] **Task 8: Generic resolution in tables** (P0, deps: 5, 6, 7). `GenericIdentityValueFormatter`
  registered last; ambiguity hook in the central helpers; compact collections, indexed rows,
  `Large values`, azapi body; legend anchor in `DefaultResourceRenderer`; `RenderTrailingSection`
  hook and msgraph `Provider settings` move; check that snapshot and end-to-end test helpers use
  production composition. Tests: `IdentityResolutionRenderingTests` (generic rows),
  `GenericIdentityValueFormatterTests`. Regenerate affected snapshots
  (`update-test-snapshots` skill) and review each diff.
- [x] **Task 9: Existing resolutions, Azure platform formatters** (P0, deps: 7). Tenant (attribute
  and fallback deferral), management group, app role, subscription semantic path,
  `EnrichedAzureScopeFormatter` table versus summary modes. Tests: formatter rows of the matrix.
- [x] **Task 10: Existing resolutions, AzureRM and AzureAD** (P0, deps: 9). `PrincipalIdFormatter`,
  `RoleDefinitionFormatter`, `RoleAssignmentViewModelFactory` table cells and summary markers,
  AzureAD registrations and summary factories (`azuread_group_member`,
  `azuread_app_role_assignment` keep their text plus markers; superseded by Task 22). Tests: formatter tests,
  `ComprehensiveDemoTests.Render_RgReaderRoleAssignment_NameOnlyCellsAndThreeRowLegend`.
- [x] **Task 11: Existing resolutions, Azure DevOps** (P0, deps: 9). `AzdoFormatterHelper`,
  four formatters, `IDisplayValueFormatter` paths, `AzureDevOpsDescriptorRowExtractor`,
  `BuildDefinitionFormatters` repository table, feature 163 F2 interplay. Tests: Azure DevOps rows,
  `AzureDevOpsSnapshotTests` regenerated.
- [x] **Task 12: Parity checks** (P0, deps: 8, 10, 11). `ExistingResolutionParityTests`;
  `NoResolveGuidsBaselineTests` now renders with `--no-resolve-guids` and must match the frozen
  baselines. Acceptance: all three criteria for existing resolutions green.
- [x] **Task 13: msgraph summary lines** (P1, deps: 6, 7). `MsGraphSummaryComposer` on top of the
  prerequisite fix. Tests: `MsGraphSummaryComposerTests`.
- [x] **Task 14: Known-after-apply naming** (P1, deps: 6). `KnownAfterApplyReference` on
  `AttributeChangeModel`, set by the three label producers; rendering in table helpers. Tests:
  `KnownAfterApplyIdentityLabelsTests`, regenerated `KnownAfterApplySnapshotTests`.
- [x] **Task 15: Drift** (P1, deps: 7, 8). Drift values, display identity, per-entry scope and
  legend. Tests: `DriftIdentityRenderingTests`, drift snapshots regenerated.
- [x] **Task 16: ABAC other GUIDs** (P1, deps: 5, 6). `ConditionReferenceResolver` uses the
  resolver; comment in `ConditionReferences.cs`. Tests: `ConditionReferenceResolverTests`,
  condition snapshot.
- [x] **Task 17: Unresolved GUIDs file** (P1, deps: 5, 6). `UnresolvedGuidCollector`,
  `UnresolvedGuidReport`, JSON context, `ProgramEntry` writing and error handling. Tests:
  collector, report, `ProgramEntryTests`.
- [x] **Task 18: Lookup script** (P2, deps: 17). `scripts/lookup-unresolved-guids.py` and
  `LookupUnresolvedGuidsScriptTests` with a stub `az`.
- [x] **Task 19: Safety and architecture tests** (P1, deps: 8 to 15). Special-character names,
  masked values, `MarkdownInvariantTests` extension, `ArchitectureBoundaryTests` network rule,
  markdown lint over new snapshots.
- [x] **Task 20: Documentation** (P1, deps: 13 to 18). README and `docs/features.md` (options,
  sections with export commands, sources and precedence, path hints, legend, summary additions,
  script; every old inline format updated; feature 148 and 159 statements),
  `docs/architecture.md` (components, ADR-014 in the decision table, set ADR-014 to Accepted),
  `IdentityDocumentationTests`. Do not touch `website/src/examples` (Web Designer, later).
- [x] **Task 21: Generated artifacts and UAT inputs** (P1, deps: 20). Regenerate `artifacts/`
  (`generate-demo-artifacts` skill) and `examples/comprehensive-demo/report.md`,
  `report-with-sensitive.md`; create `uat-plan.json`, `uat-principals.json`, `uat-plan.md` per the
  UAT Plan; run the full test suite after the final commit.
- [x] **Task 22: Summary lines name only** (UAT rework 2026-12-12, deps: 9 to 13). Summary markers
  behave like cell markers, principal icons follow the mapped kind, IDs without a legend row stay.
  Tests: `SummaryLineLegendTests`, `ExistingResolutionParityTests`, `IdentityLegendFinalizerTests`.
- [x] **Task 23: Summary lines follow their cells; tenant root cells name only** (UAT rework
  2026-12-12, deps: 22). `ValueFormatterRegistry.TryResolveName` returns the icon, name and marker
  that the cell's own formatter writes, and `SummaryLineIdentity` puts them on the line. Every model
  carries the run's `ValueFormatterRegistry`. Tests: `SummaryLineCellAgreementTests`,
  `EnrichedAzureScopeFormatterIdentityTests`.

Reverse map: sources and activation criteria → Tasks 3 to 6, 8; rendering → 7, 8, 19; existing
resolutions → 9 to 12, 16; summary lines → 13, 22, 23; known-after-apply and drift → 14, 15; unresolved file
and script → 17, 18, 19; opt-out and safety → 1, 2, 12, 19; documentation → 20; UAT → 21.
