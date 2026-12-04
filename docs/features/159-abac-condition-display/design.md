# Design: Readable Azure ABAC Role Assignment Conditions

Specification: [specification.md](specification.md). Requirement IDs (S, P, R, D, W, C) refer
to it. The Maintainer approved the specification as written, together with nine known gaps
(G1–G9 below) that the Requirements Engineer found in mock-ups. Section
[Resolved specification gaps](#resolved-specification-gaps) records how this design closes
each one.

## Architecture & Trade-offs

### Overview

```text
azurerm_role_assignment                 azapi_resource (3 Microsoft.Authorization types)
  condition / condition_version           body.properties.condition / conditionVersion
  (+ before/after_sensitive, after_unknown)
        │                                         │
        ▼                                         ▼
RoleAssignmentConditionInput (Providers/AzureRM)  AzApiRoleAssignmentConditionInput (Providers/AzApi)
        └──────────────► ConditionInput ◄─────────┘          (Platforms/Azure/RoleAssignmentConditions)
                              │
                              ▼
ConditionParser ──► ConditionExpression (AST) or parse failure
                              │
                              ▼
DelegationConditionRecognizer ──► DelegationCondition? (null = not recognised, D3)
                              │
        ┌─────────────────────┼──────────────────────┬────────────────────────┐
        ▼                     ▼                      ▼                        ▼
ConditionWarnings      ConditionChangeList   ConditionReferenceResolver   (verdict, version text)
(W2a–d, W3, W5)        (C1–C4)               (R1–R7, P4)
        └─────────────────────┴──────────┬───────────┴────────────────────────┘
                                         ▼
                     ConditionSectionBuilder ──► ConditionSectionModel? (null = no section)
                                         │
                                         ▼
                     ConditionSectionRenderer ──► markdown (MarkdownWriter)
```

The condition section is built **at render time** inside the two provider renderers that
already read raw plan JSON (`RoleAssignmentRenderer`, `AzApiResourceRenderer`). Both renderers
write their own `<details>` tag, so each builds the section model first and opens the resource
when the model has warnings (W6).

The architecture choice is **not contested** (`arch_contested = false`). Each decision below
has one clearly better option; the rejected options are recorded with the reason.

### 1. Where the logic lives

| Option | Verdict |
|---|---|
| **A. Parser, recogniser, warnings, change list, resolution and section renderer in `Platforms/Azure/RoleAssignmentConditions/`; attribute extraction in each provider** | **Chosen** |
| B. Everything in `Providers/AzureRM/`, with AzApi calling into AzureRM | Rejected: a provider depending on another provider couples two modules that are registered independently |
| C. Copy the logic into both providers | Rejected: two implementations of one thing (AGENTS.md coding rules) |
| D. Precompute a section model in `ReportModelBuilder` and store it on `ResourceChangeModel` | Rejected: `ResourceChangeModel` is core `MarkdownGeneration`; an Azure-specific property there breaks the provider isolation rule. A generic "extra sections" hook would be speculative abstraction for one feature |

`Platforms/Azure` is the documented home for Azure platform logic shared across providers
(role resolver, principal mapper, scope parser), and Platforms may depend on
`MarkdownGeneration` (MarkdownWriter, MarkdownHelpers, IRenderContext). The ABAC grammar is
Azure platform knowledge, not Terraform provider knowledge: no Terraform attribute name
(`condition`, `condition_version`, `body`, `properties.condition`) and no resource type name
appears under `Platforms/`. Those stay in `Providers/AzureRM/` and `Providers/AzApi/`, which
satisfies the provider-isolation hard stop. Nothing is added to `MarkdownGeneration/`.

### 2. How conditions are recognised

| Option | Verdict |
|---|---|
| Regular expressions per portal template | Rejected: cannot meet D2 (redundant parentheses, clause and comparison order, `&&`/`\|\|`/`!`, keyword case) without becoming a hand-written parser, and a regex that half-matches is exactly the "guess" D3 forbids |
| **Tokenizer + recursive-descent parser to an AST, then a structural matcher over the AST** | **Chosen**: whitespace, line breaks and parentheses disappear in the AST (D2); every rule of D1 is a check on a node; anything unknown fails the match (D3) |

#### 2.1 Grammar (`ConditionTokenizer`, `ConditionParser`)

Taken from Microsoft's *conditions format* page (verified 2026-12-04):

```text
expression := or
or         := and   ( ("OR"  | "||") and   )*
and        := unary ( ("AND" | "&&") unary )*
unary      := ("NOT" | "!") unary | primary
primary    := "(" expression ")" | function | exists | comparison
function   := Identifier "{" valueList "}"          // ActionMatches, SubOperationMatches
exists     := "Exists" attributeRef
comparison := operand Operator operand
operand    := attributeRef | value | "{" valueList "}"
attributeRef := "@"? Source "[" <text up to the matching "]"> "]"
Operator   := Identifier ( ":" Identifier )?        // e.g. ForAnyOfAnyValues:GuidEquals
value      := "'" <text> "'" | BareToken            // GUID, number, true/false
```

- Keywords (`AND`, `OR`, `NOT`, `Exists`, function names, sources, operator names) are matched
  case-insensitively (D2). Attribute keys (`Microsoft.Authorization/roleAssignments:RoleDefinitionId`)
  are compared case-insensitively by the recogniser.
- An attribute key may contain `<$key_case_sensitive$>`; the bracket scan ends at the first `]`.
- An unterminated string, an unbalanced parenthesis, an unknown character or trailing tokens
  make the parse fail. A failed parse is never an error (spec Error behaviour): the condition
  is `not summarised` and no GUID has a known context.
- **Ambiguity guard:** Microsoft states that mixing `AND` and `OR` at one level without
  parentheses is ambiguous. The parser marks such a level (`IsAmbiguous`), and the recogniser
  rejects any condition containing one (D3, never guess). Resolution (R1, R2) still uses its
  comparisons, because a comparison's meaning does not depend on precedence.
- The AST nodes are immutable records: `AndExpression`, `OrExpression` (operands flattened, so
  `(a AND (b AND c))` is one node with three operands), `NotExpression`, `FunctionExpression`,
  `ExistsExpression`, `ComparisonExpression(Left, Operator, Right)`, `AttributeReference(Source, Key)`,
  `ConditionValue(Text, IsQuoted)`, `ValueSet(IReadOnlyList<ConditionValue>)`.

#### 2.2 Recogniser (`DelegationConditionRecognizer`)

Returns `DelegationCondition(DelegationClause? Write, DelegationClause? Delete)` or `null`.

1. Root is one clause, or an `AndExpression` with exactly two operands that are clauses.
   A third operand, or anything else at the root, fails.
2. A clause is an `OrExpression` with exactly two operands: one is `NotExpression` of
   `FunctionExpression("ActionMatches", [single value])`, the other the constraints. The
   operands may appear in either order (commutative, so no guess).
3. The action value must equal `Microsoft.Authorization/roleAssignments/write` or `…/delete`
   (case-insensitive; wildcards such as `…/*` fail). No action twice.
4. Constraints are one `ComparisonExpression` or an `AndExpression` of them. Each has an
   `AttributeReference` on the left, a value or `ValueSet` on the right, an attribute key of
   `Microsoft.Authorization/roleAssignments:RoleDefinitionId`, `:PrincipalId` or
   `:PrincipalType`, each key at most once per clause.
5. Write clause: every source is `Request`. Delete clause: every source is `Resource`.
6. Operator is one of the four inclusion or four exclusion operators listed in D1
   (case-insensitive). Anything else fails.

`DelegationClause(ConstraintSet? Roles, ConstraintSet? PrincipalTypes, ConstraintSet? Principals)`,
where `null` means "any". `ConstraintSet(bool IsExclusion, IReadOnlyList<string> Values)` keeps
the values in source order (D5) and defines **semantic equality** as same mode plus same set,
compared case-insensitively. `DelegationCondition` equality builds on it and drives C4.

All eight condition expressions on Microsoft's delegation examples page (fetched 2026-12-04)
fit these rules, including example 7 (write only) and example 8 (`ForAnyOfAllValues:GuidNotEquals`).

### 3. Privileged roles (W3) — interpretation and data

tfplan2md ships role **names** only (`AzureRoleDefinitions.json`), not permissions. I queried
the current built-in catalog (`az role definition list`, 995 built-in roles, 2026-12-04) for
roles whose permissions grant `Microsoft.Authorization/roleAssignments/write` (directly or by
wildcard, not removed by `NotActions`). Result:

- **26 roles** grant it. **23 of them grant it only under a role-definition condition** that
  Azure attaches to the built-in role itself (for example *Key Vault Data Access
  Administrator*, *Azure Stack HCI Administrator*, *Foundry Owner*); 19 of those 23 are not
  even in tfplan2md's name catalog.
- Exactly **3 roles grant it without a condition**: Owner (`*`), User Access Administrator
  (`Microsoft.Authorization/*`) and Role Based Access Control Administrator.

| Option | Verdict |
|---|---|
| **A. Privileged = built-in role whose permissions grant `roleAssignments/write` without a role-definition condition. Today: the three named roles. Shipped as a constant set of three GUIDs in `PrivilegedAzureRoles.cs`, whose XML comment records the rule and the `az` query that re-derives it** | **Chosen** |
| B. Privileged = any built-in role that grants it, with or without a condition (26 roles), shipped as generated data | Rejected: Microsoft's own recommended condition "allow all except Owner, UAA and RBAC Admin" (example 8) would raise 23 High warnings, 19 of them naming roles by bare GUID because tfplan2md cannot name them; the 23 roles can only assign the roles their built-in condition allows |
| C. Generated data file plus generator script for option A | Rejected for now: three GUIDs that change rarely do not justify a data pipeline; the derivation is documented and covered by a test |

Option A follows W3's wording for the three named roles and resolves gap G3 (no warnings for
example 8). Whether "permissions allow" includes condition-restricted permissions is a reading
of the specification, so it is recorded as an open question with this assumption; it does
not block.

### 4. Section content and markup

Exact markup (resolves G1, G2, G6, G7, G8; see the gap table):

```markdown
**Condition (ABAC v2.0):** role assignment delegation

- ⚠️ **High:** `Assign roles` allows the privileged role 🛡️ Owner. The delegate can grant this role and escalate privileges.
- ⚠️ **Medium:** `Remove roles` is not restricted by this condition. Any role assignment at this scope may be removed.

Changes:

- Assign roles — allowed roles: added 🛡️ Storage Queue Data Reader; removed 🛡️ Storage Blob Data Contributor
- Remove roles — allowed principal types: 💻 ServicePrincipal → 👥 Group, 💻 ServicePrincipal

Before the change:

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Remove roles (`roleAssignments/delete`) | not restricted by this condition | | |
| Any other action | not restricted by this condition | | |

<details>
<summary>Raw condition</summary>

(FormatLargeValue output: code fence for one value; diff for two values)

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `2a2b9908-6ea1-4ae2-8e65-a410df84e7d1` | 🛡️ Storage Blob Data Reader |
| `cccccccc-dddd-eeee-3333-444444444444` | not resolved |

</details>
```

Only the parts that apply are written, in this order: heading line, warnings, `Changes:` +
change list, table label + summary table, raw view.

**Heading line (P2, P5, C1).** `**Condition (<version>):** <verdict>` — bold label, plain
verdict. This keeps the line out of MD036 (the paragraph is not entirely emphasis) and matches
the existing `**Type:** …` line of azapi resources. A `####` heading was rejected: MD024 is
`siblings_only`, and two resources with the same verdict under one module heading would be
duplicate sibling headings.

- Version text: `ABAC v<version>` from the sides that have a non-empty condition; both sides
  with different versions → `ABAC v1.0 → v2.0`. No known version (null, absent, unknown) →
  the parentheses are left out: `**Condition:** …`.
- Verdicts. Create, delete, forget: `role assignment delegation` or `not summarised`. Update and
  replace: `added`, `removed`, `changed`, `unchanged (reformatted)` (C4), `unchanged` (P8 with
  `--show-unchanged-values`, or a version-only change — see below). Masked: `(sensitive)`.
  Unknown: `(known after apply)`.

**Warnings (W1).** A bulleted list, one item per warning, so markdown never merges them (G2).
Item: `- <icon> **<Severity>:** <text>`. Icons follow the code-analysis mapping: High ⚠️,
Medium ⚠️, Low ℹ️. Order: severity (High, Medium, Low), then W5, W2a, W2b, W2d, W2c, then
value order. Texts:

| Id | Severity | Text (as emitted; backticks are code spans) |
|---|---|---|
| W5 | High | The condition is removed. After this change, the role assignment is not constrained by a condition. |
| W2a | High | `Assign roles` is not restricted by this condition. Any role may be assigned to any principal. |
| W2b | Medium | `Remove roles` is not restricted by this condition. Any role assignment at this scope may be removed. |
| W2d | High | `Assign roles` allows the privileged role &lt;role&gt;. The delegate can grant this role and escalate privileges. One warning per privileged role (W3). |
| W2c | Low | `Assign roles` and `Remove roles` allow different &lt;dimension&gt;: `Assign roles` allows &lt;cell&gt;; `Remove roles` allows &lt;cell&gt;. One warning per differing dimension (roles, principal types, principals), so at most three (G8). |

W2d is evaluated only when a write clause exists (W2a already covers an unrestricted write).
A write clause with roles `any` allows all three privileged roles; an exclusion allows every
privileged role it does not list (W3). Custom roles never match.

**Change list (C2, G8).** Shown only when both sides are recognised and semantically differ.
`Changes:` paragraph, then one bullet per changed (action, dimension), action order write then
delete, dimension order roles, principal types, principals:

- Same mode on both sides (inclusion/inclusion or exclusion/exclusion):
  `<Action> — <allowed|excluded> <dimension>: added <values>; removed <values>` (only the
  non-empty halves). `excluded` is used for exclusion lists, so "added" always means added to
  the list as labelled.
- Mode change or `any` on one side: `<Action> — allowed <dimension>: <old cell> → <new cell>`,
  using the same cell text as the summary table (`any`, `all except …`, list). This covers the
  inclusion/exclusion switch of C2.
- Clause appears or disappears: `<Action>: now restricted` / `<Action>: no longer restricted`.

**Summary table (D4, D5, C3).** Columns and cells as D4. Cells: values joined with a comma and a space;
exclusion prefixed with `all except` and a space; `null` → `any`. Action without a clause and `Any other
action`: `not restricted by this condition` in the *Allowed roles* cell, other cells empty.
Role values: resolved name with `🛡️` (R1); principals: resolved name with the principal icon
from the mapping type (R2); principal types: canonical type with its icon, matched
case-insensitively (`💻 ServicePrincipal`; unknown types plain). Unresolved values in a code
span. Every cell is escaped with `MarkdownHelpers.EscapeMarkdownTableCell`.
Label above the table: none for create, delete, and for updates where both sides are
recognised (the table then shows the state after the change, C2 and C4); `Before the change:`
or `After the change:` when only that side is recognised (C3, including removal and addition).

**Raw view (P3, P4).** A nested `<details>` with summary `Raw condition`, a blank line, then
`MarkdownHelpers.FormatLargeValue(before, after, format)` with the render target's large-value
format, exactly as large attributes use it today. Single value → plain code fence; two values
→ `inline-diff` HTML (azuredevops) or `simple-diff` fence (github). Bitbucket degrades
`<details>` through `BitbucketMarkdownPostProcessor` as today. `FormatLargeValue` tries JSON
and XML pretty-printing first; an ABAC condition can be neither (it starts with `(`, `!`, `@`
or a keyword), so the text stays character for character, and a test pins that.
The Referenced IDs table follows the code block when the condition contains at least one GUID
and is left out otherwise (G7).

### 5. ID resolution (`ConditionReferenceResolver`, R1–R7)

- GUIDs are collected from both sides with a GUID regex, distinct case-insensitively, in order
  of first appearance (before side first).
- Context comes from the AST: a GUID that is a right-hand value of a comparison on
  `…roleAssignments:RoleDefinitionId` (any source) is a role; on `…:PrincipalId`, a principal.
  Role context wins if a GUID appears in both. This works for recognised and unrecognised
  conditions alike (case 12 of the mock-ups). If the parse failed, no GUID has a context.
- Roles: `IRoleDefinitionResolver.GetRoleDefinition(guid, null, resourceAddress)` — built-in
  catalog plus mapping-file custom roles; failures are recorded for `--debug` (R7). A role is
  resolved when the returned name differs from the GUID.
- Principals: `IPrincipalMapper.GetName(guid, null, resourceAddress)` and
  `TryGetPrincipalType` for the icon; failures recorded for `--debug` (R7). Lookups are
  case-insensitive in both (R6).
- Each distinct GUID is resolved once per resource, so the debug list gets one entry per GUID
  and resource (the diagnostic sink does not de-duplicate).
- Any other GUID (R4): `not resolved`. **`--resolve-all-guids` does not exist yet:** feature
  147 is specified on its own branch but not implemented. This feature therefore implements
  the default half of R4 only; when 147 lands it extends the resolver. Recorded as an open
  question.

### 6. Section builder (`ConditionSectionBuilder`)

Input: `ConditionInput(ConditionSide Before, ConditionSide After, string Action, string ResourceAddress)`
with `ConditionSide(string? Text, string? Version, bool IsSensitive, bool IsUnknown)`, plus
`IRenderContext` (ShowSensitive, ShowUnchangedValues, RenderTarget) and the two resolvers.
Output: `ConditionSectionModel?`, `null` when no section is shown. Rules:

| Case | Result |
|---|---|
| Text null/empty/whitespace on both sides, not unknown, not sensitive (P6) | no section |
| Either side sensitive and not `--show-sensitive` (P7) | heading `(sensitive)`; nothing else; no warnings |
| After side unknown (P7) | heading `(known after apply)`; nothing else; no warnings |
| Update/replace, identical text and version (P8) | no section unless `--show-unchanged-values`; then verdict `unchanged`, summary table if recognised, raw view of the single value, no warnings |
| Update/replace, identical text, version changed (G6 edge) | section shown, heading `ABAC v1.0 → v2.0`, verdict `unchanged`, no warnings |
| Update/replace, text added / removed / changed | verdict `added`/`removed`/`changed`/`unchanged (reformatted)`; warnings W2 on the after side and W5; C2/C3 content |
| Create | verdict from recognition; W2 warnings |
| Delete, forget (C5) | verdict from recognition; summary table; no warnings, no change list |

Warnings are raised whenever the text changed, including reformat-only updates, as W2 states
(G5: the specification keeps this; the Maintainer accepted re-raising).
`ConditionSectionModel.HasWarnings` drives W6.

### 7. Provider integration

**AzureRM** (`Providers/AzureRM/`):

- `Models/RoleAssignmentConditionInput.cs` (new): reads `condition`, `condition_version` from
  `BeforeJson`/`AfterJson`, sensitivity from `BeforeSensitive`/`AfterSensitive`, unknown from
  `AfterUnknown`; returns `ConditionInput`.
- `RoleAssignmentViewModelFactory`: when the condition section applies (text non-empty on
  either side, or sensitive, or unknown), leave out the `condition` and `condition_version`
  rows. Otherwise unchanged (P5: a version without a condition stays in the table).
- `RoleAssignmentRenderer`: build the section model first; open `<details open` in auto mode
  when `HasWarnings` (W6); render description, notes, attribute table **only when it has rows**
  (G4), then the section, then close. Fall back to `DefaultResourceRenderer` only when there
  are no rows **and** no section; today an update that changes only the condition would fall
  back and show the condition as a table row, breaking P1.
- `AzureRoleAssignmentAttributes`: add `Condition` and `ConditionVersion` constants.

**AzApi** (`Providers/AzApi/`):

- `Helpers/AzApiRoleAssignmentConditionInput.cs` (new): matches `AzApiMetadata.Type` before
  `@` case-insensitively against the three S2 types; reads `body.properties.condition` and
  `.conditionVersion` from before/after bodies (object or JSON string, via
  `AzApiBodyFlattener.ToDictionary`), sensitivity from the sensitive bodies
  (`AzApiSensitivityHelper`), unknown from `AfterUnknown.body`.
- `AzApiBodyRenderPlanner.BuildCreateDeletePlan` / `BuildUpdatePlan`: new optional
  `IReadOnlySet<string>? excludedPaths` (flattened full paths `properties.condition`,
  `properties.conditionVersion`), applied before planning, so the condition is in no table,
  group or large-value block (P1). Passed only when the section applies.
- `AzApiResourceRenderer`: build the section, open details with `HasWarnings`, render the
  section after the body and before output values. When the filtered update plan has no
  changes and the section is shown, the `#### Body Changes` block is skipped entirely instead
  of printing "No body changes detected" (G4 for azapi).
- `AzApiModule` takes `IPrincipalMapper` and `IRoleDefinitionResolver` (run-scoped, so R7
  debug recording works) and passes them to `AzApiResourceRenderer`; `CompositionRoot`
  supplies them. `azapi_update_resource` is out of scope and unchanged.

### 8. Files

New under `src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/` (namespace
`Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions`, all `internal`, each under 300
lines): `ConditionSyntax.cs` (AST records), `ConditionTokenizer.cs`, `ConditionParser.cs`,
`DelegationCondition.cs` (model + semantic equality), `DelegationConditionRecognizer.cs`,
`PrivilegedAzureRoles.cs`, `ConditionWarnings.cs`, `ConditionChangeList.cs`,
`ConditionReferenceResolver.cs`, `ConditionInput.cs`, `ConditionSectionModel.cs`,
`ConditionSectionBuilder.cs`, `ConditionSectionRenderer.cs`.

### Resolved specification gaps

| Gap | Resolution |
|---|---|
| G1 bold-only heading fails MD036 | `**Condition (ABAC v2.0):** verdict` — bold label, plain verdict (§4) |
| G2 consecutive warning lines merge | Bulleted list; change list separated by a `Changes:` paragraph so the two lists never merge (§4) |
| G3 W3 needs permission data; would warn on Microsoft's "all except" example | Privileged = unconditional `roleAssignments/write` = Owner, UAA, RBAC Admin, derived from the live catalog; example 8 raises nothing (§3). Open question recorded |
| G4 attribute table left empty | Attribute table omitted when it has no rows; azapi `Body Changes` block skipped when only the condition changed; fallback to the default renderer fixed (§7) |
| G5 reformat-only updates | Summary table shown (state after, no label); warnings re-raised on any text change as W2 states (§4, §6) |
| G6 version when condition is removed | Version from the sides that have a condition: removal shows the before version; arrow only when both sides have one and they differ; version-only change shows `unchanged` with the arrow (§4, §6) |
| G7 unmatched conditions; no GUIDs | Unmatched conditions follow D3 (IDs only in the raw view, as specified; idea 5 is the follow-up). No GUIDs → no Referenced IDs table (§4) |
| G8 C2 wording; W2c count | One wording scheme for all three dimensions; W2c one warning per differing dimension (§4) |
| G9a azapi `roleDefinitionId` not resolved in the body table | Existing behaviour, out of scope; candidate follow-up |
| G9b GitHub large-value diff | **Verified:** `BuildSimpleDiff` writes every before line with `-` then every after line with `+`, so on GitHub the raw view of a changed condition is a whole-block replace, not a line diff (mock-up case 10 is wrong for GitHub; Azure DevOps inline diff is a real diff). P3 requires the existing format, so it is kept; the change list (C2) carries the semantic diff. Candidate follow-up |

### Consequences and risks

- **Intended snapshot change:** `role-assignments.md` (`update_assignment` adds the
  unrecognised condition `request.clientip != '10.0.0.0/24'`): the `condition` row becomes a
  section `**Condition:** added` with the raw view. Committed with `SNAPSHOT_UPDATE_OK`.
- **Bug #695 remains for other large attributes** of `azurerm_role_assignment`
  (`RoleAssignmentRenderer` still never writes `LargeAttributes`); the condition was the
  confirmed case and is now rendered. The audit stays with #695.
- `RoleAssignmentRenderer` opens details for code-analysis findings but does not render the
  findings table (existing behaviour, unrelated, not changed).
- The built-in role name catalog is stale (473 of 995 built-in roles). R1 uses it as is.
- `PrivilegedAzureRoles` must be re-derived when Microsoft adds a role with unconditional
  `roleAssignments/write`; the XML comment holds the query.

## Test Plan

All tests are TUnit in `src/tests/Oocx.TfPlan2Md.TUnit/`. Unit tests for the platform code go
in `Platforms/Azure/RoleAssignmentConditions/`, renderer tests in `Providers/AzureRM/` and
`Providers/AzApi/`, snapshots in `MarkdownGeneration/RoleAssignmentConditionSnapshotTests.cs`.
Condition fixtures are C# string constants in one shared `ConditionFixtures.cs` (the eight
Microsoft examples copied verbatim from the examples page, plus variants); plans for snapshot
and lint tests go in `TestData/`.

### Coverage matrix

| Success criterion | Test(s) | Type |
|---|---|---|
| #695 plan: section with the first example's table; condition nowhere else | `Render_Issue695Plan_ShowsDelegationSummaryTable`; `Render_Issue695Plan_ConditionAndVersionNotInAttributeTable`; `Render_Issue695Plan_ConditionTextOnlyInsideRawView`; snapshot `role-assignment-condition-issue-695.md` | render, snapshot |
| Eight Microsoft examples recognised and summarised correctly | `Recognize_MicrosoftExample1ConstrainRoles_WriteAndDeleteWithTwoRoles` … `Recognize_MicrosoftExample8AllExceptPrivileged_ExclusionOnBothActions` (eight tests, one per example, asserting every ConstraintSet) | unit |
| D2 variations keep the same summary | `Recognize_WhitespaceAndLineBreaksRemoved_SameResult`; `_RedundantParentheses_SameResult`; `_ClauseOrderSwapped_SameResult`; `_ComparisonOrderSwapped_SameResult`; `_OrOperandsSwapped_SameResult`; `_LowercaseKeywordsAndAttributes_SameResult`; `_SymbolicOperators_SameResult`; `_NotWithoutParentheses_SameResult` | unit |
| D1 violations → `not summarised`, raw text, no delegation warnings | `Recognize_OrBetweenConstraints_ReturnsNull`; `_UnknownAttribute_ReturnsNull`; `_UnknownOperator_ReturnsNull`; `_ThirdClause_ReturnsNull`; `_SameActionTwice_ReturnsNull`; `_ResourceSourceInWriteClause_ReturnsNull`; `_RequestSourceInDeleteClause_ReturnsNull`; `_AttributeTwiceInClause_ReturnsNull`; `_WildcardAction_ReturnsNull`; `_StorageDataPlaneCondition_ReturnsNull`; `_ClientIpCondition_ReturnsNull`; `_MixedAndOrWithoutParentheses_ReturnsNull`; `Parse_UnbalancedParentheses_Fails`; `Parse_UnterminatedString_Fails`; `Render_UnrecognisedCondition_NotSummarisedWithRawViewAndNoWarnings` | unit, render |
| Built-in role GUIDs resolve without mapping; custom roles and principals with mapping; unresolved unchanged and in `--debug` | `Resolve_BuiltInRoleGuid_ReturnsRoleNameWithIcon`; `Resolve_CustomRoleGuidWithMapping_ReturnsMappedName`; `Resolve_PrincipalGuidWithMapping_ReturnsNameWithTypeIcon`; `Resolve_UppercaseGuid_MatchesCaseInsensitively`; `Resolve_UnknownRoleGuid_NotResolvedAndRecordedForDebug`; `Resolve_UnknownPrincipalGuid_NotResolvedAndRecordedForDebug`; `Resolve_SameGuidTwice_RecordedOnce`; `Render_UnresolvedPrincipal_ShownAsCodeSpanGuid`; end-to-end `Debug_ConditionWithUnresolvedGuids_ListsThemWithResourceAddress` | unit, render, e2e |
| Other GUIDs only with `--resolve-all-guids` (R4) | `Resolve_GuidWithoutRoleOrPrincipalContext_NotResolved` (option not yet available, see open question) | unit |
| Raw view has the exact text and every GUID | `Render_RawView_ContainsConditionTextCharacterForCharacter`; `Render_RawView_ReferencedIdsListEveryGuidOnBothSides`; `Render_ConditionWithoutGuids_NoReferencedIdsTable`; `Render_MalformedConditionWithGuids_GuidsListedNotResolved` | render |
| W2a, W2b, W2c, W2d (inclusion and exclusion), W5 with severities; none on delete or a correct template | `Warnings_DeleteClauseOnly_RaisesW2aHigh`; `_WriteClauseOnly_RaisesW2bMedium`; `_DifferentRoles_RaisesOneW2cLow`; `_DifferentRolesAndPrincipalTypes_RaisesTwoW2c`; `_InclusionWithOwnerAndUaa_RaisesW2dPerRole`; `_ExclusionOfOwnerOnly_RaisesW2dForUaaAndRbacAdmin`; `_ExclusionOfAllThreePrivileged_RaisesNoW2d`; `_WriteClauseWithAnyRoles_RaisesW2dForAllThree`; `_CustomRoleGuid_NeverPrivileged`; `_ContributorAllowed_NotPrivileged`; `_ConstrainRolesAndPrincipalTypesTemplate_RaisesNothing`; `Build_Delete_RaisesNoWarnings`; `Build_UnchangedText_RaisesNoWarnings`; `Render_Warnings_BulletListOrderedBySeverityWithIconsAndLabels` | unit, render |
| W5 also for unrecognised conditions | `Build_UpdateRemovesUnrecognisedCondition_RaisesW5`; `_UpdateEmptiesCondition_RaisesW5`; `_UpdateWhitespaceOnlyCondition_RaisesW5` | unit |
| Warnings outside code analysis (W4) | `Render_ConditionWarnings_CodeAnalysisSummaryUnchanged`; `Render_ConditionWarnings_NotAffectedByCodeAnalysisMinimumLevel`; e2e `FailOnStaticCodeAnalysisErrors_ConditionWarningsOnly_ExitCodeZero` | render, e2e |
| `--details auto` expands with warnings (W6) | `Render_AutoMode_ConditionWithWarnings_DetailsOpen`; `Render_AutoMode_ConditionWithoutWarnings_DetailsClosed`; `Render_ClosedMode_ConditionWithWarnings_DetailsClosed`; same pair for azapi | render |
| C2: added/removed roles, principal types, restricted/unrestricted, inclusion/exclusion switch | `ChangeList_RoleAddedOnBothActions_ListsAddedPerAction`; `_RoleRemoved_ListsRemoved`; `_PrincipalTypesChanged_ListsAddedAndRemoved`; `_ClauseAdded_NowRestricted`; `_ClauseRemoved_NoLongerRestricted`; `_InclusionToExclusion_ShowsOldAndNewCells`; `_AnyToList_ShowsOldAndNewCells`; `_ExclusionListGrows_UsesExcludedLabel`; `Render_Update_ChangeListThenTableAfterThenRawDiff` | unit, render |
| C4: reformat or reorder only → `unchanged (reformatted)`, no change list | `Build_ReformattedOnly_VerdictUnchangedReformatted`; `Build_ReorderedValuesOnly_VerdictUnchangedReformatted`; `Render_ReformattedOnly_NoChangeListTableShown` | unit, render |
| azapi: same section for the three types; not in the body table | `Render_AzApiRoleAssignment_SectionMatchesAzureRm`; `_AzApiRoleEligibilityScheduleRequest_…`; `_AzApiRoleAssignmentScheduleRequest_…`; `Render_AzApiBody_ConditionAndVersionNotInBodyTable`; `Render_AzApiOtherType_PropertiesConditionStaysInBody`; `Render_AzApiStringBody_ConditionExtracted`; `Render_AzApiUpdateOnlyConditionChanged_NoEmptyBodyChangesBlock`; `Render_AzApiTypeCaseInsensitiveWithApiVersion_Matched` | render |
| Sensitive masked; known after apply; neither summarised or warned | `Build_SensitiveCondition_HeadingOnlyNoWarnings`; `Build_SensitiveConditionWithShowSensitive_FullSection`; `Build_UnknownCondition_HeadingKnownAfterApplyNoWarnings`; `Render_AzApiSensitiveBodyCondition_Masked` | unit, render |
| markdownlint for azuredevops, github, bitbucket | `Lint_RoleAssignmentConditions_AzureDevOps_PassesAllRules`; `_GitHub_…`; `_Bitbucket_…` (plan `TestData/role-assignment-conditions-plan.json`); existing `Lint_AllTestPlans_PassAllRules` picks the plans up | lint |
| No condition → unchanged rendering | `Render_RoleAssignmentWithoutCondition_OutputUnchanged`; `Render_NullConditionWithVersion_VersionStaysInTable` (P5); all other existing snapshots byte-identical | render, snapshot |
| `docs/features.md` updated | Code review checklist | review |

Further coverage for rules without their own criterion:

| Rule | Test(s) |
|---|---|
| P2/P5 heading and version text | `Heading_CreateWithVersion_BoldLabelPlainVerdict`; `Heading_VersionChanged_ShowsArrow`; `Heading_ConditionRemoved_ShowsBeforeVersionOnly`; `Heading_NoVersion_OmitsParentheses`; `Build_VersionOnlyChange_SectionShownVerdictUnchanged` |
| P6 | `Build_NullOnBothSides_NoSection`; `Build_EmptyOnBothSides_NoSection` |
| P8 | `Build_UpdateIdenticalCondition_NoSectionByDefault`; `Build_UpdateIdenticalConditionShowUnchanged_VerdictUnchanged` |
| C3, C5 | `Render_OnlyBeforeRecognised_TableLabelledBefore`; `Render_OnlyAfterRecognised_TableLabelledAfter`; `Render_NeitherRecognised_NoTable`; `Render_DeleteRecognised_TableWithoutChangeListOrWarnings` |
| D4/D5 cells | `Render_Table_ValuesInSourceOrder`; `Render_Table_ExclusionPrefixedAllExcept`; `Render_Table_UnconstrainedColumnShowsAny`; `Render_Table_ActionWithoutClauseNotRestricted`; `Render_Table_PrincipalTypeCaseInsensitiveIcon`; `Render_Table_MappedNameWithPipeEscaped` |
| G4 | `Render_UpdateOnlyConditionChanged_AttributeTableOmitted`; `Render_UpdateOnlyConditionChanged_DoesNotFallBackToDefaultRenderer` |
| Raw view per target | `Render_RawDiff_AzureDevOpsUsesInlineDiff`; `Render_RawDiff_GitHubUsesSimpleDiffFence`; `Render_RawView_AngleBracketsAndBracesEscapedInInlineDiff` |
| Architecture | existing `ArchitectureBoundaryTests`; no `azurerm`/`azapi`/`condition_version` identifiers under `Platforms/Azure/RoleAssignmentConditions/` (review) |

### Snapshots (new)

`role-assignment-condition-issue-695.md` (the #695 plan, default target) and
`role-assignment-conditions.md`, `role-assignment-conditions-github.md`,
`role-assignment-conditions-bitbucket.md` (one plan with: recognised create, write-only with
Owner, exclusion, semantic update, reformat-only update, removal, unrecognised storage
condition, delete, azapi PIM eligibility, mapping file for principals).

### Edge cases to include in fixtures

- `!ActionMatches{…}` and `NOT ActionMatches{…}` without parentheses; triple-nested parentheses.
- Lowercase `and`/`or`/`not`, `@request[...]`, `forAnyOfAnyValues:guidequals`.
- Uppercase and mixed-case GUIDs; quoted GUIDs `{'…'}`; a single value without braces.
- CRLF line endings; a condition ending in a newline (as in #695).
- `StringEqualsIgnoreCase {'serviceprincipal'}` (lowercase type) and an unknown type `'ForeignGroup'`.
- A GUID in both a role and a principal comparison.
- A storage condition containing `<$key_case_sensitive$>`, `|` and `*` inside quoted strings.
- A mapping-file principal name containing `|`, `*` and a backtick.
- A condition that is only whitespace on the after side of an update.

## UAT Plan

UAT is required: the feature adds new output to every render target.

The Developer builds `uat-plan.json` with the resources below plus a principal mapping file
(`uat-principals.json`) that names the service principal, the groups Marketing and Sales and
one custom role, and renders `uat-plan.md` with `--principal-mapping uat-principals.json`.
Both are passed to `scripts/uat-run.sh` with `--platform both`.

### Required resources in `uat-plan.json`

| # | Resource | Action | Content | Validation focus |
|---|---|---|---|---|
| 1 | `azurerm_role_assignment.constrained_rbac_admin` | create | The #695 condition (roles + principal types, write and delete) | Heading line renders bold label + verdict; table with 🛡️ and 💻; empty cells in "Any other action"; no `condition`/`condition_version` rows; nested raw `<details>` opens and shows the multi-line code block; Referenced IDs table |
| 2 | `azurerm_role_assignment.backup_delegation` | create | Example 3 (roles + principals), one principal GUID not in the mapping | 👥 names; unresolved GUID as code span and `not resolved` |
| 3 | `azurerm_role_assignment.escalation` | create | Write-only clause allowing Owner and User Access Administrator | Two High warnings and one Medium (W2b) as separate bullets; resource expanded by default; "not restricted" row for Remove roles |
| 4 | `azurerm_role_assignment.all_except_privileged` | create | Example 8 (exclusion of Owner, RBAC Admin, UAA) | `all except …` cells; no warnings; resource collapsed |
| 5 | `azurerm_role_assignment.different_constraints` | create | Write and delete with different role lists | One Low ℹ️ warning |
| 6 | `azurerm_role_assignment.storage_delegation` | update | Adds one role and one principal type on both clauses; description also changes | `changed` verdict; `Changes:` list; table after; raw diff: inline diff colours in Azure DevOps, whole-block `-`/`+` fence on GitHub |
| 7 | `azurerm_role_assignment.reformatted` | update | Same meaning rewritten on one line with `&&`/`\|\|`, clauses swapped | `unchanged (reformatted)`; no change list; attribute table omitted (only the condition changed) |
| 8 | `azurerm_role_assignment.condition_removed` | update | Condition and version removed | `**Condition (ABAC v2.0):** removed`; W5 High; `Before the change:` table |
| 9 | `azurerm_role_assignment.storage_tags` | create | Storage data-plane condition with `<$key_case_sensitive$>` | `not summarised`; angle brackets and braces intact in the code block on both platforms; no Referenced IDs table |
| 10 | `azurerm_role_assignment.retired` | delete | Example 1 condition | Table shown; no warnings, no change list |
| 11 | `azapi_resource.pim_rbac_admin` | create | `roleEligibilityScheduleRequests@2022-04-01-preview` with example 6 | Section after the body table; no `condition`/`conditionVersion` rows in the body |
| 12 | `azapi_resource.rbac_admin_update` | update | `roleAssignments@2022-04-01`, only the condition changes | No empty `Body Changes` block; section with change list |
| 13 | `azurerm_role_assignment.plain_reader` | create | No condition | Renders exactly as before |

### Platform checks (GitHub and Azure DevOps)

- The bold label and plain verdict render on one line; warning and change bullets render as
  separate list items with the severity icon.
- Emoji and empty cells in the summary table render without broken columns.
- The nested "Raw condition" `<details>` inside the resource `<details>` expands and collapses
  independently; the code block keeps line breaks and indentation.
- Resources with warnings (3, 5, 8) are expanded on load; the others are collapsed.

Bitbucket is covered by snapshot and lint tests, not by UAT.

## Ordered Tasks

Each task leaves the build green and its tests passing. Test names refer to the matrices above.

- [x] **Task 1: Tokenizer, parser and AST** (P1, deps: none)
  `ConditionSyntax.cs`, `ConditionTokenizer.cs`, `ConditionParser.cs` (§2.1).
  Tests: `ConditionParserTests` (`Parse_*`, including ambiguity flag, failure cases, the eight
  Microsoft examples parse). Covers D2 groundwork, error behaviour.

- [x] **Task 2: Delegation recogniser and model** (P1, deps: 1)
  `DelegationCondition.cs` (ConstraintSet semantic equality), `DelegationConditionRecognizer.cs`
  (§2.2). Tests: all `Recognize_*`. Covers D1, D2, D3, D5.

- [x] **Task 3: Privileged roles and warnings** (P1, deps: 2)
  `PrivilegedAzureRoles.cs` (three GUIDs, derivation in the XML comment), `ConditionWarnings.cs`
  (W2a–d, W3, W5; texts and order from §4). Tests: all `Warnings_*`. Covers W2, W3.

- [x] **Task 4: Change list and verdicts** (P1, deps: 2)
  `ConditionChangeList.cs` (C2 wording from §4). Tests: all `ChangeList_*`. Covers C2, C4.

- [x] **Task 5: Reference resolution** (P1, deps: 1)
  `ConditionReferenceResolver.cs` (§5). Tests: all `Resolve_*`. Covers R1–R7, P4.

- [x] **Task 6: Section builder** (P1, deps: 3, 4, 5)
  `ConditionInput.cs`, `ConditionSectionModel.cs`, `ConditionSectionBuilder.cs` (§6).
  Tests: all `Build_*` and `Heading_*`. Covers P2, P5–P8, C1, C3, C5, W2 trigger rules, W5.

- [x] **Task 7: Section renderer** (P1, deps: 6)
  `ConditionSectionRenderer.cs` (§4 markup, escaping, raw view via `FormatLargeValue`).
  Tests: `Render_Warnings_*`, `Render_Table_*`, `Render_RawView_*`, `Render_RawDiff_*`,
  `Render_ConditionWithoutGuids_*`. Covers P2–P4, W1, D4, D5.

- [x] **Task 8: AzureRM integration** (P1, deps: 7)
  `RoleAssignmentConditionInput.cs`, factory row exclusion, renderer placement, empty-table
  omission, fallback fix, W6 (§7). Update `role-assignments.md` snapshot with
  `SNAPSHOT_UPDATE_OK`. Tests: `Render_Issue695Plan_*`, `Render_UpdateOnlyConditionChanged_*`,
  `Render_AutoMode_*`, `Render_NullConditionWithVersion_*`,
  `Render_RoleAssignmentWithoutCondition_*`, sensitive/unknown render tests. Covers S1, P1, P5,
  P7, W6.

- [x] **Task 9: AzApi integration** (P1, deps: 7)
  `AzApiRoleAssignmentConditionInput.cs`, planner `excludedPaths`, renderer placement and
  empty `Body Changes` suppression, W6, `AzApiModule` and `CompositionRoot` wiring (§7).
  Tests: all `Render_AzApi*`. Covers S2, S3, P1 (body), W6.

- [ ] **Task 10: Snapshots, lint and end-to-end** (P1, deps: 8, 9)
  Plans `TestData/issue-695-condition-plan.json`, `TestData/role-assignment-conditions-plan.json`
  and a principal mapping fixture; the four snapshots; three lint tests; e2e tests for
  `--debug` (R7) and `--fail-on-static-code-analysis-errors` (W4); W4 render tests.
  Covers the markdownlint, W4 and R7 criteria.

- [ ] **Task 11: Documentation** (P2, deps: 8, 9)
  `docs/features.md`: condition section, recognised pattern, warnings with severities,
  privileged-role rule, change list, raw view, R4 limitation. `docs/architecture.md`: add
  `RoleAssignmentConditions` to the Platforms component. Covers the documentation criterion.

- [ ] **Task 12: UAT artifacts** (P2, deps: 10)
  `uat-plan.json`, `uat-principals.json`, `uat-plan.md` per the UAT Plan. Do not run UAT.
