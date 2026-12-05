# ADR-013: Custom Renderer Composition and Attribute Completeness Contract

## Status

Accepted (feature 163, [design](features/163-complete-attribute-rendering/design.md))

## Context

`tfplan2md` routes Terraform resource changes through three stages:

1. Attribute flattening, classification (`IsLarge`, `IsSensitive`, known-after-apply, compact collections, name-matched lists), and filtering in `ResourceChangeStage` / `AttributeFilteringStage`.
2. Semantic formatting and icons via `ValueFormatterRegistry` and `IconProviderRegistry`.
3. Markdown emission via `DefaultResourceRenderer` or a resource-specific `IResourceRenderer` / parent-child `IChildRowExtractor`.

During the Scriban-to-C# migration (feature 107) and subsequent provider enhancements, several custom renderers (`RoleAssignmentRenderer`, `NsgRenderer`, `NsgMergedSecurityRulesRenderer`, `FirewallNetworkRuleRenderer`, `FirewallAppRuleRenderer`, `VariableGroupRenderer`, `BuildDefinitionRenderer`, `AzApiResourceRenderer`, `AzApiUpdateResourceRenderer`, `AzApiOutputValuesRenderer`) re-implemented `<details>` blocks and attribute/child emission independently instead of composing with `DefaultResourceRenderer`. Parent-child extractors (`AzureRmNetworkSecurityRuleRowExtractor`, `AzureRmSubnetRowExtractor`, `AzureRmRouteRowExtractor`, `AzureRmDnsRecordRowExtractor`, `AzureAdGroupMemberRowExtractor`, `AzureDevOpsDescriptorRowExtractor`) also extracted fixed columns from raw JSON while `ReportModelBuilder.ParentChildMerging` removed the source attribute or child resource from `ReportModel`.

This opt-in extraction caused recurring defects:

- Silent attribute drops: `RoleAssignmentRenderer` built `viewModel.LargeAttributes` and never rendered it; `NsgRenderer` dropped resource-level attributes (`location`, `name`, `resource_group_name`, `tags`); `AzApiResourceRenderer` dropped top-level attributes such as `response_export_values`; `FirewallNetworkRuleRenderer`, `VariableGroupRenderer`, and `BuildDefinitionRenderer` dropped unmapped top-level attributes, `Large values`, `TagsBadges`, findings, inline annotations, and `Actions`; child extractors dropped uncolumned properties or replaced lists with count placeholders (`"✳️ N items"`) or 50-character truncations.
- Threshold-induced formatter bypasses: length checks (`IsLarge`) or large-value renderers (`FormatLargeValue`, `FormatLargeCollection`, `AzApiBodyRenderer`) skipped `ValueFormatterRegistry` and `IconProviderRegistry`.

Because future work (such as `msgraph` readability improvements and migrating firewall rule collections onto the parent-child model) will continue adding and refactoring resource-specific renderers, the codebase needs a cross-cutting architectural contract that enforces completeness across `MarkdownGeneration`, all `Providers/*` modules, and test verification.

## Options Considered

### Option A: Compose Custom Renderers on `DefaultResourceRenderer` via Opt-Out Path Exclusion and Invariant Enforcement (Selected)

Extend `DefaultResourceRenderer` in `MarkdownGeneration.Rendering` with provider-neutral customization hooks (`ResolveSummary`, `ShouldOpenDetails`, `RenderPreTableSection`, context-aware `ExcludePath`, `RenderAdditionalSection`, `SuppressNoChangesMessage`), building on the pattern introduced for `FirewallPolicyRuleCollectionGroupRenderer` (feature 158) and `MsGraphResourceRenderer` (feature 146). Custom renderers declare which paths their layout consumes or intentionally suppresses via `ExcludePath`; all remaining attributes automatically flow through `DefaultResourceRenderer`'s attribute table, `Large values`, `TagsBadges`, findings, inline annotations, child groups, and `Actions`. Back this structural rule with an automated TUnit completeness invariant across test plan fixtures.

- **Pro:** Single source of truth for standard chrome, large-value formatting, tags, findings, inline relevant-attribute callouts, and `Actions` — future core features reach custom renderers automatically.
- **Pro:** Shifts renderers from opt-in (whitelist attributes or drop everything else) to opt-out (render everything except explicitly consumed or documented-suppressed paths).
- **Pro:** Preserves `ArchitectureBoundaryTests` strictly (`MarkdownGeneration` receives delegates/predicates only and never references `Providers.*`).
- **Con:** Existing custom renderers that previously suppressed top-level attributes implicitly (such as `NsgRenderer` or `AzApiResourceRenderer`) now surface those attributes unless explicitly allowlisted, requiring intentional snapshot updates.

### Option B: Post-Render Decorator Wrapper in `ReportRenderer`

Leave each custom `IResourceRenderer` self-contained and wrap renderer dispatch in `ReportRenderer` to inspect `change.AttributeChanges` and append a separate `"Other Attributes"` / `"Large values"` block before `</details>`.

- **Pro:** Minimal edits inside existing provider renderer classes.
- **Con:** Fragile string/writer coordination around `</details>`, splits attributes across disconnected tables on one card, and leaves `TagsBadges`, `CodeAnalysisFindings`, inline annotations, and `Actions` missing in renderers that re-implemented `<details>`. Rejected.

### Option C: Keep Standalone Renderers and Manually Invoke Shared Helpers

Keep each custom renderer independent and duplicate fallback calls (`RenderLargeAttributes`, `WriteTagsBadgesSection`, findings, actions, extra-property loops) across every renderer class.

- **Pro:** Avoids changing existing renderer signatures.
- **Con:** Violates DRY and guarantees recurrence of silent drops whenever a new core section (like feature 122 `Actions` or feature 158 `NamedElements`) is added to `DefaultResourceRenderer`. Rejected.

## Decision

Adopt **Option A**:

1. **Opt-out completeness via `DefaultResourceRenderer` composition:** All custom `IResourceRenderer` implementations compose with `DefaultResourceRenderer` using provider-neutral hooks. An attribute path is omitted from the standard small/large table only when `ExcludePath` confirms a custom section rendered it or a documented suppression rule applies.
2. **Symmetric extractor accountability:** Parent-child `IChildRowExtractor` implementations and collection row builders must either render all non-null non-reference child properties cleanly (no arbitrary count caps or length truncation) or surface overflow/uncolumned attributes rather than discarding them when `ReportModelBuilder.ParentChildMerging` removes the underlying source attribute or child resource.
3. **Formatters apply before and inside large displays:** Both scalar large-value classification (`ResourceChangeStage.IsLargeUnresolvedValue` and provider factories) and large-value/large-collection emission (`FormatLargeValue` / `FormatLargeCollection` / `AzApiBodyRenderer`) consult `ValueFormatterRegistry` and `IconProviderRegistry` regardless of raw string length.
4. **Automated invariant gate:** A TUnit completeness invariant test (`AttributeCompletenessInvariantTests`) walks all plan fixtures in `TestData/`, verifies every known non-null non-sensitive leaf appears inside that resource's own `<details>` card (or its parent's `<details>` block for merged child resources) unless matched by one of the 9 explicit enumerated `SuppressionRule` entries (`UnchangedOnUpdateOrReplace`, `UnchangedNoOpParentOrChild`, `NullOrEmpty`, `SensitiveMasked`, `ImplicitProviderSecretField`, `UnknownAfterApplyOverride`, `AzureIdCaseOnlyDiff`, `ParentChildForeignKeyLink`, `ClassicFirewallAppFqdnTruncation`), and fails CI if any existing or future renderer drops data silently (even if the same value appears on another resource).

## Consequences

- `MarkdownGeneration` remains provider-agnostic (`ArchitectureBoundaryTests` continues to pass without new exemptions).
- Adding a new attribute to any custom-rendered Terraform resource or adding a new core resource card section automatically preserves complete output without per-renderer boilerplate.
- Snapshots for custom-rendered resources that previously dropped valid attributes (e.g., top-level attributes on `azurerm_network_security_group`, `azurerm_firewall_*_rule_collection`, `azapi_resource`, `azuredevops_variable_group`, `azuredevops_build_definition`) require one-time intentional regeneration (`SNAPSHOT_UPDATE_OK`).
- Future features that collapse or omit attributes intentionally (such as `#674` collapsed `msgraph` provider settings) must declare an explicit documented suppression rule in both the specification and the completeness invariant allowlist.
