# Testing Strategy

## Overview

The tfplan2md project uses a comprehensive testing strategy with **TUnit v1.9.26** as the test framework. All tests are located in the `Oocx.TfPlan2Md.TUnit` project.

> **Note**: Legacy MSTest and xUnit test projects were removed as TUnit provides superior performance and reliability. All snapshot files were intentionally removed along with the legacy test projects as they are maintained only in the TUnit test project.

## Test Infrastructure

- **Test Framework**: TUnit 1.9.26 (async-first with real-time progress reporting)
- **Test Location**: `src/tests/Oocx.TfPlan2Md.TUnit/`
- **Test Execution**: `dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/` or use `scripts/test-with-timeout.sh`

`src/global.json` pins the exact .NET SDK (`rollForward: disable`). PR Validation,
the post-merge Coverage Data workflow and the non-musl release binary builds install
that SDK with `actions/setup-dotnet` (`global-json-file`) and fail unless
`dotnet --version` equals the pinned version both at the repository root, where
restore, build and publish run, and in `src/`. The Docker build and the musl release
builds use the same SDK image digest, pinned in `src/Dockerfile` and again in the musl
build step of `.github/workflows/release.yml`. The pin matters because the SDK patch
selects the implicit `Microsoft.DotNet.ILCompiler` version: a newer SDK changes it, and
`dotnet restore --locked-mode` then fails with `NU1004` against the committed
`packages.lock.json` files. Raise the SDK by updating `src/global.json`, the SDK image
digest in both `src/Dockerfile` and `.github/workflows/release.yml`, and the lock files
together.

### TUnit CLI Syntax

TUnit uses different CLI arguments compared to traditional test frameworks. All TUnit-specific flags must be passed after `--`:

#### Filtering Tests
```bash
# Filter by class name (hierarchical pattern)
dotnet test --treenode-filter /*/*/LoginTests/*

# Filter by test name
dotnet test --treenode-filter /*/*/*/AcceptCookiesTest

# Filter by property/category
dotnet test --treenode-filter /**[Category=Unit]

# Exclude by category
dotnet test --treenode-filter /**[Category!=Integration]

# Multiple conditions (AND)
dotnet test --treenode-filter /**[Category=Unit]&[Priority=High]
```

**Note**: TUnit uses `--treenode-filter` with hierarchical patterns (`/Assembly/Namespace/ClassName/TestName`), unlike traditional test frameworks.

#### Output Control
```bash
# Normal output (only failures shown, buffered)
dotnet test --output Normal

# Detailed output (all tests shown, real-time)
dotnet test --output Detailed

# Disable progress reporting
dotnet test --no-progress

# Disable ANSI colors
dotnet test --no-ansi
```

#### Log Levels
```bash
# Set log level for diagnostics
dotnet test --log-level Trace      # Maximum detail
dotnet test --log-level Debug      # Debug information
dotnet test --log-level Information # Default
dotnet test --log-level Warning    # Warnings and errors only
dotnet test --log-level Error      # Errors only

# Combine with output control
dotnet test --output Detailed --log-level Debug
```

#### Common Examples
```bash
# Run all tests with detailed output
scripts/test-with-timeout.sh -- dotnet test --solution src/tfplan2md.slnx --output Detailed

# Run specific test class (from repo root, use --project)
scripts/test-with-timeout.sh -- dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /*/*/MarkdownRendererTests/*

# Run tests with category, detailed output, and debug logging
dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /**[Category=Unit] --output Detailed --log-level Debug
```

### Why TUnit?

Based on comprehensive analysis documented in `docs/test-framework-reliability.md`:

**Performance**:
- **7.8x faster** than traditional test frameworks
- Consistent execution time (σ=0.06s)
- 100% test coverage maintained (370 tests)

**Hang Detection & Diagnostics**:
- **Real-time progress reporting** with test name + elapsed time during execution
- Detects hangs in **30-60 seconds**
- **Time saved: ~2-4 hours per hang incident**
- Full async stack traces with context
- Reliability score: **10/10**

**Architecture**:
- **Async-first design**: All tests use `async Task`, prevents sync-over-async deadlocks
- **Source generators**: Compile-time test discovery eliminates reflection overhead
- **Built on Microsoft.Testing.Platform**: Modern, efficient test infrastructure
- **Native AOT compatible**: Future-proof architecture

### Test Configuration

TUnit uses source-generator based discovery with the following configuration:

```csharp
// AssemblyInfo.cs - Parallelization at class level
[assembly: Parallelize(Workers = 0, Scope = ExecutionScope.ClassLevel)]

// .csproj - Suppressed analyzer warnings for test patterns
<NoWarn>TUnit0055;TUnitAssertions0003;TUnitAssertions0005;TUnit0038;CA2201;IDE1006</NoWarn>
```

## Test Types

### Architecture Tests

Architecture tests automatically enforce layer boundaries and dependency rules to prevent architectural drift and maintain clean separation of concerns.

**Purpose:** Prevent unintended coupling between layers, document architectural rules as executable tests, and catch boundary violations during PR validation before merge.

**Test Location:** `src/tests/Oocx.TfPlan2Md.TUnit/Architecture/ArchitectureBoundaryTests.cs`

**Technology:** [NetArchTest.Rules](https://github.com/BenMorris/NetArchTest) 1.3.2 - A lightweight, test-framework agnostic library for architecture testing in .NET

**Documentation:** See [docs/architecture-rules.md](architecture-rules.md) for complete list of layer definitions, dependency rules, and rationale.

#### What Architecture Tests Do

Architecture tests analyze compiled assemblies using .NET reflection to verify:

1. **Layer Dependency Rules** - Enforce which namespaces can depend on which others:
   - ✅ `Parsing` layer must NOT depend on `MarkdownGeneration` (prevents circular dependencies)
   - ✅ `Platforms` layer CAN depend on `MarkdownGeneration` (platform-specific rendering uses infrastructure)
   - ✅ `MarkdownGeneration` layer must NOT depend on `Providers` (general rendering independent of specific providers)
   - And 7 other dependency rules covering all architectural layers

2. **Naming Conventions** - Verify consistent naming across the codebase:
   - Exception classes must end with `Exception` suffix
   - Test classes must end with `Tests` suffix
   - Interface names must start with `I` prefix

#### Running Architecture Tests

```bash
# Run all architecture tests
scripts/test-with-timeout.sh -- dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /*/*/ArchitectureBoundaryTests/*

# Run specific test
dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /*/*/ArchitectureBoundaryTests/Parsing_ShouldNotDependOn_MarkdownGeneration
```

#### When They Run

- **Locally:** Part of standard `dotnet test` command
- **CI:** Run automatically on every PR as part of the test suite in `pr-validation.yml`
- **Execution Time:** ~3 seconds (well under 10-second target)

#### How Developers Interact with Architecture Tests

**If a test fails:**

1. **Read the error message** - Architecture tests provide clear, actionable error messages with:
   - Rule statement: What architectural principle was violated
   - Rationale: Why this rule exists
   - Violations: Specific types that violate the rule
   - Guidance: Link to [docs/architecture-rules.md](architecture-rules.md)
   - ADR reference: [ADR-007](adr-007-architecture-boundary-enforcement.md)

2. **Understand the violation** - Review [docs/architecture-rules.md](architecture-rules.md) to understand the layer structure and allowed dependencies

3. **Fix the violation** - Refactor your code to respect architectural boundaries:
   - Move code to the appropriate layer
   - Remove the forbidden dependency
   - Use allowed dependencies instead

4. **Re-run tests** - Verify the violation is fixed: `dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/`

**Example Error Message:**

```
Architecture Violation Detected

Rule: Parsing layer must not depend on MarkdownGeneration
Violations:
  - Oocx.TfPlan2Md.Parsing.TerraformPlanParser -> Oocx.TfPlan2Md.MarkdownGeneration.MarkdownRenderer

Rationale: Parsing is a core domain layer responsible for converting Terraform JSON into strongly-typed
domain models. It must remain independent of rendering concerns to maintain testability and prevent
circular dependencies.

See docs/architecture-rules.md for complete layer definitions and guidance on architectural boundaries.
Related: docs/adr-007-architecture-boundary-enforcement.md
```

#### Known Exemptions

4 files have documented exemptions for architectural violations that require refactoring:
- 1 file: `Parsing → Platforms` (JSON source generation limitation)
- 3 files: `MarkdownGeneration → Providers` (AOT script mapping needs refactoring)

These exemptions are documented in the test file with clear justification comments. Tests fail for NEW violations only.

#### References

- **Layer Definitions:** [docs/architecture-rules.md](architecture-rules.md)
- **ADR:** [ADR-007: Architecture Boundary Enforcement](adr-007-architecture-boundary-enforcement.md)
- **Feature Spec:** [Feature 066 Specification](features/066-architecture-boundary-enforcement/specification.md)
- **NetArchTest.Rules:** [GitHub Repository](https://github.com/BenMorris/NetArchTest)

### Unit Tests

Test individual components in isolation to verify correct behavior of parsing, model building, markdown rendering, and CLI argument parsing.

Feature 148 adds a masking invariance pattern for sensitive collection entries (`MaskedValueInvarianceTests`). It renders one plan, replaces the values of masked entries with other values while keeping each entry's equality with masked entries on the other side, and asserts that the table, large-value section, drift, summaries, counts and diagnostics do not change. A sentinel sweep then checks that no masked value appears in any output, including console output.

Issue 167 adds a sensitivity invariant over all provider renderers (`SensitiveValueInvariantTests`). It takes the first resource of each type and action in the TestData plans, marks every top-level attribute sensitive on both sides, renders it, and asserts that no raw state value appears in the resource changes. A second variant does the same for whole TestData plans, so parent-child merging is covered. A value counts as leaked only when the report contains it more often than a report of the same plan with neutral values (equal values get the same neutral value, so both reports change the same attributes), which tells template text apart from values; the report must also contain no unresolved internal token (raw, HTML-encoded or JSON-escaped); attribute names, the address, the type and the clear-text import ID are excluded, and for Azure DevOps variable lists only secret values are checked, because non-secret variables stay visible under a whole-set mark. A new provider view that reads raw state without the sensitivity maps fails this test. A third variant asserts that masking removes no customized view: the fully sensitive resource must render every heading and table header that the unmarked resource renders (code spans normalised, Large values sections excluded). Focused cases per leak are in `MarkdownGeneration/Sensitivity/` and `Providers/AzureDevOps/AzureDevOpsVariableSensitivityTests.cs`. The invariant checks leaks and headings, not change formatting, so it cannot see a changed sensitive value rendered as unchanged; `SensitiveChangeDetectionTests` covers each view whose layout depends on change detection (header bars, collection headings, extras diff cells) with a changed and an unchanged sensitive value.

### Integration Tests

Test JSON parsing and markdown generation end-to-end. As the application is distributed via Docker, Docker-based integration tests verify the final CLI behavior in a containerized environment.

### User Acceptance Testing (UAT)

For user-facing changes (especially markdown rendering), run UAT in real environments using **temporary pull requests** in:

- GitHub PRs in `oocx/tfplan2md-uat`
- Azure DevOps PRs in `https://dev.azure.com/oocx` (project `test`, repository `test`)

#### UAT Artifacts Strategy

UAT uses **two artifacts** for comprehensive testing:

1. **Feature-Specific Test Report** (`artifacts/<feature-slug>-uat.md`)
   - Focused on testing the specific changes in the current feature
   - Generated from a minimal test plan that exercises the feature
   - Posted as first PR comment labeled "🎯 Feature Test"
   - Defined in `design.md` (UAT Plan) by Architect for features, or derived from `analysis.md` by Developer for rendering bug fixes
   - Generated by Developer during implementation

2. **Comprehensive Demo** (regression test)
   - GitHub: `artifacts/comprehensive-demo-simple-diff.md`
   - Azure DevOps: `artifacts/comprehensive-demo.md`
   - Ensures no unintended side effects in other areas
   - Posted as second PR comment labeled "🔄 Regression Test"
   - Generated automatically using `generate-demo-artifacts` skill

This dual-artifact approach ensures:
- **Feature validation**: Specific changes are easy to find and test
- **Regression detection**: Unintended changes are caught
- **Testing efficiency**: Maintainer knows exactly what to focus on

#### Key Principles

1. **Markdown as PR Comment**: Generated markdown reports are posted as **PR comments** (not PR description) so actual rendering can be validated in the real PR UI.
2. **Dual Reports**: Each UAT PR contains two comments - feature-specific test and comprehensive regression test.
3. **Incremental Updates**: Updates can be posted as **new comments** so Maintainer can see progression.
4. **Autonomous Polling**: Agent polls automatically every 30 seconds without requiring Maintainer prompts.
5. **Automatic Cleanup**: UAT PRs are closed/abandoned and branches deleted after approval or abort.

#### Approval Criteria

| Platform | Approval Detected When |
|----------|----------------------|
| **GitHub** | Maintainer comments "approved", "passed", "lgtm", "accept" **OR** closes the PR |
| **Azure DevOps** | Maintainer comments "approved"/"passed"/etc. **OR** marks the latest comment thread as "Resolved" |

#### Helper Scripts

Use the scripts in `scripts/` for simplified UAT workflow:

**End-to-end UAT** (`scripts/uat-run.sh`):
```bash
# Complete UAT workflow with both artifacts (recommended)
scripts/uat-run.sh artifacts/<feature-slug>-uat.md "<validation-description>" --create-only

# Then post comprehensive demo as second comment
gh_pr=$(jq -r '.github.pr' .tmp/uat-run/last-run.json)
azdo_pr=$(jq -r '.azdo.pr' .tmp/uat-run/last-run.json)
scripts/uat-github.sh comment "$gh_pr" artifacts/comprehensive-demo-simple-diff.md
scripts/uat-azdo.sh comment "$azdo_pr" artifacts/comprehensive-demo.md

# Clean up when approved
scripts/uat-run.sh --cleanup-last
```

**GitHub** (`scripts/uat-github.sh`):
```bash
# Create PR and post markdown as comment
scripts/uat-github.sh create artifacts/<file>.md "<validation-description>"

# Post additional comment (for comprehensive demo)
scripts/uat-github.sh comment <pr-number> artifacts/<file>.md

# Poll for approval (exit 0 = approved, exit 1 = waiting)
scripts/uat-github.sh poll <pr-number>

# Clean up after approval
scripts/uat-github.sh cleanup <pr-number>
```

**Azure DevOps** (`scripts/uat-azdo.sh`):
```bash
# One-time setup (verifies auth, configures defaults)
scripts/uat-azdo.sh setup

# Create PR and post markdown as comment
scripts/uat-azdo.sh create artifacts/<file>.md "<validation-description>"

# Post additional comment (for comprehensive demo)
scripts/uat-azdo.sh comment <pr-id> artifacts/<file>.md

# Poll for approval (exit 0 = approved/resolved, exit 1 = waiting)
scripts/uat-azdo.sh poll <pr-id>

# Clean up after approval
scripts/uat-azdo.sh cleanup <pr-id>
```

#### Autonomous Polling Loop

After creating PRs, run polling automatically:
```bash
# Save original branch
ORIGINAL_BRANCH=$(git branch --show-current)

while true; do
    scripts/uat-github.sh poll "$GH_PR" && GH_OK=true
    scripts/uat-azdo.sh poll "$AZDO_PR" && AZDO_OK=true
    
    [[ "${GH_OK:-}" == "true" && "${AZDO_OK:-}" == "true" ]] && break
    sleep 15
done

# Cleanup and restore branch
scripts/uat-github.sh cleanup "$GH_PR"
scripts/uat-azdo.sh cleanup "$AZDO_PR"
git checkout "$ORIGINAL_BRANCH"
```

## Test Data

Tests use a shared test data file `TestData/azurerm-azuredevops-plan.json` containing a realistic Terraform plan with:

- Azure Resource Manager resources (resource group, storage account, key vault, virtual network)
- Azure DevOps resources (project, git repository)
- Various change actions (create, update, delete, replace)
- Sensitive values for testing masking behavior

Additional test data files for edge cases:

- `empty-plan.json` - Plan with no resource changes (empty `resource_changes` array)
- `no-op-plan.json` - Plan with only no-op changes (resources with no modifications)
- `minimal-plan.json` - Minimal valid plan with null before/after values
- `create-only-plan.json` - Plan with only create operations (new infrastructure deployment)
- `delete-only-plan.json` - Plan with only delete operations (infrastructure teardown)
- `firewall-rule-changes.json` - Firewall rule collection with semantic diff scenarios (add, modify, remove rules)
- `feature-148-uat-plan.json` - Feature 148 compact collection cases: primitive collection diffs, unset block lists on create and delete (including sensitive ones), all-string port lists, and per-resource collection drift. Not a copy: the test project links it from `docs/features/148-compact-collection-diffs/uat-plan.json`, so the UAT fixture and the test input cannot diverge
- `multi-module-plan.json` - Plan with multiple modules and nested modules to validate module grouping, ordering, and heading hierarchy

---

## Test Catalog

### CLI Parser Tests (`CLI/CliParserTests.cs`)

Tests for command-line argument parsing logic.

For user-facing changes (especially markdown rendering), run UAT in real environments using **temporary pull requests** in:

- GitHub PRs in `oocx/tfplan2md`
- Azure DevOps PRs in `https://dev.azure.com/oocx` (project `test`, repository `test`)

The UAT loop is **comment-driven** and supports both approval and failure detection:

1. Create a UAT PR and post the generated markdown as a PR **comment**.
2. Maintainer reviews in the real PR UI and leaves feedback as PR comments/threads.
3. **Approval**: Maintainer comments with keywords like `approved`, `passed`, `lgtm`. The script detects this and exits successfully.
4. **Failure**: Maintainer comments with keywords like `fail`, `reject`, `error`, `bug`, `issue`, `regression`. The script detects this, stops polling, and exits with an error.
5. If failure is detected, apply fixes on the feature branch and re-run UAT (the script will create a new unique UAT branch and PR).

**Rules**:
- Do not close/abandon UAT PRs manually unless the script is stuck or Maintainer explicitly says **abort**.
- The script polls for new feedback until explicit approval or failure detection.

**Preferred: repo wrapper scripts (recommended)**

Use the stable wrapper scripts to minimize terminal approvals and to avoid brittle CLI output parsing:

```bash
# End-to-end UAT (creates PRs, posts comment(s), polls, and cleans up)
scripts/uat-run.sh run artifacts/<uat-file>.md

# Targeted GitHub operations
scripts/uat-github.sh create artifacts/<uat-file>.md
scripts/uat-github.sh poll <pr-number>
scripts/uat-github.sh comment <pr-number> artifacts/<uat-file>.md
scripts/uat-github.sh cleanup <pr-number>

# Targeted Azure DevOps operations
scripts/uat-azdo.sh setup
scripts/uat-azdo.sh create artifacts/<uat-file>.md
scripts/uat-azdo.sh poll <pr-id>
scripts/uat-azdo.sh comment <pr-id> artifacts/<uat-file>.md
scripts/uat-azdo.sh cleanup <pr-id>
```

**Manual fallbacks (only for debugging)**:

**GitHub (preferred in VS Code chat)**:
- Use GitHub chat tools to fetch PR conversation comments and review comments.

**GitHub (CLI fallback)**:
```bash
PAGER=cat gh pr view <pr-number> --comments
```

**Azure DevOps (threads via az devops invoke)**:
```bash
az account show >/dev/null || az login
az devops configure --defaults organization=https://dev.azure.com/oocx project=test

# Poll PR threads (repeat until approval/abort)
az devops invoke --area git --resource pullrequestthreads \
  --route-parameters project=test repositoryId=test pullRequestId=<pr-id> \
  --api-version 7.1
```
| Test Name | Description |
|-----------|-------------|
| `Build_ValidPlan_ReturnsCorrectSummary` | Verifies that the summary correctly counts: 3 to add, 1 to change, 1 to destroy, 1 to replace, 6 total |
| `Build_ValidPlan_ReturnsCorrectActionSymbols` | Verifies that action symbols are correctly assigned: `➕` for create, `🔄` for update, `❌` for delete, `♻️` for replace |
| `Build_WithSensitiveValues_MasksByDefault` | Verifies that sensitive values are masked with "(sensitive)" by default |
| `Build_WithShowSensitiveTrue_DoesNotMask` | Verifies that sensitive values are shown when `showSensitive` is true |
| `Build_ValidPlan_PreservesTerraformVersion` | Verifies that Terraform and format versions are preserved in the model |
| `Build_EmptyPlan_ReturnsZeroSummary` | Verifies that an empty plan returns zero counts for all summary fields |
| `Build_NoOpPlan_CountsNoOpCorrectly` | Verifies that no-op resources are counted correctly in the summary |
| `Build_MinimalPlan_HandlesNullBeforeAndAfter` | Verifies that plans with null before/after values produce empty attribute changes |
| `Build_CreateOnlyPlan_CountsCreatesCorrectly` | Verifies that create-only plans are summarized correctly |
| `Build_DeleteOnlyPlan_CountsDeletesCorrectly` | Verifies that delete-only plans are summarized correctly |

### Markdown Renderer Tests (`MarkdownGeneration/MarkdownRendererTests.cs`)

Tests for rendering the report model to Markdown output.

| Test Name | Description |
|-----------|-------------|
| `Render_ValidPlan_ContainsSummarySection` | Verifies that the rendered output contains a summary section with add/change/destroy indicators and emoji symbols |
| `Render_ValidPlan_ContainsResourceChanges` | Verifies that all resource addresses appear in the rendered output |
| `Render_ValidPlan_ContainsTerraformVersion` | Verifies that the Terraform version (1.14.0) appears in the rendered output |
| `Render_ValidPlan_ContainsActionSymbols` | Verifies that action symbols with resource addresses appear correctly (`➕`, `🔄`, `❌`, `♻️`) |
| `Render_EmptyPlan_ProducesValidMarkdown` | Verifies that an empty plan renders without errors and shows zero counts |
| `Render_NoOpPlan_ProducesValidMarkdown` | Verifies that a no-op plan renders correctly with the no-op action displayed |
| `Render_EmptyPlan_ShowsNoChangesMessage` | Verifies that an empty plan shows "No changes" message in the output |
| `Render_MinimalPlan_HandlesNullAttributes` | Verifies that resources with null before/after render without attribute details section |
| `Render_CreateOnlyPlan_ShowsAllCreates` | Verifies that create-only plans render all create operations with correct symbols |
| `Render_DeleteOnlyPlan_ShowsAllDeletes` | Verifies that delete-only plans render all delete operations with correct symbols |
| `Render_WithInvalidTemplate_ThrowsMarkdownRenderException` | Verifies that invalid template syntax throws a `MarkdownRenderException` |
| `Render_AttributeChangesTable_DoesNotContainExtraNewlines` | Verifies that attribute changes table rows are consecutive without blank lines |
| `Render_CreateOnlyPlan_ShowsAttributeValueTable` | Verifies that create-only plans render two-column `Attribute | Value` tables showing after values |
| `Render_DeleteOnlyPlan_ShowsAttributeValueTable` | Verifies that delete-only plans render two-column `Attribute | Value` tables showing before values |
| `Render_ReplacePlan_ShowsBeforeAndAfterColumns` | Verifies that replace operations (create+delete) render a 3-column `Attribute | Before | After` table |
| `Render_CreatePlan_MasksSensitiveAttributes` | Verifies that sensitive attributes are masked in the create `Value` column by default |
| `Render_Create_OmitsNullAndUnknownAttributes` | Verifies that null and unknown attributes are omitted from create tables |
| `Render_Delete_OmitsNullAttributes` | Verifies that null attributes are omitted from delete tables |
| `Render_LargePlanWithManyNoOpResources_DoesNotExceedIterationLimit` | Verifies that large plans don't exceed Scriban's iteration limit of 1000 |
| `RenderResourceChange_FirewallRuleCollection_ReturnsResourceSpecificMarkdown` | Verifies that firewall rule collections use the resource-specific template |
| `Render_FirewallRuleCollection_UsesResourceSpecificTemplate` | Verifies that the full `Render` applies resource-specific templates automatically when available |
| `RenderResourceChange_FirewallRuleCollection_ShowsAddedRules` | Verifies that added rules are shown with ➕ indicator |
| `RenderResourceChange_FirewallRuleCollection_ShowsModifiedRules` | Verifies that modified rules are shown with 🔄 indicator |
| `RenderResourceChange_FirewallRuleCollection_ShowsRemovedRules` | Verifies that removed rules are shown with ❌ indicator |
| `RenderResourceChange_FirewallRuleCollection_ShowsUnchangedRules` | Verifies that unchanged rules are shown with ⏺️ indicator |
| `RenderResourceChange_FirewallRuleCollection_Create_ShowsAllRules` | Verifies that new rule collections show all rules being created |
| `RenderResourceChange_FirewallRuleCollection_Delete_ShowsAllRulesBeingDeleted` | Verifies that deleted rule collections show all rules being removed |
| `RenderResourceChange_NonFirewallResource_ReturnsNull` | Verifies that resources without specific templates return null for default handling |
| `RenderResourceChange_FirewallRuleCollection_ContainsRuleDetailsTable` | Verifies the table contains expected columns (Rule Name, Description, Protocols, etc.) and description content |
| `RenderResourceChange_FirewallRuleCollection_ModifiedDetailsInCollapsible` | Verifies that modified rule details are in a collapsible section |
| `Render_MultiModulePlan_GroupsModulesAndPreservesOrder` | Verifies that plans with multiple and nested modules are grouped into module sections and that module ordering follows the hierarchy (root first, children after parents) |
| `Render_MultiModulePlan_HeadingsAndHierarchyAreCorrect` | Verifies module headers use H3 (`### Module: ...`) and resources inside modules use H4 headings (`#### <action> <address>`), and that each resource appears under its module section |
| `Render_FirewallModifiedRules_ShowsDiffForChangedAttributes` | Verifies that modified firewall rules show before/after diff format with `-` and `+` prefixes for changed attributes |
| `Render_FirewallModifiedRules_ShowsSingleValueForUnchangedAttributes` | Verifies that unchanged attributes in modified firewall rules show single values without diff formatting |
| `Render_FirewallNonModifiedRules_DisplayAsExpected` | Verifies that added, removed, and unchanged firewall rules display correctly without diff formatting |

### Scriban Helpers Tests (`MarkdownGeneration/ScribanHelpersTests.cs`)

Tests for the custom Scriban helper functions used in templates.

| Test Name | Description |
|-----------|-------------|
| `DiffArray_WithAddedItems_ReturnsAddedCollection` | Verifies that items present only in the after array are returned as added |
| `DiffArray_WithRemovedItems_ReturnsRemovedCollection` | Verifies that items present only in the before array are returned as removed |
| `DiffArray_WithModifiedItems_ReturnsModifiedCollectionWithBeforeAndAfter` | Verifies that items with changed values are returned with both before and after states |
| `DiffArray_WithUnchangedItems_ReturnsUnchangedCollection` | Verifies that identical items are returned as unchanged |
| `DiffArray_WithMixedChanges_ReturnsAllCategories` | Verifies that mixed add/remove/modify/unchanged scenarios are handled correctly |
| `DiffArray_WithEmptyBeforeArray_ReturnsAllAsAdded` | Verifies that all items are added when before array is empty |
| `DiffArray_WithEmptyAfterArray_ReturnsAllAsRemoved` | Verifies that all items are removed when after array is empty |
| `DiffArray_WithNullBeforeArray_ReturnsAllAsAdded` | Verifies that null before array is handled as empty |
| `DiffArray_WithNullAfterArray_ReturnsAllAsRemoved` | Verifies that null after array is handled as empty |
| `DiffArray_WithMissingKeyProperty_ThrowsScribanHelperException` | Verifies that missing key property throws descriptive exception |
| `DiffArray_WithNestedArrays_ComparesCorrectly` | Verifies that nested array changes are detected |
| `DiffArray_WithNestedObjects_ComparesCorrectly` | Verifies that nested object changes are detected |
| `RegisterHelpers_AddsDiffArrayFunction` | Verifies that `diff_array` function is registered with ScriptObject |

### Scriban Helpers Format Diff Tests (`MarkdownGeneration/ScribanHelpersFormatDiffTests.cs`)

Tests for the `format_diff` helper function used to display before/after values in templates.

| Test Name | Description |
|-----------|-------------|
| `FormatDiff_EqualStrings_ReturnsSingleValue` | Verifies that equal before and after values return the value as-is without diff formatting |
| `FormatDiff_DifferentStrings_ReturnsDiffFormat` | Verifies that different values return `"- before<br>+ after"` format |
| `FormatDiff_NullBefore_ReturnsDiffFormat` | Verifies that null before value is treated as empty string in diff format |
| `FormatDiff_NullAfter_ReturnsDiffFormat` | Verifies that null after value is treated as empty string in diff format |
| `FormatDiff_BothNull_ReturnsEmptyString` | Verifies that both null values return empty string |
| `FormatDiff_EmptyStrings_HandledCorrectly` | Verifies that empty strings are handled correctly and distinguished from null |

### Docker Integration Tests (`Docker/DockerIntegrationTests.cs`)

End-to-end integration tests that run the application in a Docker container. These tests are skippable when Docker is unavailable.

| Test Name | Description |
|-----------|-------------|
| `Docker_WithFileInput_ProducesMarkdownOutput` | Verifies that the container correctly processes a plan file mounted as a volume and produces valid Markdown output |
| `Docker_WithStdinInput_ProducesMarkdownOutput` | Verifies that the container correctly processes plan JSON from stdin and produces valid Markdown output |
| `Docker_WithHelpFlag_DisplaysHelp` | Verifies that the `--help` flag displays usage information in the container |
| `Docker_WithVersionFlag_DisplaysVersion` | Verifies that the `--version` flag displays version information in the container |
| `Docker_WithInvalidInput_ReturnsNonZeroExitCode` | Verifies that invalid JSON input results in a non-zero exit code and error message |
| `Docker_ParsesAllResourceChanges` | Verifies that all expected resources from the test data appear in the container's output |

The multi-architecture Dockerfile adds a target-stage startup guard by running
`tfplan2md --help` before each final image is accepted. PR Validation separately
loads the ARM64 image (through QEMU when needed) and exercises help,
stdin-to-bind-mounted-file output, and normalized Markdown parity against the
prepared AMD64 image. Release Buildx runs the target-image startup guard as part
of its build; it is distinct from these functional PR checks. This catches
incomplete managed publishes that would otherwise exit before the CLI can write a
report.

In PR Validation the whole `Docker` test category (these tests and the markdownlint
integration tests) runs in its own `docker-tests` job, against the image that the
`test-image` job builds once and shares as an artifact. The main test job runs
everything else with `--treenode-filter "/**[Category!=Docker]"` and measures coverage
the same way the post-merge Coverage Data workflow does.

### Markdown Lint Integration Tests (`MarkdownGeneration/MarkdownLintIntegrationTests.cs`)

Docker-based integration tests that run the actual markdownlint-cli2 tool to validate markdown output. These tests use the `davidanson/markdownlint-cli2:v0.20.0` Docker image to ensure consistent validation across all environments.

`MarkdownLintFixture` applies the repository's `.markdownlint.json` to every run, the same
rule set as the committed artifacts. A single report goes in on stdin (glob `-`). Many
reports go through `LintFilesAsync`, which writes them to a read-only mounted temporary
directory and lints them in one container run. Both paths share one output parser
(`MarkdownLintOutputParser`) and check the `Linting: N file(s)` count, so a run that lints
nothing fails instead of passing. `LintFilesAsync` rejects file names the parser could not
attribute (whitespace, colons) or the `*.md` glob would skip (a leading dot), and
`Lint_AllTestPlans_PassAllRules` compares the `Summary: N error(s)` count with the parsed
violations, so a dropped violation line fails the test.

| Test Name | Description |
|-----------|-------------|
| `Lint_ComprehensiveDemo_PassesAllRules` | Verifies the comprehensive demo output passes all markdownlint rules |
| `Lint_AllTestPlans_PassAllRules` | Renders every TestData plan and lints all reports in one container run. Tolerates only the plan and rule pairs in `s_knownViolationsByPlan`, which fails when an entry goes stale |
| `LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly` | Verifies the batch path reports a violation under the right file and counts every file |
| `Lint_SummaryTemplate_PassesAllRules` | Verifies the summary template produces valid markdown |
| `Lint_BreakingPlan_PassesAllRules` | Verifies markdown with special characters passes linting |
| `Lint_RoleAssignmentConditions_*_PassesAllRules` | Verifies the role assignment conditions plan for Azure DevOps, GitHub and Bitbucket |

`MarkdownLintFixtureParsingTests` covers `MarkdownLintOutputParser` without Docker, using
output captured from the v0.20.0 image.

### Markdown Invariant Tests (`MarkdownGeneration/MarkdownInvariantTests.cs`)

Property-based tests that verify markdown invariants that must ALWAYS hold, regardless of input. These tests define the "contract" of valid markdown output.

| Test Name | Description |
|-----------|-------------|
| `Invariant_NoConsecutiveBlankLines_AllPlans` | MD012: Verifies no plan produces more than one consecutive blank line |
| `Invariant_NoConsecutiveBlankLines_ComprehensiveDemo` | MD012: Specific check for comprehensive demo |
| `Invariant_AllTablesParseCorrectly_AllPlans` | Verifies all tables parse correctly with Markdig |
| `Invariant_NoBlankLinesBetweenTableRows_AllPlans` | Verifies table rows are consecutive without blank lines |
| `Invariant_NoRawNewlinesInTableCells_AllPlans` | Verifies no raw newlines exist inside table cells |
| `Invariant_PipesEscapedInTableCells_BreakingPlan` | Verifies pipes are escaped in table cells |
| `Invariant_NewlinesConvertedToBr_BreakingPlan` | Verifies newlines are converted to `<br/>` |
| `Invariant_HeadingsSurroundedByBlankLines_AllPlans` | Verifies headings have proper spacing |
| `Invariant_DetailsTagsBalanced_AllPlans` | Verifies all `<details>` tags are properly closed |
| `Invariant_SummaryTagsBalanced_AllPlans` | Verifies all `<summary>` tags are properly closed |
| `Invariant_HasTerraformPlanHeading_AllPlans` | Verifies every plan has a Terraform Plan heading |
| `Invariant_HasSummarySection_NonEmptyPlans` | Verifies non-empty plans have a Summary section |

### Sibling Heading Invariant Tests (`MarkdownGeneration/SiblingHeadingInvariantTests.cs`)

`Invariant_NoDuplicateSiblingHeadings_AllPlans` renders every `TestData/*.json` plan through the CLI pipeline (all providers, known principal mappings) and applies markdownlint MD024 with `siblings_only`: no two headings of the same level under one parent may have the same text. It runs without Docker, unlike `MarkdownLintIntegrationTests`, which is how per-resource heading collisions slipped through before [#706](https://github.com/oocx/tfplan2md/issues/706). `TestData/sibling-resource-headings-plan.json` keeps sibling NSGs, AzApi `for_each` instances and two resource types that share a name in one module.

### Attribute Completeness Invariant Tests (`MarkdownGeneration/AttributeCompletenessInvariantTests.cs`)

Property-based completeness tests that render all valid `TestData/*.json` fixtures across default CLI options, `--show-unchanged-values`, and `--render-target github`, and assert that every known non-null, non-sensitive leaf value in each resource's active state appears inside that resource's own `<details>` block (or merged parent block) unless explicitly matched by the documented 9-rule `SuppressionRule` allowlist (`UnchangedOnUpdateOrReplace`, `UnchangedNoOpParentOrChild`, `NullOrEmpty`, `SensitiveMasked`, `ImplicitProviderSecretField`, `UnknownAfterApplyOverride`, `AzureIdCaseOnlyDiff`, `ParentChildForeignKeyLink`, `ClassicFirewallAppFqdnTruncation`). Companion negative tests (`SuppressionAllowlist_UnexpectedMissingLeaf_FailsInvariant` and `SuppressionAllowlist_DroppedValuePresentInAnotherResource_FailsInvariant`) guarantee no unapproved silent attribute drops pass unnoticed or hide behind values in sibling resources.

### Identity Resolution Tests (`MarkdownGeneration/Identity/`)

| Test class | Description |
|-----------|-------------|
| `NoResolveGuidsBaselineTests` | Renders every snapshot case whose default output changed with Feature 147 with `--no-resolve-guids` and compares it with the frozen output from before the feature in `TestData/Snapshots/no-resolve-guids/`. Do not regenerate these baselines for changes to identity resolution |
| `ExistingResolutionParityTests` | Verifies that resolution changes only how names that were resolved before are presented, not which names they are, and that summary lines drop or name an ID only when the legend lists it |
| `SummaryLineCellAgreementTests` | Verifies that a summary line names an ID exactly when its table cell names it |
| `LookupUnresolvedGuidsScriptTests` (`Workflows/`) | Runs `scripts/lookup-unresolved-guids.py` with `python3` against a stub `az` |
| `IdentityDocumentationTests` (`Architecture/`) | Verifies that README and `docs/features.md` describe the options, sections and script, and show no old inline format |

`MarkdownInvariantTests` also maps every random GUID of every plan to a name with `|`, a backtick, `<`, `>` and `&`.

### Network Name Tests (Feature 171)

| Test class | Description |
|-----------|-------------|
| `NetworkNamesTests` (`Reporting/Networks/`) | Verifies which name an address gets, compares the search with a plain calculation on random networks, and covers damaged mapping files |
| `NetworkNameReportTests` (`Reporting/Networks/`) | Verifies the names in both reports: each kind of resource, special characters, random plans with sensitive values, and that names can be taken out of the markdown of all example plans without a trace |
| `CreateNetworkMappingScriptTests` (`Workflows/`) | Runs `scripts/create-network-mapping.cs` with `dotnet run` against a stub `az` |

### Complete Command and Reference Tests (Feature 170)

The application has its own JSON binding and pattern matcher ([ADR-015](adr-015-size-sensitive-framework-features.md)). These tests compare them with the framework code they replace:

| Test class | Description |
|-----------|-------------|
| `JsonCompatibilityTests` (`Parsing/`) | Compares accepted input and error messages with the results recorded from the 1.54.1 binary in `TestData/JsonCompatibility/`. Never edit the recorded results by hand |
| `JsonBindingReaderTests` (`Parsing/`) | Covers every path rule and message form of the binding |
| `TextPatternTests` (`MarkdownGeneration/`) | Compares every registered pattern and icon rule with the .NET regular expression engine. New patterns are covered without a change to the test |
| `GeneratedRegexReferenceTests` (`MarkdownGeneration/`) | Compares the patterns compiled at build time with their run-time originals on all snapshot files and random text |
| `PlanWithoutResourceChangesTests` (`CLI/`) | Runs the complete command on plans without `resource_changes` and on JSON that is not a plan |
| `CliComprehensiveDemoSnapshotTests` (`CLI/`) | Keeps the report current that `scripts/verify-release-binary.sh` compares every release binary with |

Use `CliProcess` (`CLI/CliProcess.cs`) when a test needs the exact texts of the published command: it starts `tfplan2md.dll` in its own process with its `runtimeconfig.json`. Tests that call the code directly see other framework messages.

`JsonCompatibilityTests` runs the recorded cases in the test process. Only a case whose recorded text contains a resource key of the framework, such as `ZeroDepthAtEnd`, starts a process.

Every started process costs time on a build server with few cores, so:

- Start one process per test, and only when the test needs the exact error texts or standard input. Use `InProcessCli` (`CLI/InProcessCli.cs`) when it needs only the report, for example to compare two inputs.
- All tests in the test process share the console, the current directory and environment variables. `InProcessCli` therefore renders for GitHub (the default target Azure DevOps writes a pipeline variable to the console) and must only get absolute paths and input without warnings or errors. Pass `InProcessCli.ReportOptions` to `CliProcess` when a test compares both. A test that checks console output of an in-process run captures the console and needs `[NotInParallel("CLI")]`.
- A test that replaces the console (`Console.SetOut`, `Console.SetError`, or `ProgramMainTests.RunMainAsync`), or that makes the product or a tool write to it, for example a warning or an error, needs `[NotInParallel("CLI")]`, even when it does not check the text. Otherwise its text ends up in the capture of another test, or its own capture takes the text of another test away, and tests fail at random. `[NotInParallel]` without a key is also safe.
- Add `[ParallelLimiter<CliProcessLimit>]` and `[Timeout(CliProcessLimit.TestTimeout)]` to every test that uses `CliProcess`. The limiter runs one such test per core. The longer timeout is necessary because long synchronous tests can occupy the thread pool for more than the 10 seconds that other tests have.

### Markdown Snapshot Tests (`MarkdownGeneration/MarkdownSnapshotTests.cs`)

Golden file tests that detect unexpected changes in markdown output by comparing against approved baselines.

| Test Name | Description |
|-----------|-------------|
| `Snapshot_ComprehensiveDemo_MatchesBaseline` | Verifies comprehensive demo matches stored snapshot |
| `Snapshot_SummaryTemplate_MatchesBaseline` | Verifies summary template matches stored snapshot |
| `Snapshot_BreakingPlan_MatchesBaseline` | Verifies breaking plan (special chars) matches stored snapshot |
| `Snapshot_RoleAssignments_MatchesBaseline` | Verifies role assignment rendering matches stored snapshot |
| `Snapshot_FirewallRules_MatchesBaseline` | Verifies firewall rule rendering matches stored snapshot |
| `Snapshot_MultiModule_MatchesBaseline` | Verifies multi-module plan matches stored snapshot |

### Template Isolation Tests (`MarkdownGeneration/TemplateIsolationTests.cs`)

Tests that verify each template produces valid markdown with controlled inputs. These tests isolate template behavior from full plan complexity.

| Test Name | Description |
|-----------|-------------|
| `DefaultTemplate_CreateAction_ProducesValidMarkdown` | Verifies default template with create actions |
| `DefaultTemplate_DeleteAction_ProducesValidMarkdown` | Verifies default template with delete actions |
| `DefaultTemplate_EmptyPlan_ProducesValidMarkdown` | Verifies default template with empty plans |
| `DefaultTemplate_SpecialCharacters_EscapesCorrectly` | Verifies special character escaping |
| `RoleAssignmentTemplate_WithPrincipals_ProducesValidMarkdown` | Verifies role assignment template |
| `RoleAssignmentTemplate_WithoutPrincipals_ProducesValidMarkdown` | Verifies role assignment without principal mapping |
| `RoleAssignmentTemplate_NoBlankLinesBetweenTableRows` | Verifies no blank lines in role assignment tables |
| `FirewallTemplate_RuleChanges_ProducesValidMarkdown` | Verifies firewall template |
| `FirewallTemplate_ShowsRuleComparison` | Verifies firewall rule comparison display |
| `SummaryTemplate_ProducesValidMarkdown` | Verifies summary template |
| `SummaryTemplate_EmptyPlan_ProducesValidMarkdown` | Verifies summary template with empty plans |
| `MultiModule_ProperHeadingHierarchy` | Verifies multi-module heading hierarchy |

### Markdown Fuzz Tests (`MarkdownGeneration/MarkdownFuzzTests.cs`)

Fuzz testing with random/edge-case inputs to find escaping bugs and edge cases that break markdown rendering.

| Test Name | Description |
|-----------|-------------|
| `Fuzz_PipeInResourceName_EscapedCorrectly` (Theory) | Verifies pipe escaping in resource names |
| `Fuzz_AsterisksInValues_RenderedCorrectly` (Theory) | Verifies asterisks remain readable while tables stay valid |
| `Fuzz_UnderscoresInValues_EscapedCorrectly` (Theory) | Verifies underscores remain readable in table cells |
| `Fuzz_BracketsInValues_EscapedCorrectly` (Theory) | Verifies bracket escaping |
| `Fuzz_HashInValues_EscapedCorrectly` (Theory) | Verifies hash symbol handling |
| `Fuzz_BackticksInValues_EscapedCorrectly` (Theory) | Verifies backtick escaping |
| `Fuzz_NewlinesInValues_ConvertedToBr` (Theory) | Verifies newline conversion |
| `Fuzz_UnicodeInValues_HandledCorrectly` (Theory) | Verifies Unicode character handling |
| `Fuzz_LongValues_DontBreakTables` (Theory) | Verifies long values don't break tables |
| `Fuzz_LongResourceNames_DontBreakTables` (Theory) | Verifies long names don't break tables |
| `Fuzz_EmptyValues_DontBreakTables` | Verifies empty value handling |
| `Fuzz_WhitespaceValues_DontBreakTables` (Theory) | Verifies whitespace-only value handling |
| `Fuzz_CombinedSpecialChars_AllEscaped` (Theory) | Verifies combined special characters |
| `Fuzz_RandomPlans_ProduceValidMarkdown` | Generates random plans and validates output |

### Style Guide Compliance Tests (`MarkdownGeneration/StyleGuideComplianceTests.cs`)

Automated validation of generated markdown against the [Report Style Guide](report-style-guide.md). These tests scan all snapshot files to detect style guide violations and prevent regressions.

**Purpose:** Ensure all generated markdown complies with documented formatting standards for consistency, readability, and professional appearance.

**Test Location:** `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/StyleGuideComplianceTests.cs`

**Related Issue:** [Issue 092](issues/088-style-guide-compliance-fixes/issue-analysis.md) - Style Guide Compliance Fixes

**Running Compliance Tests:**
```bash
# Run all compliance tests
dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /*/*/StyleGuideComplianceTests/*

# Run specific compliance test
dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /*/*/StyleGuideComplianceTests/Test_AzApiResourceNames_NotEmpty
```

#### Compliance Test Methods

| Test Name | Description |
|-----------|-------------|
| `Test_AzApiResourceNames_NotEmpty` | Detects empty `<b></b>` tags in resource summaries (high severity) |
| `Test_WrenchIcon_HasNonBreakingSpace` | Validates non-breaking space before 🔧 icon in changed attribute summaries |
| `Test_TagsHeader_HasIcon` | Ensures tags headers include 🏷️ emoji per style guide |
| `Test_ModuleHeaders_HavePackageIcon` | Validates 📦 icon in module headers |
| `Test_NoH3HeadingsInDetails` | Prevents H3 headings inside `<details>` blocks (heading hierarchy violation) |
| `Test_AttributeNamesNotInBackticks` | Ensures attribute names are plain text, not code-formatted (validates "Labels are Text" principle) |

**How These Tests Work:**

1. **Scan all snapshot files** - Tests examine every `.verified.md` file in the test suite
2. **Pattern-based detection** - Use regex patterns to find style guide violations
3. **Generic validation** - Not tied to specific resources; works across all templates and providers
4. **Clear error messages** - Report exact violation locations and expected patterns

**When Tests Fail:**

1. Review the error message - shows which files violate which style guide rule
2. Check [docs/report-style-guide.md](report-style-guide.md) - understand the violated rule
3. Fix the implementation:
   - Update templates in `src/Oocx.TfPlan2Md/MarkdownGeneration/Templates/` or `src/Oocx.TfPlan2Md/Providers/{Provider}/Templates/`
   - Update helper functions in `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/`
4. Regenerate test snapshots if the fix changes expected output
5. Re-run compliance tests to verify the fix

**Example Violation Detection:**

```
Test_AzApiResourceNames_NotEmpty failed:
  Found 3 empty resource names in summaries:
    - artifacts/azapi-create-demo.verified.md:23
    - artifacts/azapi-update-demo.verified.md:45
    
  Expected: <b><code>resourceName</code></b>
  Found:    <b></b>
```

**Benefits:**

- **Prevents regressions** - New templates must pass style guide checks
- **Automated validation** - No manual verification needed
- **Consistency enforcement** - All generated markdown follows same standards
- **Documentation as tests** - Tests serve as executable specification of the style guide
