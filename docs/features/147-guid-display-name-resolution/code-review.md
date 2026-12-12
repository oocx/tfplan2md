# Code Review: 147-guid-display-name-resolution

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-12

## Summary

Reviewed Feature 147 (Identity Resolution for Generic Resources) on branch feature/147-guid-display-name-resolution after Developer round 3 rework (commits 98ee6673..44182d2c). All five Major findings, all five Minor findings, and the Suggestion from the previous review have been resolved cleanly with red-green proving tests, refreshed demo/example/UAT artifacts at cca181a, and complete build/format/coverage/test evidence in work-protocol.md. No Blockers or Majors remain; the change is ready to proceed to UAT and release.

## Verification Results

Developer recorded in docs/features/147-guid-display-name-resolution/work-protocol.md (Developer round 3):

- At cca181a0 (final src/ and docs change): Release solution build 0 warnings, 0 errors; dotnet format --verify-no-changes exit 0; CI coverage run (excluding Docker category) 2654 passed; CoverageEnforcer line coverage 92.03% (threshold 84.48%) and branch coverage 85.52% (threshold 72.80%), thresholds met.
- At 4bd74ae9 (artifact regeneration, no src/ changes since cca181a0): full Release test suite 2674 total, 2674 succeeded, 0 failed, 0 skipped; Docker tests: ran, 20 passed (includes MarkdownLintIntegrationTests).
- Both specification acceptance git greps and artifact commit freshness (cca181a across all 24 generated artifacts, 7 example reports, and uat-plan.md) were verified directly during this read-only review pass.
- Because this review ran in a read-only pass, dotnet build/test/format, CoverageEnforcer, and markdownlint were not executed directly. CI belongs to the Release Manager and is not reviewed here.

## Specification Compliance

All specification.md acceptance criteria are mapped to implementation and proving tests:

- Activation & sources (random v4 GUIDs anywhere, non-random well-known IDs and CA keywords under camelCase/snake_case path hints, mapping > plan > built-in precedence, all GUID-keyed sections including directoryRoles/applications/namedLocations, roles kept RBAC, case-insensitive GUID matching with last-entry-wins and case-sensitive AzDO descriptors, ambiguity handling, non-GUID rejection, --debug section counts, plan address fallback, own-ID self-exclusion): Implemented in GenericIdentityResolver.cs, PlanIdentityIndex.cs, MappingSectionJsonConverter.cs, MappingSectionBuilder.cs, MappingFileIdentitySource.cs, EntraPathHints.cs, EntraWellKnownIdentities.cs, EntraBuiltInIdentitySource.cs, EntraIdentityCatalogs.cs, AzureMappingFileParser.cs. Proved by GenericIdentityResolverTests, EntraPathHintsTests, EntraBuiltInIdentitySourceTests, MappingFileIdentitySourceTests, PrincipalMappingIdentitySectionsTests, PlanIdentityIndexTests, PrincipalMapperDiagnosticsTests, DiagnosticContextTests, IdentityResolutionRenderingTests.
- Rendering (name-only cells across tables/collections/Large values, collapsed 🆔 Identifiers (N) legend after tables/Large values and before Provider settings, source labels, no legend when nothing resolved, same-name different-IDs inline suffix, raw-value collection diff equality, --details open collapsed legend, Bitbucket degradation, markdownlint): Implemented in IdentityServices.cs, IdentityMarkers.cs, IdentityMarkerTable.cs, IdentityLegendFinalizer.cs, DefaultResourceRenderer.cs, MsGraphResourceRenderer.cs, MarkdownWriter.cs, MarkdownWriter.IdentityScopes.cs. Proved by IdentityMarkersTests, IdentityLegendFinalizerTests, IdentityLegendRenderingTests, IdentityResolutionRenderingTests, MarkdownHelpersFormatDiffTests, MarkdownHelpersLargeValueTests, AzureDevOpsSnapshotTests, MarkdownLintIntegrationTests.
- Existing resolutions aligned to R3 (principals, roles, app roles, tenants, subscriptions, management groups, readable scopes, azurerm_role_assignment table, Azure DevOps entities & build definition repositories, unchanged summary lines with legend rows, ABAC other GUIDs default on / off with --no-resolve-guids): Implemented in PrincipalIdFormatter.cs, RoleDefinitionFormatter.cs, AppRoleIdFormatter.cs, TenantIdFormatter.cs, SubscriptionIdFormatter.cs, ManagementGroupIdFormatter.cs, EnrichedAzureScopeFormatter(.Identity).cs, MarkdownHelpers.Azure.cs, RoleAssignmentViewModelFactory.cs, PimEligibleRoleAssignmentFactory.cs, RoleManagementPolicyFactory.cs, AzureAdSummaryBuilder*.cs, AzureSummaryMarkers.cs, AzdoFormatterHelper.cs, BuildDefinitionFormatters.cs, ConditionReferenceResolver.cs. Proved by ExistingResolutionConversionTests, ExistingResolutionParityTests, EnrichedAzureScopeFormatterIdentityTests, SummaryLineLegendTests, ComprehensiveDemoTests, ConditionReferenceResolverTests, RoleAssignmentConditionSnapshotTests.
- msgraph summary lines (7 kinds with/without trailing ID for msgraph_resource and msgraph_update_resource, CA policy state/transitions including delete and forget, cross-tenant partner tenant name/full ID): Implemented in MsGraphObjectKinds.cs, MsGraphSummaryComposer.cs, MsGraphResourceViewModelFactory.cs, ResourceSummaryHtmlBuilder.cs. Proved by MsGraphObjectKindsTests, MsGraphSummaryComposerTests.
- Known-after-apply & drift (per-attribute static resource reference naming with multi-property fallback, each.value/local unchanged, drift value resolution, per-resource drift display identity, newline-safe drift summaries, per-entry drift legend): Implemented in KnownAfterApplyIdentityLabels.cs, IdentityServices.cs, DriftIdentityFormatter.cs, DriftSectionRenderer.cs, ClassifiedDriftRenderer.cs, CollectionDriftRenderer.cs. Proved by KnownAfterApplyIdentityLabelsTests, DriftIdentityRenderingTests.
- Unresolved GUIDs & lookup script (--unresolved-guids sorted/deduplicated JSON, empty list written, byte-identical report, unwritable path exits non-zero, scripts/lookup-unresolved-guids.py batches getByIds + appId lookup, skips non-GUIDs, refuses flat mapping files, offline architecture rule): Implemented in CliParser.cs, ProgramEntry.UnresolvedGuids.cs, UnresolvedGuidCollector.cs, UnresolvedGuidReport.cs, scripts/lookup-unresolved-guids.py. Proved by CliParserTests, ProgramEntryTests, UnresolvedGuidCollectorTests, LookupUnresolvedGuidsScriptTests, ArchitectureBoundaryTests.MainAssembly_ShouldNotDependOn_NetworkClients.
- Opt-out & safety (--no-resolve-guids matches frozen pre-147 baselines, masked values and masked plan display identities/IDs never resolved/logged/collected, special characters |/`/\</>/& safe in cells/scopes/legends/summaries/drift): Implemented in IdentityServices.cs, GenericIdentityValueFormatter.cs, CodeFormatting.cs (FormatNameCodeTable), IdentityLegendFinalizer.cs, PlanIdentityIndex.cs, EnrichedAzureScopeFormatter.Identity.cs, MarkdownHelpers.Azure.cs. Proved by NoResolveGuidsBaselineTests, IdentityResolutionRenderingTests, EnrichedAzureScopeFormatterIdentityTests, PlanIdentityIndexTests, MarkdownInvariantTests.
- Documentation (README.md, docs/features.md, docs/architecture.md, docs/adr-014-identity-resolution-and-legend-markers.md, docs/report-style-guide.md, docs/testing-strategy.md, both acceptance greps): Implemented and proved by IdentityDocumentationTests and verified directly via git grep.

## What I Tried To Break

Actively probed all rework fixes and core paths:

1. MappingSectionBuilder.cs: verified GuidOrDescriptorComparer satisfies reflexivity, symmetry, transitivity, and hash-code consistency; verified ToDictionary uses last-entry-wins indexing and AzDO descriptor sections preserve case sensitivity while matching GUIDs case-insensitively; verified PrincipalMappingIdentitySectionsTests covers all 6 GUID sections/shapes plus azdoUsers/azdoGroups case-sensitive descriptors.
2. KnownAfterApplyIdentityLabels.cs & IdentityServices.cs: verified ConfigurationReferences keys on (Address, top-level attribute) and MostSpecificReference requires all property candidates to form a single prefix chain via IsProperty, falling back to resource-only reference when an expression references multiple distinct properties (e.g. inside msgraph body); verified KnownAfterApplyIdentityLabelsTests covers multi-attribute, nested-property, and multi-property-expression scenarios.
3. Artifact & UAT freshness: verified via git grep across artifacts/, examples/, and docs/features/147-guid-display-name-resolution/uat-plan.md that all 24 generated demo artifacts, all 7 example reports, and uat-plan.md embed commit cca181a, strictly after the latest src/ commit c0d594f6.
4. Recorded evidence in work-protocol.md (Developer round 3): verified exact figures for Release build (0 warnings, 0 errors), dotnet format --verify-no-changes (exit 0), CoverageEnforcer (line 92.03% vs 84.48%, branch 85.52% vs 72.80%), full Release test suite (2674/2674 passed), and Docker tests (20/20 passed).
5. Proving tests for previously missing criteria: verified IdentityLegendRenderingTests.Render_DetailsOpen_LegendStaysCollapsed, IdentityLegendRenderingTests.Render_BitbucketTarget_LegendDegradesLikeProviderSettings, and PlanIdentityIndexTests sensitive display identity / sensitive identifier / sensitive prior-state tests.
6. Escaping & rendering safety: verified EnrichedAzureScopeFormatter, MarkdownHelpers.Azure.cs, CodeFormatting.FormatNameCodeTable, and EscapeHtmlForCode escape |, `, \<, >, &, and markdown chars safely; verified DriftIdentityFormatter uses DriftSectionRenderer.FormatDriftCode for CR/LF newline normalization; verified FormatDiff and IsLargeValue marker guard tests.
7. MsGraph edge cases: verified MsGraphIdentityKindProvider handles both msgraph_resource and msgraph_update_resource, and MsGraphSummaryComposer handles both delete and forget actions using prior state.
8. scripts/lookup-unresolved-guids.py: verified strict GUID fullmatch filtering before Graph URL interpolation and flat-format mapping file refusal before write, with unit tests in LookupUnresolvedGuidsScriptTests.
9. Repo guardrails & documentation greps: verified CHANGELOG.md untouched, no premature release-notes.md edits, no unrelated .agents/ or workflow scripts bundled, all snapshot commits include SNAPSHOT_UPDATE_OK with justifications, commit types obey the version-bump guardrail, and both specification documentation git grep checks pass (0 hits for resolve[-_ ]?all[-_ ]?guids outside work-item history; only the 4 allowlisted hits in README.md and docs/features.md).
10. File line counts: verified EnrichedAzureScopeFormatter.cs was split to 260 lines (+ 114-line partial), MarkdownWriter.cs to 341 (+ 74-line partial), and ProgramEntry.cs to 303 (+ 40-line partial).

## Issues Found

### Minors

- **Obsolete visible open question remains in state.json** — `docs/features/147-guid-display-name-resolution/state.json:181`
  state.json lines 181-187 still contains the visible open question raised in round 1 about deviation (a) ("Existing resource summary lines add no legend markers"), which round 2 resolved. Recorded as non-blocking because workflow tooling does not provide an edit/remove command for open_questions and AGENTS.md forbids hand-editing state.json; the workflow driver/Maintainer can dismiss it at the next gate.

### Suggestions

- **Case-sensitive Azure DevOps descriptors in legend deduplication** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Identity/IdentityLegendFinalizer.cs:40`
  IdentityLegendFinalizer.Finalize deduplicates legend rows and detects same-name collisions using row.Id.ToLowerInvariant(). As noted in work-protocol.md, two case-sensitive Azure DevOps base64 descriptors differing only by case that also share the same display name and source would collapse into one legend row. Using a GUID-or-descriptor key normalizer (matching MappingSectionBuilder.GuidOrDescriptorComparer) would eliminate that corner case.

## Decision

`VERDICT: APPROVED`
