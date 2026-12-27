# tfplan2md Architecture (arc42)

**About arc42:** This document follows the [arc42](https://arc42.org/) architecture documentation template. Arc42 provides a clear structure for documenting software architecture, making it easier to understand, maintain, and communicate technical decisions.

**License:** The arc42 template is licensed under a [Creative Commons Attribution-ShareAlike 4.0 International License](https://creativecommons.org/licenses/by-sa/4.0/). This documentation is derived from the arc42 template and is shared under the same license.

---

## 1. Introduction and Goals

### 1.1 Requirements Overview

tfplan2md is a CLI tool that converts Terraform plan JSON files into human-readable Markdown reports and, from 2.0 (pre-release), self-contained HTML reports. The tool addresses a critical pain point in DevOps workflows: reviewing infrastructure changes in pull requests.

**Primary Target Environment:** GitHub Pull Request comments and Azure DevOps Pull Request comments. All markdown output must render correctly in both platforms.

**Key Requirements:**
- Parse Terraform plan JSON (`terraform show -json` output)
- Generate clean, readable Markdown reports compatible with GitHub and Azure DevOps
- Generate a self-contained, interactive HTML report for pull request and pipeline artifacts (feature 171, 2.0 pre-release)
- Handle sensitive values securely (masking by default)
- Group resources by module with proper hierarchy
- Provide semantic diffs for complex resources (firewall rules, NSG rules)
- Run in Docker containers for CI/CD integration
- Minimal attack surface and image size

### 1.2 Quality Goals

| Priority | Quality Goal | Motivation |
|----------|--------------|------------|
| 1 | **Security** | Mask sensitive values by default; architecture-specific minimal container images; NativeAOT where supported |
| 2 | **Reliability** | Handle malformed JSON gracefully; validate all markdown output |
| 3 | **Usability** | Simple CLI; sensible defaults; clear error messages |
| 4 | **Maintainability** | Clean architecture; comprehensive tests; modern C# patterns |
| 5 | **Extensibility** | Template system for customization; resource-specific renderers; plugin-ready architecture |
| 6 | **Performance** | Fast startup time for CI/CD pipelines; handle large plans efficiently |

### 1.3 Stakeholders

| Role | Expectations |
|------|--------------|
| **DevOps Engineers** | Easy integration with CI/CD pipelines; reliable markdown rendering in GitHub and Azure DevOps PR comments |
| **Infrastructure Teams** | Clear visibility of Terraform changes in PR reviews; semantic diffs for complex resources |
| **Security Reviewers** | Sensitive values masked; audit trail of infrastructure changes visible in PRs |
| **Project Maintainer** | Modern codebase; comprehensive testing; AI-assisted development workflow |

---

## 2. Architecture Constraints

### 2.1 Technical Constraints

| Constraint | Background |
|------------|------------|
| **.NET 11** | Current .NET release (STS), SDK pinned exactly by `src/global.json` (see [testing-strategy.md](testing-strategy.md)), with modern C# features |
| **C# 15** | Modern language features (records, pattern matching, file-scoped namespaces) |
| **Docker Distribution** | Primary distribution mechanism; architecture-specific runtime packaging |
| **NativeAOT** | Ahead-of-time compiled self-contained binary (5.4 MB on Linux x64, 1.9 MB packed); no .NET runtime required |
| **System.Text.Json** | Built-in JSON parser for .NET 11; its serializer is not used ([ADR-015](adr-015-size-sensitive-framework-features.md)) |
| **No External APIs** | Tool must work offline without external dependencies |

### 2.2 Organizational Constraints

| Constraint | Background |
|------------|------------|
| **100% AI-Assisted Development** | All code generated with GitHub Copilot using multi-model approach |
| **Conventional Commits** | Automated versioning with Versionize requires strict commit message format |
| **Open Source (MIT)** | Public repository; community contributions welcome |
| **Multi-Agent Workflow** | Feature development follows Requirements Engineer → Architect → Developer → Code Reviewer → UAT Tester → Release Manager flow |

### 2.3 Conventions

| Convention | Background |
|------------|------------|
| **Semantic Versioning** | MAJOR.MINOR.PATCH versioning with Conventional Commits |
| **Markdown Quality** | All output validated with markdownlint-cli2; must be compatible with GitHub and Azure DevOps PR comments |
| **Code Style** | Enforced via .editorconfig and dotnet format; see docs/commenting-guidelines.md for comprehensive style guide |
| **XML Documentation** | All members must have XML doc comments (including private members) |
| **Target Platforms** | GitHub Pull Request comments and Azure DevOps Pull Request comments are the primary rendering targets |

---

## 3. System Scope and Context

### 3.1 Business Context

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart TD
    classDef userNode fill:#f59e0b,stroke:#fbbf24,stroke-width:3px,color:#ffffff
    classDef systemNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    classDef destNode fill:#10b981,stroke:#34d399,stroke-width:3px,color:#ffffff
    
    User[👤 DevOps Engineer<br/>User]
    CLI[tfplan2md CLI<br/><br/>• Parse Terraform JSON<br/>• Build Report Model<br/>• Render Markdown<br/>• Render HTML]
    Dest[📝 GitHub / Azure DevOps PR<br/>Destination]
    Artifact[🌐 PR Artifact / Pipeline Artifact<br/>Destination]
    
    User -->|terraform show -json plan.tfplan| CLI
    CLI -->|markdown report| Dest
    CLI -->|HTML report| Artifact
    
    class User userNode
    class CLI systemNode
    class Dest,Artifact destNode
```

**External Interfaces:**

| Interface | Description |
|-----------|-------------|
| **Input: Terraform Plan JSON** | Standard Terraform plan format from `terraform show -json` |
| **Output: Markdown Report** | Markdown optimized for GitHub and Azure DevOps PR comments; includes tables, collapsible sections, emoji |
| **Output: HTML Report** | One self-contained file (`--format html`, `--html-output`) for GitHub PR Artifacts, pipeline artifacts or opening from disk; targets current Chromium browsers. tfplan2md writes the file, and the pipeline uploads it |
| **Principal Mapping: JSON** | Optional Azure principal ID to name mapping file |

### 3.2 Technical Context

**Deployment Context:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart LR
    classDef pipelineNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:3px,color:#ffffff
    
    TF["📦 Terraform Plan<br/>(in CI/CD Pipeline)"]
    Docker["🐳 oocx/tfplan2md<br/>Docker Container"]
    Output["📝 PR Comment / File<br/>(GitHub / Azure DevOps)"]
    
    TF -->|JSON| Docker
    Docker -->|Markdown| Output
    
    class TF,Docker,Output pipelineNode
```

**Technology Mapping:**

| Component | Technology | Version | Purpose |
|-----------|-----------|---------|---------|
| **Runtime** | .NET Runtime | 11.0 | Execute compiled application |
| **Language** | C# | 15 | Implementation language |
| **JSON Parser** | System.Text.Json | Built-in | Parse Terraform plan JSON |
| **Container Base** | scratch for AMD64; pinned Alpine runtime-deps for ARM64 | - | Architecture-specific minimal images |
| **Test Framework** | TUnit | 1.9.26 | Unit, integration, and snapshot tests |
| **Assertion Library** | AwesomeAssertions | Latest | Fluent test assertions |
| **Architecture Tests** | NetArchTest.Rules | Latest | Layer boundary enforcement |
| **Linter** | markdownlint-cli2 | 0.20.0 | Validate markdown output |

---

## 4. Solution Strategy

### 4.1 Technology Decisions

| Decision | Rationale | ADR Reference |
|----------|-----------|---------------|
| **Pure C# rendering** | Zero third-party dependencies; compile-time safety; NativeAOT-friendly; removes ~1,500 lines of Scriban glue | ADR-010 |
| **Chiseled Docker image** | Superseded by NativeAOT scratch image (ADR-008) | ADR-002 (Superseded) |
| **Modern C# patterns (C# 15)** | Records for immutability, file-scoped namespaces, nullable reference types | ADR-003 |
| **Pure Dependency Injection** | AOT-compatible, explicit composition root, no container overhead | ADR-006 |
| **Architecture boundaries** | Layer enforcement via NetArchTest to prevent cross-layer coupling | ADR-007 |
| **Multi-platform binaries** | NativeAOT self-contained binaries for direct CLI use without Docker | ADR-008 |
| **Name-keyed attribute paths** | Elements of name-matched lists are paired once at flatten time; rows carry a keyed `Name` for display and identity and an indexed `SourcePath` for every lookup | [ADR-012](adr-012-name-keyed-attribute-paths.md) |
| **Custom renderer composition & completeness** | Custom `IResourceRenderer` implementations compose onto `DefaultResourceRenderer` via `DefaultResourceRendererOptions` (opt-out path exclusion), backed by automated completeness invariant verification | [ADR-013](adr-013-custom-renderer-attribute-completeness.md) |
| **One identity resolver, deferred markers** | Every displayed ID passes through one resolver; formatters write the name plus an invisible marker, and each resource or drift scope is finalized into name-only cells and an identifier legend | [ADR-014](adr-014-identity-resolution-and-legend-markers.md) |

### 4.2 Key Architectural Patterns

**Separation of Concerns:**
- **Parsing** → Parse JSON into domain models
- **Model Building** → Transform domain models into report models
- **Rendering** → Apply templates to generate markdown
- **CLI** → Handle user interaction and orchestration

**Immutability:**
- All data models are immutable records
- No mutable shared state
- Pure functions for transformations

**Renderer-Driven Output:**
- `ReportRenderer` orchestrates report generation via `IResourceRenderer` implementations
- `ResourceRendererRegistry` dispatches resource types to provider-specific renderers
- `DefaultResourceRenderer` provides a fallback for unmapped resource types
- All rendering logic is statically typed and validated by the compiler

**Extensibility First:**
- Resource-specific C# renderers for any resource type
- Renderer classes in `{provider}/Renderers/` format
- Future: customizable icons, summary formatters, and other extensibility points

**Pure Dependency Injection (ADR-006):**
- `CompositionRoot` class wires all services explicitly without a DI container
- AOT-compatible: no reflection-based service discovery
- Returns a fully-composed `ApplicationServices` record
- Provider modules register their services through explicit method calls

**Security by Default:**
- Sensitive values masked unless `--show-sensitive` flag provided
- Minimal architecture-specific Docker images; only AMD64's `scratch` image has no shell access
- No external network calls

### 4.3 Top-Level Decomposition

```
tfplan2md/
├── CLI/                         # Command-line parsing and orchestration
│   ├── CliParser.cs             # Argument parsing
│   ├── CliOptions.cs            # Parsed CLI options (record)
│   ├── CliParseException.cs     # Invalid argument errors
│   ├── OutputJobs.cs            # OutputFormat, output jobs, rejected output combinations (feature 171)
│   └── HelpTextProvider.cs      # Usage documentation
│
├── Reporting/                   # Format-neutral review model shared by both renderers (feature 171, growing)
│   ├── Drift/                   # Drift ignore rules, path tokenizer, value comparer, prior state index
│   └── Masking/                 # Sensitive-value masking and tokens (SensitiveStateMasker, SensitiveValueTokens)
│
├── HtmlGeneration/              # Self-contained HTML report (feature 171, 2.0 pre-release)
│   ├── HtmlWriter.cs            # Encode-by-default writer; TrustedRaw only for Assets
│   ├── HtmlEncoder.cs           # Text/attribute encoding, token resolution, U+FFFD for disallowed characters
│   ├── HtmlReportRenderer.cs    # Document frame with CSP meta tag
│   └── Assets/                  # css/ layer files, combined with their CSP hash at build time (StylesheetBundler)
│
├── Parsing/                     # Terraform plan JSON parsing
│   ├── TerraformPlan.cs         # Domain models (records)
│   ├── TerraformPlanParser.cs   # JSON → domain model
│   ├── TerraformPlanParseException.cs
│   ├── TerraformPlanReader.cs, TerraformPlanActionReader.cs, ResourceChangeReader.cs  # JSON → plan records
│   ├── TerraformPlanRecognizer.cs  # Plan without resource_changes or not a plan
│   ├── JsonBindingReader.cs, JsonRecordBinding.cs, JsonBindingPath.cs, JsonBindingError.cs, JsonTypeNames.cs  # Shared JSON binding (ADR-015)
│   ├── AttributePath.cs, AttributePathParser.cs, TerraformKeyPath.cs  # Structured paths & key escaping
│   ├── AttributePathReader.cs   # Read replace_paths and relevant attribute paths
│   └── ConfigurationReferenceResolver.cs  # Resolve configuration references
│
├── MarkdownGeneration/          # Core report model building and rendering
│   ├── ReportModel.cs           # Report data models
│   ├── MarkdownRenderer.cs      # C# rendering orchestration
│   ├── MarkdownRenderException.cs
│   ├── ReportModelBuilder.cs    # Transform domain → report model (staged orchestration)
│   ├── ReportModelBuilder.Build.cs
│   ├── ReportModelBuilder.ResourceChanges.cs
│   ├── ReportModelBuilder.CodeAnalysis.cs
│   ├── ReportModelBuilder.Summaries.cs
│   ├── ReportModelBuilder.ParentChildMerging.cs
│   ├── ReportModelBuilder.Outputs.cs
│   ├── ReportModelBuilder.Actions.cs, ReportModelBuilder.Deprecations.cs, ReportModelBuilder.Drift.cs
│   ├── ReportModelBuilder.PlanContext.cs, ReportModelBuilder.PlanContext.Matching.cs  # Inline dependency correlation
│   ├── TerraformActions.cs      # Canonical Terraform action names and symbols
│   ├── Stages/                  # Explicit report-generation stages
│   │   ├── IResourceChangeStage.cs, ResourceChangeStage.cs, ResourceChangeStage.Helpers.cs
│   │   ├── ResourceChangeStage.Importing.cs  # Import metadata extraction & identity masking
│   │   ├── ResourceChangeStage.Collections.cs, ResourceChangeStage.CollectionSensitivity.cs  # Primitive collection compaction and sensitive masking
│   │   ├── ResourceChangeStage.NamedLists.cs  # Element membership and order rows of name-matched lists (Feature 158)
│   │   ├── IAttributeFilteringStage.cs, AttributeFilteringStage.cs
│   │   ├── ISummaryEnrichmentStage.cs, SummaryEnrichmentStage.cs
│   │   ├── IDisplayFilteringStage.cs, DisplayFilteringStage.cs
│   │   └── IReportAssemblyStage.cs, ReportAssemblyStage.cs
│   ├── Rendering/               # Pure C# rendering pipeline
│   │   ├── IResourceRenderer.cs       # Renderer contract
│   │   ├── IRenderContext.cs          # Read-only rendering context
│   │   ├── RenderContext.cs           # Rendering state (options, icons, formatters)
│   │   ├── ResourceRendererRegistry.cs # Maps resource types to renderers
│   │   ├── MarkdownWriter.cs          # Stream-based markdown output builder
│   │   ├── ReportRenderer.cs          # Top-level orchestrator
│   │   ├── HeaderRenderer.cs          # Report header section
│   │   ├── SummaryRenderer.cs         # Summary section
│   │   ├── DefaultResourceRenderPolicy.cs  # Scenario heuristics for default rendering
│   │   ├── DefaultResourceRenderer.cs # Composable default renderer and fallback for unmapped attributes/types
│   │   ├── DefaultResourceRendererOptions.cs # Provider-neutral customization hooks for custom renderers (ADR-013)
│   │   ├── ChangeNotesRenderer.cs    # Notes on kept objects and reasons
│   │   ├── ChecksSectionRenderer.cs  # Failed checks
│   │   └── CodeAnalysisSectionRenderer.cs  # Code analysis section
│   ├── Models/                  # Core model interfaces and data types
│   │   ├── IResourceViewModelFactory.cs
│   │   ├── ResourceViewModelFactoryRegistry.cs
│   │   ├── ParentChildRelationship.cs
│   │   ├── IParentChildRelationshipRegistry.cs
│   │   ├── ParentChildRelationshipRegistry.cs
│   │   ├── ChildResourceRow.cs, ChildResourceGroup.cs, ChildTableColumn.cs
│   │   ├── RefactoringOperationModel.cs
│   │   ├── FormattedValue.cs, FormattedList.cs
│   │   └── CodeAnalysis*.cs     # Code analysis report models
│   ├── Summaries/               # Resource summary builders
│   │   ├── IResourceSummaryBuilder.cs
│   │   ├── ResourceSummaryBuilder.cs
│   │   ├── ResourceSummaryMappings.cs
│   │   └── ResourceSummaryPathFormatter.cs
│   ├── Helpers/                 # Core rendering helper functions
│   │   ├── JsonFlattener.cs     # JSON → flat key-value pairs
│   │   ├── ResourceSummaryHtmlBuilder.cs  # HTML summary generation
│   │   └── MarkdownHelpers/     # C# helper methods for markdown rendering
│   │       ├── DiffFormatting.cs, DiffArray.cs, DiffComputation.cs, DiffUtilities.cs
│   │       ├── LargeValues.cs, LargeValueSummary.cs
│   │       ├── SemanticFormatting.cs (+ .Registry, .Helpers, .Identity)
│   │       ├── ValueFormatting.cs, CodeFormatting.cs, Markdown.cs, Json.cs
│   │       ├── AttributeCollection.cs, CodeAnalysis.cs
│   │       └── AzApi.Metadata.cs
│   ├── Services/                # Service registries and abstractions
│   │   ├── ProviderRegistry.cs  # Explicit provider registration and contribution aggregation
│   │   ├── ProviderContributionSet.cs  # Aggregates optional provider capabilities
│   │   ├── ValueFormatterRegistry.cs  # Pattern-matched value formatting
│   │   ├── IconProviderRegistry.cs    # Pattern-matched icon resolution
│   │   ├── AttributeChangeFilterRegistry.cs  # Attribute change row suppression
│   │   ├── IAttributeChangeFilter.cs, AttributeChangeFilterContext.cs
│   │   ├── PatternMatchingRegistry.cs  # Generic specificity-based resolver
│   │   ├── IValueFormatter.cs, IIconProvider.cs
│   │   ├── IDisplayValueFormatter.cs  # Optional short display value (icon + name) for long identifiers
│   │   ├── FileBasedIconProvider.cs, StaticIconProvider.cs
│   │   ├── AzureResourceIdFormatter.cs
│   │   └── ServiceRegistrationException.cs
│
├── CodeAnalysis/                # Static code analysis integration (SARIF)
│   ├── CodeAnalysisLoader.cs    # Load and validate SARIF files from patterns
│   ├── SarifParser.cs           # Parse SARIF JSON format
│   ├── SarifDocumentReader.cs, SarifRunReader.cs, SarifResultReader.cs, SarifRuleMetadata.cs
│   ├── SeverityMapper.cs        # Map SARIF levels and metrics to severities
│   ├── CodeAnalysisModel.cs     # Analysis data models
│   ├── CodeAnalysisFailureEvaluator.cs  # Severity threshold evaluation
│   ├── ResourceMapper.cs        # Map findings to Terraform resources
│   └── WildcardExpander.cs      # Glob pattern matching
│
├── Diagnostics/                 # Debug and diagnostic support
│   ├── DiagnosticContext.cs     # Collects diagnostic events/state in debug mode
│   ├── IDiagnosticSink.cs       # Typed append-only diagnostics boundary
│   ├── DiagnosticReport.cs      # Immutable diagnostics snapshot for formatting
│   ├── DiagnosticMarkdownFormatter.cs  # Debug markdown rendering
│   ├── TemplateResolution.cs    # Template resolution tracking
│   ├── FailedResolution.cs      # Failed lookup details
│   ├── FailedResolutionType.cs  # Resolution error types
│   └── PrincipalLoadError.cs    # Principal mapping errors
│
├── Providers/                   # Provider-specific implementations (modular)
│   ├── Provider contract file   # Defines IProvider and optional provider capability interfaces
│   ├── AzApi/                   # AzApi provider (azapi_resource, azapi_update_resource)
│   ├── AzureAD/                 # Azure AD provider (azuread_*)
│   ├── AzureRM/                 # AzureRM provider (azurerm_*)
│   ├── AzureDevOps/             # AzureDevOps provider (azuredevops_*)
│   └── MsGraph/                 # Microsoft Graph provider (msgraph_resource, msgraph_update_resource)
│
├── RenderTargets/               # Platform-specific rendering (GitHub vs Azure DevOps)
│   ├── RenderTarget.cs          # Enum: GitHub, AzureDevOps
│   ├── IDiffFormatter.cs        # Diff formatting abstraction
│   ├── GitHubDiffFormatter.cs   # Simple diff format
│   └── AzureDevOpsDiffFormatter.cs  # Inline HTML diff format
│
├── Platforms/                   # Cloud platform utilities (Azure-specific, provider-agnostic)
│   └── Azure/
│       ├── IPrincipalMapper.cs, PrincipalMapper.cs, NullPrincipalMapper.cs
│       ├── AzureEntityMapper.cs # Map subscriptions/management groups/tenants
│       ├── AzureScopeParser.cs  # Parse Azure resource scopes
│       ├── IRoleDefinitionResolver.cs, AzureRoleDefinitionResolver.cs
│       ├── AzureRoleDefinitionMapper.Roles.cs  # AzureRoleDefinitionsRegistry (built-in roles)
│       ├── EnrichedAzureScopeFormatter.cs
│       ├── AzureMappingFileLoader.cs, AzureMappingFileParser.cs, PrincipalMappingFileReader.cs, MappingSectionReader.cs
│       ├── AzureValueFormatterRegistration.cs
│       ├── MarkdownHelpers.Azure.cs  # Azure-specific formatting helpers
│       ├── Identity/            # Entra catalogs, path hints and mapping file source (feature 147)
│       └── RoleAssignmentConditions/  # ABAC condition section (feature 159), free of Terraform names
│           ├── ConditionTokenizer.cs, ConditionParser.cs, ConditionSyntax.cs  # Parse to an AST
│           ├── DelegationConditionRecognizer.cs, DelegationCondition.cs        # Recognise the delegation pattern
│           ├── ConditionReferenceResolver.cs, ConditionReferenceKinds.cs       # Resolve role/principal GUIDs
│           ├── ConditionWarnings.cs, PrivilegedAzureRoles.cs, ConditionChangeList.cs
│           ├── ConditionInput.cs          # Provider-neutral input (before/after text, version, sensitivity)
│           ├── ConditionSectionBuilder.cs, ConditionSectionModel.cs, ConditionSummaryTableBuilder.cs
│           └── ConditionSectionRenderer.cs, ConditionCellFormatter.cs
│
├── CompositionRoot.cs           # Pure DI composition (no container)
├── Program.cs                   # Entry point
└── ProgramEntry.cs              # Main workflow orchestration
```

**Key Architectural Patterns:**
- **Provider Separation:** All Terraform provider-specific code (azapi, azuread, azurerm, azuredevops, msgraph) lives in dedicated `Providers/` folders with explicit registration via `IProvider` plus optional capability interfaces.
- **RenderTarget Separation:** Platform-specific rendering logic (GitHub vs Azure DevOps) moved to `RenderTargets/` with `IDiffFormatter` abstraction.
- **C# Renderer Dispatch:** `ResourceRendererRegistry` maps resource type strings to `IResourceRenderer` implementations; the provider-supplied renderers override `DefaultResourceRenderer`.
- **Explicit Registration:** No reflection-based discovery; all providers register explicitly through `ProviderRegistry`, which aggregates optional capabilities into `ProviderContributionSet` (AOT-compatible).
- **Staged Report Pipeline:** `ReportModelBuilder` orchestrates five dedicated stages: resource-change extraction (`ResourceChangeStage`), attribute filtering (`AttributeFilteringStage`), summary enrichment (`SummaryEnrichmentStage`), display filtering (`DisplayFilteringStage`), and report assembly (`ReportAssemblyStage`). Parent-child merging and code-analysis enrichment remain in `ReportModelBuilder`. Primitive collections are compacted inside `ResourceChangeStage` into one `CollectionChangeModel` per attribute, and collection drift is grouped per resource in `ReportModelBuilder` (PlanContext) and rendered by `CollectionDriftRenderer`. Lists of objects with unique `name` attributes are aligned by `NamedListAlignment` before the diff, so rows pair by name: each `AttributeChangeModel` has a name-keyed `Name` (display, identity, summary, drift) and an indexed `SourcePath` (formatters, filters, sensitivity, `after_unknown`), and `ResourceChangeModel.NamedElements` holds the element skeleton. `NamedElementTree` is built on demand from rows and elements after filtering and parent-child pruning; the generic table, the changed-attribute summary and the firewall policy rule collection group template consume it (Feature 158, ADR-012).
- **Sensitivity marks per state:** A value is hidden exactly in the state (before, after, drift, prior state) that marks it, so views read the marks of the state from which they read the value, at the position in that state. A value that is no longer sensitive is visible. One pass runs before every stage: `SensitivePlanMarks.Share` hides an older value that a newer state marks at the same attribute (`SensitiveSameValue`, list positions ignored), because it is a sensitive value now. Marks never go from an older to a newer state. `SensitivePriorState` and `SensitivePriorMarks` align the marks of `prior_state` and the changes, which describe the same moment, and `SensitiveChildMarks` does the same for a block or member in a parent and the child resource. `SecretVariableValues` applies the rule to Azure DevOps variables. JSON text in any attribute is compared value by value, also JSON text inside JSON text. `SensitiveTextMask` replaces the values that this hides with `(sensitive)` in the text itself, so every view shows the rest of it (feature 171). `SensitiveJsonText` names the exception, the AzApi payloads that are shown value by value: their marks are kept as a tree below the text, and views that show the text as one value treat it as marked when the tree has a mark (issue 174). Nothing of this runs with `--show-sensitive` (issue 173).
- **Sensitivity-safe raw state:** The generic attribute table masks values from the sensitivity maps. Code that reads state for display reads masked states instead: `ResourceChangeModel.MaskedBeforeJson` / `MaskedAfterJson`, `ResourceChangeModel.MaskedResourceChange(...)` for provider view model factories, and `ApplyViewModelContext.MaskedResourceChange` for summary factories. `SensitiveStateMasker` keeps the shape of the state and replaces every value that the state itself marks with an opaque token from `SensitiveValueTokens`; equal raw values of one resource share a token, so provider views still match rules by name and detect changes. `MarkdownWriter.Build`, the diff helpers and the debug section render tokens as `(sensitive)`, including the JSON-escaped form (`\uE000…\uE001`) a compact JSON value of a masked collection contains. A view that reads a typed value (boolean, number) gets a token string instead and shows `(sensitive)` for it (Azure DevOps block tables: `BuildDefinitionExtractors.MaskedTypedFields`). Views that move changed attributes from a single-sided section to the attribute table (AzApi tags and metadata, Azure DevOps headers, firewall rule collection headers) compare sensitive attributes on raw values (`AttributeChangeDetection`); the firewall policy collection heading compares the raw priority and action, and modified Azure DevOps variables give a changed masked extra attribute distinct tokens (`VariableExtrasMasking`), so a changed sensitive value never looks unchanged. Provider views, summaries, tag badges, AzApi metadata and parent-child rows therefore keep their customized layout and mask in place, never falling back to the default table because of sensitivity. A view may keep an attribute raw (`MaskedResourceChange("variable")`) only when it masks that attribute itself, as the Azure DevOps variable tables do through `VariableSensitivity` (issue 167, scope D, Maintainer decision 4).
- **Pure DI:** `CompositionRoot` wires all services without a DI container (ADR-006).
- **Code Analysis Integration:** SARIF-based static analysis results integrated into markdown reports.
- **Parent-Child Resource Merging:** Resources can be grouped hierarchically (e.g., NSG rules under NSG) via `ParentChildRelationshipRegistry`.
- **Registry Pattern:** Generic `PatternMatchingRegistry<T>` enables specificity-based resolution for value formatters and icon providers.

---

## 5. Building Block View

### 5.1 Level 1: System Overview

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart LR
    classDef componentNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    classDef utilNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    classDef providerNode fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    classDef analysisNode fill:#ef4444,stroke:#f87171,stroke-width:2px,color:#ffffff
    
    subgraph tfplan2md
        CLI[CLI]
        Parsing[Parsing]
        Reporting[Reporting<br/>review model]
        Markdown[Markdown<br/>Generation]
        Html[HTML<br/>Generation]
        Providers[Providers<br/>AzApi, AzureAD, AzureRM,<br/>AzureDevOps, MsGraph]
        RenderTargets[RenderTargets<br/>GitHub, Azure DevOps]
        CodeAnalysis[Code Analysis<br/>SARIF Integration]
        Platforms[Platform Utilities<br/>PrincipalMapper, etc.]
        Diagnostics[Diagnostics<br/>Debug Context]
        
        CLI --> Parsing
        CLI --> CodeAnalysis
        Parsing --> Markdown
        CodeAnalysis --> Markdown
        Markdown --> Reporting
        Html --> Reporting
        CLI --> Html
        Providers --> Reporting
        Markdown --> Providers
        Providers -.->|HTML views| Html
        Markdown --> RenderTargets
        CLI -.-> Platforms
        Markdown -.-> Platforms
        Providers -.-> Platforms
        CLI -.-> Diagnostics
    end
    
    class CLI,Parsing,Reporting,Markdown,Html componentNode
    class Providers,RenderTargets providerNode
    class Platforms,Diagnostics utilNode
    class CodeAnalysis analysisNode
```

### 5.2 Level 2: Component Details

#### 5.2.1 CLI Component

**Purpose:** Handle command-line interface interactions and orchestrate the conversion process.

**Responsibilities:**
- Parse command-line arguments
- Read input (stdin or file)
- Invoke parsing and rendering components
- Write output (stdout or file)
- Handle errors with user-friendly messages

**Key Classes:**
- `CliParser` - Parses arguments into `CliOptions`
- `HelpTextProvider` - Provides usage documentation
- `CliOptions` (record) - Parsed command-line options (input/output files, template path, render target, show-sensitive flag, debug mode, code analysis patterns, etc.)
- `CliParseException` - Exception for invalid arguments

#### 5.2.2 Parsing Component

**Purpose:** Parse Terraform plan JSON into strongly-typed domain models.

**Responsibilities:**
- Deserialize JSON using `System.Text.Json`
- Validate plan structure
- Extract resource changes, actions, attributes
- Handle before/after state, sensitive values, replace paths

**Key Classes:**
- `TerraformPlanParser` - Main parser
- `TerraformPlan` (record) - Root plan model (FormatVersion, TerraformVersion, ResourceChanges, Timestamp, Configuration, ActionInvocations, DeferredActionInvocations, ResourceDrift, RelevantAttributes, Applyable, Complete, Errored)
- `ResourceChange` (record) - Individual resource change (Address, Type, Change, ActionReason, PreviousAddress, Deposed); also reused for `resource_drift[]` entries
- `Change` (record) - Before/after/actions for a resource (with AfterUnknown, Importing (`id`, `identity`, `unknown`) support)
- `AttributePath` / `AttributePathParser` / `TerraformKeyPath` - Immutable structured path segments distinguishing nested properties, list indices, and literal/named map keys without delimiter collisions
- `ActionInvocation` (record) - A provider action invocation from `action_invocations[]` or `deferred_action_invocations[]` (Address, Type, Name, ProviderName, LifecycleActionTrigger, InvokeActionTrigger, ConfigValues, ConfigSensitive, ConfigUnknown)
- `LifecycleActionTrigger` (record) - Lifecycle-event trigger info (TriggeringResourceAddress, ActionTriggerEvent)
- `InvokeActionTrigger` (record) - Invoke-mode trigger info (TriggerAddress)
- `RelevantAttribute` (record) - An upstream dependency that influenced plan changes (Resource, Attribute)
- `ConfigurationDeprecationReader` - Helper that reads `deprecated` fields from `configuration.root_module.variables` and `.outputs` (with `JsonValueKind` guards for legacy primitive values)
- `TerraformPlanReader`, `TerraformPlanActionReader`, `ResourceChangeReader`, `AttributePathReader` - Read the plan records and attribute paths from JSON. A new property of a record needs an entry in its `JsonRecordBinding`
- `TerraformPlanRecognizer` - Gives a plan without `resource_changes` an empty list and rejects JSON that is not a plan
- `JsonBindingReader` - Shared, forward-only binding over `Utf8JsonReader`; also reads mapping files, icon rules and embedded tables. It tracks the JSON path and reports errors with the texts, paths and positions of the framework's serializer, which the binary does not contain ([ADR-015](adr-015-size-sensitive-framework-features.md))
- `ConfigurationReferenceResolver` - Resolves configuration references
- `TerraformPlanParseException` - Exception for parse errors

**Data Flow:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart LR
    classDef dataNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    classDef processNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    
    JSON[JSON string] --> Parser[TerraformPlanParser.Parse]
    Parser --> Plan[TerraformPlan<br/>immutable record]
    
    class JSON,Plan dataNode
    class Parser processNode
```

#### 5.2.3 MarkdownGeneration Component

**Purpose:** Transform parsed plans into markdown reports using pure C# rendering.

**Responsibilities:**
- Build report models from domain models
- Dispatch resource types to provider-specific C# renderers
- Handle sensitive value masking
- Generate summaries and statistics
- Format attributes for readability
- Resolve and apply resource-specific renderers

**Key Classes:**

| Class | Responsibility |
|-------|---------------|
| `ReportModelBuilder` | Transform `TerraformPlan` → `ReportModel`; partial class split across 12 files (`Build`, `ResourceChanges`, `CodeAnalysis`, `Summaries`, `ParentChildMerging`, `Outputs`, `Actions`, `Deprecations`, `Drift`, `PlanContext`, `PlanContext.Matching`), including `BuildPreferredAddressLookup` (live-before-deposed lookup) and attribute-traversal dependency matching |
| `ReportModel` | Data passed to rendering pipeline (terraform version, changes, summary, module groups, code analysis, refactoring operations, OtherActions, PlanStatus, DriftChanges, CollectionDrift, RelevantAttributes, HasActionableChanges) |
| `ResourceChangeModel` | Single resource change for rendering; includes precomputed summaries, child resources, code analysis findings, import/move/deposed metadata (`IsImported`, `Deposed`, `ModuleRelativeHeadingScope`, `AllChangesSuppressedByFilter`), Actions (inline action invocations) |
| `AttributeChangeModel` | Single attribute change; a primitive collection is one attribute whose `Collection` (`CollectionChangeModel`) holds its element diff |
| `CollectionChangeModel` | Element diff of one primitive collection: state per side, element occurrences with their statuses (unchanged, removed, added, moved, unknown), and order-change and unresolved flags |
| `CollectionDriftModel` | One collection drift entry per drifted resource, holding its changed collection paths |
| `CollectionDriftRenderer` | Renders collection drift entries inside the drift section as deltas only |
| `NamedListAlignment`, `NamedListQualifier`, `NamedListFlattener`, `NamedElementTree` | Decide which object lists are matched by `name` (Feature 158), flatten both plan sides into structured `AttributePath`-keyed entries preserving `JsonValueKind`, report order-only and scalar JSON type changes, and group rows into elements with status, visibility and display order for tables and summaries. `TerraformKeyPath` (Parsing) formats special key segments; `MarkdownHelpers.EscapeAttributePath` escapes keyed paths for Markdown |
| `PrimitiveCollectionDiffer`, `CollectionElementDiffer`, `CollectionValues` | Detect primitive collections in plan state, diff element occurrences (prefix/suffix trim, LCS, then key matching), and read element text and state. Element identity is the JSON kind plus raw text, so display names never take part in equality. Masked (sensitive) entries have no raw text in the diff: they get opaque tokens in `ResourceChangeStage` (`ResourceChangeStage.CollectionSensitivity.cs`, see section 8.1) |
| `SummaryModel` | Aggregated statistics (count by action, breakdown by type) |
| `MarkdownRenderer` | Orchestrate C# rendering pipeline; validate output is compatible with GitHub and Azure DevOps |
| `ReportRenderer` | Top-level renderer that calls `HeaderRenderer`, `SummaryRenderer`, and per-resource renderers; also renders drift, relevant-attributes, and other-actions sections |
| `ResourceRendererRegistry` | Dispatch resource types to provider-registered `IResourceRenderer` implementations |
| `DefaultResourceRenderer` | Fallback renderer for unmapped resource types; renders inline `🎬 Actions` block when resource has action invocations |
| `ActionInvocationSectionRenderer` | Generic renderer for a single action invocation (address, type, provider, trigger event / invoke indicator, masked config values); provider-agnostic |
| `MarkdownWriter` | Stream-based markdown output builder used by all renderers. `BeginResource` scopes the resource being rendered, and `ResourceHeading` writes headings inside a resource with `ModuleRelativeHeadingScope` (appending `(deposed <key>)` when deposed), so they stay unique within the module (MD024, [#706](https://github.com/oocx/tfplan2md/issues/706)) |
| `RenderContext` | Carries global rendering state (options, icons, formatters) through the rendering tree |
| `RenderTarget` (enum) | Target platform for rendering (GitHub, AzureDevOps); controls diff formatting and markdown features |
| `IResourceSummaryBuilder` / `ResourceSummaryBuilder` | Generate one-line summaries for resources |
| `RefactoringOperationModel` | Track terraform import and move operations |
| `ChildResourceGroup` / `ChildResourceRow` | Hierarchical child resource table data |
| `ParentChildRelationshipRegistry` | Register and resolve parent-child resource relationships |
| `ActionInvocationModel` | View model for a single action invocation (address, type, provider, trigger event, config values, deferred flag) |
| `OtherActionsModel` | View model for the `🎬 Other Actions` H2 section (invoke-mode actions and orphan lifecycle actions) |
| `PlanStatusModel` | View model for the plan-status banner (errored, applyable, complete flags) |
| `RelevantAttributeModel` | View model for a single entry in the Relevant Attributes table (resource address, attribute path) |
| `CodeAnalysisWarningModel` | Warning entry (file, line, message); extended with optional `Source` enum (`Sarif` / `PlanDeprecation`), `SubjectKind` (`variable` / `output`), and `SubjectName` to support multi-source warnings |

**Design Principle: Logic in Code, Not Renderers**

All complex logic (conditional formatting, data transformations, calculations) is implemented in C# and provided to renderers through:
- Rich model properties (precomputed values)
- Shared helper methods in `MarkdownHelpers/` and `Helpers/`
- Model builders that prepare data for rendering

This ensures renderers are focused on layout.

**Subdirectories:**

| Directory | Purpose |
|-----------|---------|
| `Rendering/` | Pure C# rendering pipeline: `IResourceRenderer`, `MarkdownWriter`, `ReportRenderer`, `DefaultResourceRenderer`, `ResourceRendererRegistry` |
| `Models/` | Core model types: view model factories, parent-child relationships, child resources, code analysis report models, formatted values |
| `Summaries/` | Resource summary generation: builders, mappings, path formatters |
| `Identity/` | Identity resolution (Feature 147): resolver, plan index, markers, legend and unresolved GUID collection (see section 8.4) |
| `Helpers/` | JSON flattening, HTML summary builder, and `MarkdownHelpers/` (C# helper methods) |
| `Services/` | Service registries: `ProviderRegistry`, `ProviderContributionSet`, `ValueFormatterRegistry`, `IconProviderRegistry`, `AttributeChangeFilterRegistry`, `PatternMatchingRegistry<T>` |

**Renderer Resolution Flow:**
1. Check `ResourceRendererRegistry` for a provider-registered C# renderer matching the resource type
2. Else, use `DefaultResourceRenderer` as fallback

**Data Flow:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart TD
    classDef dataNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    classDef processNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    
    Plan[TerraformPlan]
    Builder[ReportModelBuilder.Build]
    Model[ReportModel]
    Renderer[MarkdownRenderer.Render]
    Templates[� C# Renderers<br/>IResourceRenderer]
    Output[Markdown string]
    
    Plan --> Builder
    Builder --> Model
    Model --> Renderer
    Templates --> Renderer
    Renderer --> Output
    
    class Plan,Model,Templates,Output dataNode
    class Builder,Renderer processNode
```

#### 5.2.3.1 Report Model Structure

The `ReportModel` is the central data structure passed to the rendering pipeline. It contains all the data needed to render a complete Terraform plan report, organized hierarchically.

**Model Class Diagram:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
classDiagram
    class ReportModel {
        +string TerraformVersion
        +string FormatVersion
        +string TfPlan2MdVersion
        +string CommitHash
        +DateTimeOffset GeneratedAtUtc
        +bool HideMetadata
        +string? Timestamp
        +string? ReportTitle
        +IReadOnlyList~ResourceChangeModel~ Changes
        +IReadOnlyList~ModuleChangeGroup~ ModuleChanges
        +SummaryModel Summary
        +CodeAnalysisReportModel? CodeAnalysis
        +IReadOnlyList~RefactoringOperationModel~ RefactoringOperations
        +int FilteredResourceCount
        +bool HasActionableChanges
        +bool ShowUnchangedValues
        +RenderTarget RenderTarget
        +PlanStatusModel? PlanStatus
        +IReadOnlyList~ResourceChangeModel~ DriftChanges
        +IReadOnlyList~RelevantAttributeModel~ RelevantAttributes
        +OtherActionsModel? OtherActions
    }
    
    class ModuleChangeGroup {
        +string ModuleAddress
        +IReadOnlyList~ResourceChangeModel~ Changes
    }
    
    class SummaryModel {
        +ActionSummary ToAdd
        +ActionSummary ToChange
        +ActionSummary ToDestroy
        +ActionSummary ToReplace
        +ActionSummary ToReplaceKeep
        +ActionSummary ToForget
        +ActionSummary NoOp
        +int Total
    }
    
    class ActionSummary {
        +int Count
        +IReadOnlyList~ResourceTypeBreakdown~ Breakdown
    }
    
    class ResourceTypeBreakdown {
        +string Type
        +int Count
    }
    
    class ResourceChangeModel {
        +string Address
        +string? ModuleAddress
        +string Type
        +string Name
        +string ProviderName
        +string Action
        +string ActionSymbol
        +IReadOnlyList~AttributeChangeModel~ AttributeChanges
        +object? BeforeJson
        +object? AfterJson
        +IReadOnlyList~IReadOnlyList~object~~? ReplacePaths
        +string? Summary
        +string? SummaryHtml
        +string? ChangedAttributesSummary
        +string? TagsBadges
        +IReadOnlyList~ChildResourceGroup~? ChildResourceGroups
        +IReadOnlyList~CodeAnalysisFindingModel~? CodeAnalysisFindings
        +string? Deposed
        +string? ImportId
        +bool IsImported
        +bool IsImportUnknown
        +string? MovedFromAddress
        +bool IsRefactoringAlreadyApplied
        +bool AllChangesSuppressedByFilter
        +IReadOnlyList~ActionInvocationModel~ Actions
    }
    
    class AttributeChangeModel {
        +string Name
        +string? Before
        +string? After
        +bool IsSensitive
        +bool IsLarge
    }
    
    class RefactoringOperationModel {
        +string Operation
        +string Address
        +string ResourceType
        +string ResourceName
        +string Details
        +string? FormattedDetails
        +string Status
        +bool IsAlreadyApplied
    }
    
    class CodeAnalysisReportModel {
        +CodeAnalysisSummaryModel Summary
        +IReadOnlyList~CodeAnalysisModuleFindingsModel~ ModuleFindings
    }
    
    class RenderTarget {
        <<enumeration>>
        GitHub
        AzureDevOps
    }
    
    ReportModel "1" *-- "0..*" ResourceChangeModel : changes
    ReportModel "1" *-- "1..*" ModuleChangeGroup : module_changes
    ReportModel "1" *-- "1" SummaryModel : summary
    ReportModel "1" *-- "0..1" CodeAnalysisReportModel : code_analysis
    ReportModel "1" *-- "0..*" RefactoringOperationModel : refactoring_operations
    ModuleChangeGroup "1" *-- "0..*" ResourceChangeModel : changes
    SummaryModel "1" *-- "6" ActionSummary : action summaries
    ActionSummary "1" *-- "0..*" ResourceTypeBreakdown : breakdown
    ResourceChangeModel "1" *-- "0..*" AttributeChangeModel : attribute_changes
    
    style ReportModel fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    style ResourceChangeModel fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    style AttributeChangeModel fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    style SummaryModel fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    style ActionSummary fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    style ModuleChangeGroup fill:#f59e0b,stroke:#fbbf24,stroke-width:2px,color:#ffffff
    style RefactoringOperationModel fill:#f59e0b,stroke:#fbbf24,stroke-width:2px,color:#ffffff
    style CodeAnalysisReportModel fill:#ef4444,stroke:#f87171,stroke-width:2px,color:#ffffff
```

**Model Components:**

| Model Class | Purpose | Template Access |
|-------------|---------|-----------------|
| `ReportModel` | Root container for all report data | Direct properties: `terraform_version`, `summary`, `module_changes`, `code_analysis`, `refactoring_operations`, `plan_status`, `drift_changes`, `relevant_attributes`, `other_actions`, etc. |
| `ModuleChangeGroup` | Groups resources by Terraform module | Iterate via `module_changes`, access `module_address` and `changes` |
| `SummaryModel` | Aggregated statistics for the summary table | Access via `summary.to_add.count`, `summary.total`, etc. |
| `ActionSummary` | Per-action statistics with type breakdown | `count` for total, `breakdown` for per-type counts |
| `ResourceTypeBreakdown` | Count of resources per type for an action | `type` (resource type name), `count` (number) |
| `ResourceChangeModel` | Single resource with all change details | Full resource data including `child_resource_groups`, `code_analysis_findings`, `deposed`, `import_id`, `is_imported`, `moved_from_address`, `actions` |
| `AttributeChangeModel` | Single attribute's before/after values | `name`, `before`, `after`, `is_sensitive`, `is_large` |
| `RefactoringOperationModel` | Terraform import/move operations | `operation`, `address`, `details`, `formatted_details`, `status`, `is_already_applied` |
| `CodeAnalysisReportModel` | Code analysis results from SARIF | `summary` (counts by severity), `module_findings` (grouped by module) |
| `ActionInvocationModel` | Single action invocation (inline under resource) | `address`, `type`, `provider_name`, `trigger_event`, `is_deferred`, masked `config_values` |
| `OtherActionsModel` | `🎬 Other Actions` section data | `invoke_actions`, `lifecycle_orphan_actions` lists |
| `PlanStatusModel` | Plan-status banner data | `errored`, `applyable`, `complete` flags |
| `RelevantAttributeModel` | Single upstream dependency | `resource` (address), `attribute` (path) |

**Precomputed Properties:**

To keep templates simple, several properties are precomputed by `ReportModelBuilder`:

| Property | Computed From | Purpose |
|----------|---------------|---------|
| `ActionSymbol` | `Action` | Emoji symbol (➕, 🔄, ❌, ♻️) for the action |
| `Summary` | Resource state | One-line human-readable summary (e.g., "`example-rg` in `westeurope`") |
| `SummaryHtml` | Multiple fields | Rich HTML for `<summary>` elements with formatted values |
| `ChangedAttributesSummary` | `AttributeChanges` | Compact list of changed attributes (e.g., "2🔧 tags, location") |
| `TagsBadges` | Resource tags | Formatted tag badges for create/delete actions |
| `ChildResourceGroups` | Parent-child merging | Hierarchical child resource tables (e.g., NSG rules grouped under NSG) |
| `CodeAnalysisFindings` | SARIF results | Static analysis findings mapped to this resource |
| `Deposed` | `ResourceChange.Deposed` | Distinguishes `create_before_destroy` deposed predecessors in summaries and headings |
| `ImportId` / `IsImported` / `ImportIdentityDetails` / `IsImportUnknown` | Terraform `importing` | ID-based, identity-based (masked when sensitive), and unknown import details |
| `MovedFromAddress` | Previous address | Tracks resource moves/renames |

**Data Flow from Terraform Plan to Model:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart LR
    classDef inputNode fill:#ef4444,stroke:#f87171,stroke-width:2px,color:#ffffff
    classDef processNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    classDef outputNode fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    
    subgraph Input["Terraform Plan JSON"]
        RC[resource_changes]
        TV[terraform_version]
        FV[format_version]
    end
    
    subgraph Processing["ReportModelBuilder"]
        DA[Determine Actions]
        BA[Build Attributes]
        MS[Mask Sensitive]
        GS[Generate Summaries]
        GM[Group by Module]
        CS[Compute Statistics]
    end
    
    subgraph Output["ReportModel"]
        Changes[Changes]
        ModuleChanges[ModuleChanges]
        Summary[Summary]
    end
    
    RC --> DA
    DA --> BA
    BA --> MS
    MS --> GS
    GS --> Changes
    RC --> GM
    GM --> ModuleChanges
    DA --> CS
    CS --> Summary
    
    class RC,TV,FV inputNode
    class DA,BA,MS,GS,GM,CS processNode
    class Changes,ModuleChanges,Summary outputNode
```

#### 5.2.4 Providers Component

**Purpose:** Encapsulate Terraform provider-specific logic (renderers, helpers, view models) in dedicated modules.

**Responsibilities:**
- Register provider-specific C# resource renderers
- Register provider-specific resource view model factories
- Register value formatters, icon providers, parent-child relationships
- Keep provider-specific concerns isolated and modular

**Architecture:**

Each provider is a self-contained module implementing the core `IProvider` contract and only the optional capability interfaces it needs:

```csharp
public interface IProvider
{
    string ProviderName { get; }
    string TemplateResourcePrefix { get; }
    void RegisterFactories(IResourceViewModelFactoryRegistry registry);
}

public interface IValueFormatterProvider
{
    void RegisterValueFormatters(ValueFormatterRegistry registry);
}

public interface IIconRegistrationProvider
{
    void RegisterIconProviders(IconProviderRegistry registry);
}

public interface IParentChildRelationshipProvider
{
    void RegisterParentChildRelationships(IParentChildRelationshipRegistry registry);
}

public interface IAttributeChangeFilterProvider
{
    void RegisterAttributeChangeFilters(AttributeChangeFilterRegistry registry);
}

public interface IPostMergeCallbackProvider
{
    void RegisterPostMergeCallbacks(ReportModelBuilder builder);
}

public interface IResourceRendererProvider
{
    void RegisterResourceRenderers(ResourceRendererRegistry registry);
}
```

**Provider Registration:**

Providers are explicitly registered in `ProviderRegistry` at application startup (no reflection, AOT-compatible), then folded into a `ProviderContributionSet` that creates the concrete registries used by the pipeline:

```csharp
var providerRegistry = new ProviderRegistry();
providerRegistry.RegisterProvider(new AzApiModule());
providerRegistry.RegisterProvider(new AzureADModule());
providerRegistry.RegisterProvider(new AzureRMModule(...));
providerRegistry.RegisterProvider(new AzureDevOpsModule(...));
providerRegistry.RegisterProvider(new MsGraphModule());

var contributions = providerRegistry.CreateContributionSet();
```

**Current Providers:**

| Provider | Namespace | Resources | Key Features |
|----------|-----------|-----------|--------------|
| **AzApi** | `Oocx.TfPlan2Md.Providers.AzApi` | `azapi_resource`, `azapi_update_resource` | JSON flattening, API documentation links, grouped property rendering |
| **AzureAD** | `Oocx.TfPlan2Md.Providers.AzureAD` | `azuread_user`, `azuread_group`, `azuread_group_member`, `azuread_service_principal`, `azuread_invitation` | Group member extraction, user/group summaries |
| **AzureRM** | `Oocx.TfPlan2Md.Providers.AzureRM` | `azurerm_*` (firewall, NSG, role assignments, APIM, DNS, etc.) | Semantic diffs, parent-child grouping, role definition mapping |
| **AzureDevOps** | `Oocx.TfPlan2Md.Providers.AzureDevOps` | `azuredevops_build_definition`, `azuredevops_variable_group`, `azuredevops_group`, `azuredevops_user_entitlement`, `azuredevops_project` | Build definition tables, variable group templates, descriptor formatting |
| **MsGraph** | `Oocx.TfPlan2Md.Providers.MsGraph` | `msgraph_resource`, `msgraph_update_resource` | Generic resource identities, provider settings presentation |

**Provider Structure (Example: AzureRM):**

```
Providers/AzureRM/
├── AzureRMModule.cs              # IProvider implementation + optional capabilities
├── Models/                       # View models and factories
│   ├── FirewallNetworkRuleCollectionMapper.cs
│   ├── FirewallApplicationRuleCollectionMapper.cs
│   ├── FirewallPolicyRuleCollectionGroup*.cs, FirewallPolicyRule*.cs  # T1 template view model, cells, known-after-apply labels (Feature 158)
│   ├── NetworkSecurityGroupMapper.cs
│   ├── RoleAssignmentMapper.cs
│   ├── RoleAssignmentConditionInput.cs  # Extracts the ABAC condition for the condition section (Feature 159)
│   ├── PimEligibleRoleAssignmentFactory.cs
│   ├── RoleManagementPolicyFactory.cs
│   ├── AzureRMApimSubresourceFactory.cs
│   └── AzureRMPrivateDnsARecordFactory.cs
├── RowExtractors/                # Child resource row extraction
│   ├── AzureRmDnsRecordRowExtractor.cs
│   ├── AzureRmNetworkSecurityRuleRowExtractor.cs
│   ├── AzureRmRouteRowExtractor.cs
│   └── AzureRmSubnetRowExtractor.cs
├── Formatters/                   # Value formatters
│   ├── RoleDefinitionFormatter.cs
│   └── PrincipalIdFormatter.cs
├── Registration/                 # Factory/formatter/icon registration
│   ├── AzureRmFactoryRegistration.cs
│   ├── AzureRmValueFormatterRegistration.cs
│   └── AzureRmIconProviderRegistration.cs
└── Renderers/                    # C# renderers for azurerm_* resources
    └── AzureRmResourceRenderers.cs
```

**C# Renderer Dispatch:**

`ResourceRendererRegistry` resolves the `IResourceRenderer` for a given resource type. If no provider renderer matches, `DefaultResourceRenderer` is used as fallback.

**Adding a New Provider:**

See [src/Oocx.TfPlan2Md/Providers/README.md](../../src/Oocx.TfPlan2Md/Providers/README.md) for guidance on adding new providers.

---

#### 5.2.5 RenderTargets Component

**Purpose:** Platform-specific rendering logic for GitHub vs Azure DevOps PR comments.

**Responsibilities:**
- Format diffs according to platform markdown capabilities
- Provide platform-specific formatting (simple diff for GitHub, inline diff for Azure DevOps)
- Abstract platform differences from core rendering logic

**Architecture:**

The `IDiffFormatter` interface abstracts platform-specific diff formatting:

```csharp
public interface IDiffFormatter
{
    string FormatDiff(string before, string after);
}
```

**Current Implementations:**

| Implementation | Target Platform | Diff Format |
|----------------|-----------------|-------------|
| `GitHubDiffFormatter` | GitHub PR comments | **Simple Diff**: Separate before/after blocks with `-` and `+` prefixes |
| `AzureDevOpsDiffFormatter` | Azure DevOps PR comments | **Inline Diff**: Strikethrough for before, green for after in single line |

**CLI Integration:**

Users select the render target via `--render-target` flag:

```bash
tfplan2md plan.json --render-target github      # Use simple diff format
tfplan2md plan.json --render-target azuredevops # Use inline diff format (alias: azdo)
tfplan2md plan.json --render-target bitbucket   # Use markdown-only simple diff for Bitbucket comments
```

The selected `IDiffFormatter` is injected into the rendering context and used by C# renderers via the `FormatDiff` helper.
The Bitbucket target reuses the simple diff formatter and applies a final markdown cleanup pass to remove HTML that Bitbucket comments do not render.

**Design Rationale:**

GitHub and Azure DevOps have different markdown rendering capabilities:
- **GitHub**: No strikethrough support in code blocks → use separate before/after blocks
- **Azure DevOps**: Full HTML support in markdown → use inline strikethrough for compact diffs

See [ADR-005: RenderTarget Abstraction](adr-005-render-target-abstraction.md) for details (if created).

---

#### 5.2.6 Platform Utilities Component

**Purpose:** Cloud platform utilities (Azure-specific, provider-agnostic).

**Responsibilities:**
- Map Azure principal IDs to human-readable names
- Map Azure subscription, management group, and tenant IDs to display names
- Parse and format Azure resource scopes
- Map Azure role definition IDs to names
- Provide enriched scope formatting with display names

**Key Classes:**

| Class | Responsibility |
|-------|---------------|
| `IPrincipalMapper` / `PrincipalMapper` | Load and resolve principal ID mappings from JSON file |
| `NullPrincipalMapper` | No-op implementation when no mapping file provided |
| `AzureEntityMapper` | Map subscriptions, management groups, and tenants to display names |
| `AzureScopeParser` | Parse Azure resource scope strings into structured data |
| `EnrichedAzureScopeFormatter` | Format scopes with human-readable display names |
| `IRoleDefinitionResolver` / `AzureRoleDefinitionResolver` | Run-scoped resolver for Azure role definition IDs; supports built-in and custom role definitions |
| `AzureRoleDefinitionsRegistry` | Static registry of Azure built-in role definitions (immutable, in `AzureRoleDefinitionMapper.Roles.cs`) |
| `AzureMappingFileLoader` / `AzureMappingFileParser` | Load and parse principal mapping JSON files; `PrincipalMappingFileReader` reads the nested and the flat form, `MappingSectionReader` accepts object-map and array sections |
| `Identity/MappingFileIdentitySource`, `Identity/EntraBuiltInIdentitySource` | Mapping file sections and built-in catalogs as sources for the identity resolver |
| `Identity/EntraPathHints`, `Identity/EntraWellKnownIdentities`, `Identity/EntraIdentityCatalogs` | Attribute path hints, Conditional Access keywords and authentication strengths, and the embedded Microsoft Entra role and first-party application catalogs |
| `MarkdownHelpers.Azure` | Azure-specific formatting helper methods |

**Note:** This component is Azure-specific but not Terraform provider-specific. It is used by both AzApi and AzureRM providers.

---

#### 5.2.7 CodeAnalysis Component

**Purpose:** Integrate static code analysis results (SARIF format) into Terraform plan reports.

**Responsibilities:**
- Parse SARIF (Static Analysis Results Interchange Format) JSON files
- Map code analysis findings to Terraform resources
- Evaluate severity thresholds for build failure decisions
- Expand wildcard patterns for file matching

**Key Classes:**

| Class | Responsibility |
|-------|---------------|
| `CodeAnalysisLoader` | Load and process SARIF files from glob patterns and explicit paths with OS-appropriate path deduplication, reporting missing explicit files and invalid directories as `CodeAnalysisWarning`s |
| `SarifParser` | Parse SARIF JSON into domain models |
| `SarifDocumentReader` / `SarifRunReader` / `SarifResultReader` / `SarifRuleMetadata` | Layered SARIF reading chain enforcing valid `runs` / `tool.driver` structure and resolving `defaultConfiguration.level` via `ruleIndex` / `ruleId` for `fail` (or omitted-`kind`) results while defaulting non-`fail` kinds to `none` |
| `CodeAnalysisModel` | Root model containing tools and findings |
| `CodeAnalysisTool` / `CodeAnalysisFinding` / `CodeAnalysisLocation` | SARIF data models |
| `CodeAnalysisFailureEvaluator` | Count findings at/above severity threshold |
| `ResourceMapper` | Map SARIF findings to Terraform resource changes |
| `WildcardExpander` | Expand glob patterns for SARIF file discovery |
| `CodeAnalysisInput` | Input record (model, warnings, minimum level, fail-on level) |
| `CodeAnalysisWarningModel` | Warning entry extended (Feature 130) with optional `Source` enum (`Sarif` / `PlanDeprecation`), `SubjectKind`, and `SubjectName` to carry both SARIF parse warnings and plan deprecation warnings through the same pipeline |

**Data Flow:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart LR
    classDef dataNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    classDef processNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    
    SARIF[SARIF JSON files] --> Loader[CodeAnalysisLoader]
    Loader --> Parser[SarifParser]
    Parser --> Model[CodeAnalysisModel]
    Model --> Mapper[ResourceMapper]
    Mapper --> Findings[Mapped Findings<br/>per resource]
    
    class SARIF,Model,Findings dataNode
    class Loader,Parser,Mapper processNode
```

---

#### 5.2.8 Diagnostics Component

**Purpose:** Provide debug-mode diagnostic information for troubleshooting template resolution and principal mapping.

**Responsibilities:**
- Track template resolution decisions in debug mode
- Record failed principal/subscription/management group lookups
- Record principal mapping file load errors
- Provide diagnostic output for `--debug` flag

**Key Classes:**

| Class | Responsibility |
|-------|---------------|
| `DiagnosticContext` | Central diagnostic collector; active only in `--debug` mode; implements `IDiagnosticSink` |
| `IDiagnosticSink` | Typed append-only boundary for recording diagnostic events during a run |
| `DiagnosticReport` (record) | Immutable snapshot of collected diagnostics; passed to the formatter |
| `DiagnosticMarkdownFormatter` | Renders a `DiagnosticReport` snapshot as a debug markdown section |
| `TemplateResolution` (record) | Tracks which template was selected for a resource type |
| `FailedResolution` (record) | Records failed lookup details (what was searched, where) |
| `FailedResolutionType` (enum) | Type of failed resolution: Principal, Subscription, ManagementGroup, Tenant |
| `PrincipalLoadError` (record) | Records principal mapping file or parse errors |

---

#### 5.2.9 Reporting and HtmlGeneration Components (2.0 pre-release)

**Purpose:** Share one review model between two independent renderers, and write the HTML report from it.

**Responsibilities:**

- `Reporting` holds what both formats need and contains no markup: the review model, sensitive-value masking, identity
  resolution, drift, line and word diffs, neutral table and payload models, and structured display values
- `HtmlGeneration` writes one self-contained document: sections, resource cards, diffs, popovers, stylesheet and script

**Key Classes:**

- `HtmlReportRenderer` - Writes the document frame, the CSP meta tag and the sections
- `HtmlWriter` - The only way to write HTML. Text and attributes are always encoded; raw content is allowed only for the
  embedded assets
- `HtmlReportContext` - Element ids, filters, popovers and large values of one report
- `IHtmlResourceView` - A provider's HTML view for a resource type (`Providers/*/Html`); rows that a view does not show
  stay in the generic attribute table
- `HtmlViewOptions`, `HtmlInsights` - Which switchable views are on, and what the providers add to them
  (`IHtmlInsightProvider`): value explanations (`IValueExplainer`) and preview lists (`PreviewRelation`)
- `PlanResourceIndex` - Finds the resource of the plan that an ID, a reference or an attribute belongs to
- `NetworkNames`, `NetworkIndex` (`Reporting/Networks`) - Find the name of a network or an address. Names come from the resources that
  the providers read (`INetworkOwnerProvider`) and from the mapping file (`Platforms/Azure/NetworkMappingFile`). The HTML renderer adds
  them to its display parts; the markdown renderer adds them to the finished text of a resource (`NetworkNameInserter`)
- `DisplayValue`, `IValueDisplayFormatter` - Formatted values as parts (text, code, identity), which each renderer turns
  into its own markup

**Rules:**

- `Reporting` depends on neither renderer, and the two renderers do not depend on each other. `ReportingBoundaryTests`
  enforces this.
- Values are masked before rendering, and `--show-sensitive` is rejected with HTML output, so a secret cannot reach
  the file.
- The report makes no requests. Its CSP denies everything except the hashes of the embedded stylesheet and script. The
  only external link is the Microsoft Learn documentation of an azapi type.
- Every fact is in the HTML; interactivity uses CSS and declarative HTML, and JavaScript only adds search, copying,
  keyboard navigation and the state of Expand all.

The design is described in [features/171-html-output/architecture.md](features/171-html-output/architecture.md).

#### 5.2.10 Composition and Entry Point

**Purpose:** Wire all services together and orchestrate the main execution flow.

**Key Classes:**

| Class | Responsibility |
|-------|---------------|
| `Program` | Minimal entry point; delegates to `ProgramEntry.RunOnWorkerThread`, which runs the synchronous `ProgramEntry.Run` on a dedicated 16 MB thread. musl NativeAOT builds (the Docker image) report a wrong main-thread stack size, which made runtime stack guards fail ([#715](https://github.com/oocx/tfplan2md/issues/715)) |
| `ProgramEntry` | Main workflow orchestration: parse CLI → compose services → read input → parse plan → build model → render markdown |
| `CompositionRoot` | Pure DI composition root; creates and wires all services without a DI container |
| `ApplicationServices` (record) | Holds fully-composed services: `Parser`, `ModelBuilder`, `Renderer`, `DiagnosticContext`, `CodeAnalysisInput` |

**Composition Flow:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart TD
    classDef entryNode fill:#f59e0b,stroke:#fbbf24,stroke-width:3px,color:#ffffff
    classDef compNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    classDef serviceNode fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    
    Entry[Program.cs<br/>Entry Point] --> PEntry[ProgramEntry<br/>RunOnWorkerThread]
    PEntry --> CliParse[Parse CLI args]
    CliParse --> Compose[CompositionRoot<br/>Compose Services]
    
    subgraph CompositionRoot["Pure DI Composition"]
        Compose --> Registries[Create Registries<br/>ValueFormatter, Icon,<br/>ResourceModelMapper]
        Registries --> Providers[Register Providers<br/>AzApi, AzureAD, AzureRM,<br/>AzureDevOps, MsGraph]
        Providers --> Services[Create Services<br/>Parser, Builder, Renderer]
        Services --> AppSvc[ApplicationServices<br/>record]
    end
    
    AppSvc --> Workflow[Execute Workflow<br/>Parse → Build → Render]
    
    class Entry entryNode
    class PEntry,CliParse entryNode
    class Compose,Registries,Providers,Services compNode
    class AppSvc,Workflow serviceNode
```

---

## 6. Runtime View

### 6.1 Standard Execution Flow

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif', 'actorBkg':'#f59e0b', 'actorBorder':'#fbbf24', 'actorTextColor':'#ffffff', 'noteBkgColor':'#8b5cf6', 'noteBorderColor':'#a78bfa'}}}%%
sequenceDiagram
    actor User
    participant Entry as ProgramEntry
    participant Parser as CliParser
    participant DI as CompositionRoot
    participant TFParser as TerraformPlanParser
    participant Builder as ReportModelBuilder
    participant Renderer as MarkdownRenderer
    participant Output
    
    User->>Entry: terraform show -json plan.tfplan | tfplan2md
    Entry->>Parser: Parse(args)
    Parser-->>Entry: CliOptions
    Entry->>DI: Compose(options)
    Note over DI: • Create registries<br/>• Register providers<br/>• Wire services
    DI-->>Entry: ApplicationServices
    Entry->>Entry: Read input JSON<br/>(stdin or file)
    Entry->>TFParser: Parse(json)
    TFParser-->>Entry: TerraformPlan
    Entry->>Builder: Build(plan)
    Note over Builder: • Determine actions<br/>• Build attribute changes<br/>• Generate summaries<br/>• Group by module<br/>• Merge parent-child<br/>• Map code analysis
    Builder-->>Entry: ReportModel
    Entry->>Renderer: Render(model)
    Note over Renderer: • Resolve renderer<br/>• Apply C# renderer<br/>• Normalize output
    Renderer-->>Entry: Markdown string
    Entry->>Output: Write to stdout or file
```

### 6.2 Renderer Resolution Sequence

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart TD
    classDef startNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    classDef processNode fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    classDef decisionNode fill:#f59e0b,stroke:#fbbf24,stroke-width:3px,color:#ffffff
    classDef endNode fill:#10b981,stroke:#34d399,stroke-width:3px,color:#ffffff
    
    Start[Render resource:<br/>azurerm_firewall_network_rule_collection]
    Lookup[Look up in ResourceRendererRegistry<br/>by resource type string]
    Found{Registered<br/>renderer found?}
    ApplySpecific[✅ Apply resource-specific C# renderer]
    ApplyDefault[📋 Fallback to DefaultResourceRenderer]
    
    Start --> Lookup
    Lookup --> Found
    Found -->|Yes| ApplySpecific
    Found -->|No| ApplyDefault
    
    class Start startNode
    class Lookup processNode
    class Found decisionNode
    class ApplySpecific,ApplyDefault endNode
```

### 6.3 Error Handling Flow

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart TD
    classDef errorNode fill:#ef4444,stroke:#f87171,stroke-width:3px,color:#ffffff
    classDef outputNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    
    Exception[⚠️ Exception occurs]
    ParseEx[TerraformPlanParseException]
    RenderEx[MarkdownRenderException]
    CliEx[CliParseException]
    GenericEx[Generic Exception]
    
    ParseOut["❌ Error: &lt;message&gt;<br/>Exit code 1"]
    RenderOut["❌ Error: &lt;message&gt;<br/>Exit code 1"]
    CliOut["❌ Error: &lt;message&gt;<br/>Use --help for usage information.<br/>Exit code 1"]
    GenericOut["❌ Unexpected error: &lt;message&gt;<br/>Exit code 1"]
    
    Exception --> ParseEx
    Exception --> RenderEx
    Exception --> CliEx
    Exception --> GenericEx
    
    ParseEx --> ParseOut
    RenderEx --> RenderOut
    CliEx --> CliOut
    GenericEx --> GenericOut
    
    class Exception,ParseEx,RenderEx,CliEx,GenericEx errorNode
    class ParseOut,RenderOut,CliOut,GenericOut outputNode
```

---

## 7. Deployment View

### 7.1 Docker Deployment

**Multi-Stage Build (architecture-specific):**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart TD
    classDef buildNode fill:#3b82f6,stroke:#60a5fa,stroke-width:2px,color:#ffffff
    classDef baseNode fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    classDef runtimeNode fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    
    subgraph BuildX["🔨 BuildKit target-platform stages"]
        B1[AMD64: Alpine SDK + native toolchain]
        B2[AMD64: NativeAOT linux-musl-x64 publish]
        B3[ARM64: BUILDPLATFORM Alpine SDK]
        B4[ARM64: cross-publish self-contained linux-musl-arm64<br/>PublishAot=false]
        B1 --> B2
        B3 --> B4
    end

    subgraph RuntimeAmd64["🐳 AMD64 Runtime (FROM scratch)"]
        RA1[Static NativeAOT executable<br/>non-root UID 1654]
    end

    subgraph RuntimeArm64["🐳 ARM64 Runtime (pinned runtime-deps:11.0-alpine)"]
        RB1[Complete self-contained managed publish<br/>non-root UID 1654]
    end

    Smoke[✅ Target-stage startup smoke: /app/tfplan2md --help]
    B2 -->|copy executable| RuntimeAmd64
    B4 -->|copy publish directory| RuntimeArm64
    RuntimeAmd64 --> Smoke
    RuntimeArm64 --> Smoke
    Smoke --> Entry[▶️ Same ENTRYPOINT: /app/tfplan2md]

    class B1,B2,B3,B4 buildNode
    class RuntimeAmd64,RuntimeArm64 baseNode
    class Smoke,Entry runtimeNode
```

**Usage Patterns:**

| Pattern | Command |
|---------|---------|
| **From stdin** | `terraform show -json plan.tfplan \| docker run -i oocx/tfplan2md` |
| **From file** | `docker run -v $(pwd):/data oocx/tfplan2md /data/plan.json` |
| **With output file** | `docker run -i -v $(pwd):/data oocx/tfplan2md --output /data/plan.md < plan.json` |
| **Summary template** | `docker run -v $(pwd):/data oocx/tfplan2md --template summary /data/plan.json` |

### 7.2 CI/CD Integration

**GitHub Actions Example:**

```yaml
- name: Generate Terraform Plan Report
  run: |
    terraform show -json plan.tfplan | \
      docker run -i oocx/tfplan2md --output plan.md
    
- name: Post to PR
  uses: actions/github-script@v6
  with:
    script: |
      const fs = require('fs');
      const markdown = fs.readFileSync('plan.md', 'utf8');
      github.rest.issues.createComment({
        issue_number: context.issue.number,
        owner: context.repo.owner,
        repo: context.repo.repo,
        body: markdown
      });
```

**Azure DevOps Example:**

```yaml
- task: Docker@2
  displayName: 'Generate Plan Report'
  inputs:
    command: run
    arguments: '-i -v $(Pipeline.Workspace):/data oocx/tfplan2md /data/plan.json --output /data/plan.md'

- task: PublishPipelineArtifact@1
  inputs:
    targetPath: '$(Pipeline.Workspace)/plan.md'
    artifact: 'terraform-plan-report'
```

### 7.3 Distribution Channels

| Channel | Artifact | Tag Strategy |
|---------|----------|-------------|
| **Docker Hub** | `oocx/tfplan2md` | `latest`, `v1`, `v1.2`, `v1.2.3` |
| **GitHub Releases** | NativeAOT binary (`tfplan2md_<version>_linux_x64.tar.gz`), SHA256SUMS | `v1.2.3` |

**NativeAOT Binary Distribution (ADR-008):**

Pre-built self-contained binaries are published as GitHub Release assets:
- **Platform:** Linux x64 (glibc) — Phase 1
- **Format:** `.tar.gz` archive with SHA256 checksums
- **Size:** 1.9 MB (packed with UPX, [ADR-011](adr-011-upx-binary-compression.md))
- **Requirements:** No .NET runtime needed (fully self-contained)

Future phases will add ARM64, macOS, and Windows binaries.

---

## 8. Cross-Cutting Concepts

### 8.1 Security

**Sensitive Value Handling:**
- Default behavior: mask all sensitive values as `(sensitive)`
- Opt-in via `--show-sensitive` flag
- Sensitivity determined by Terraform's `before_sensitive` and `after_sensitive` flags (`SensitivityHelper` walks every structured ancestor segment including multi-dimensional nested lists and quoted literal map keys, and `ResourceChangeStage.Importing` masks sensitive `importing.identity` attributes/objects as `(sensitive)`)
- Masking applied after comparison (to detect actual changes). Primitive collections are the exception: `ResourceChangeStage` masks sensitive entries before the element diff and gives each masked entry an opaque comparison token, so a masked value is compared only with masked values and never reaches the model (Feature 148, `docs/features/148-compact-collection-diffs/architecture.md` section 5a)
- Render safety rule: render contexts must receive masked-by-default JSON unless `--show-sensitive` is enabled (ADR-009)

**Container Security:**
- AMD64 uses a scratch-based image (no OS, no shell, no package manager) with a static NativeAOT executable
- ARM64 uses pinned Alpine runtime dependencies for the managed self-contained apphost
- Both variants run as non-root UID 1654 and have no application network dependency; only the AMD64 `scratch` image has no shell or package manager
- No network calls required
- Regular Dependabot updates for vulnerabilities

### 8.2 Testing Strategy

**Test Pyramid:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
graph TB
    subgraph " "
        UAT["🧪 UAT<br/><br/>Manual testing in real<br/>GitHub/Azure DevOps PRs"]
        Snapshot["📸 Snapshot/Fuzz<br/><br/>Golden file tests for markdown output"]
        Integration["🔗 Integration<br/><br/>Docker tests, markdown lint validation"]
        Unit["⚙️ Unit<br/><br/>Parsing, rendering, CLI, helpers"]
    end
    
    Unit -.-> Integration
    Integration -.-> Snapshot
    Snapshot -.-> UAT
    
    classDef uatStyle fill:#8b5cf6,stroke:#a78bfa,stroke-width:3px,color:#ffffff
    classDef snapshotStyle fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    classDef integrationStyle fill:#10b981,stroke:#34d399,stroke-width:3px,color:#ffffff
    classDef unitStyle fill:#06b6d4,stroke:#22d3ee,stroke-width:3px,color:#ffffff
    
    class UAT uatStyle
    class Snapshot snapshotStyle
    class Integration integrationStyle
    class Unit unitStyle
```

**Test Categories:**

| Category | Framework | Purpose |
|----------|-----------|---------|
| **Unit Tests** | TUnit | Test individual components in isolation |
| **Integration Tests** | TUnit + Docker | Test Docker container end-to-end; target-stage `--help` smoke checks startup |
| **Snapshot Tests** | TUnit + Golden files | Detect unexpected markdown changes |
| **Invariant Tests** | TUnit + Markdig | Verify markdown always follows rules |
| **Fuzz Tests** | TUnit + Theory | Test with random/edge-case inputs |
| **Architecture Tests** | TUnit + NetArchTest.Rules | Verify layer boundaries and dependency rules |
| **Lint Tests** | markdownlint-cli2 in Docker | Validate markdown quality |
| **UAT** | Manual in GitHub/Azure DevOps PRs | Validate real-world rendering |

**Quality Gates:**
- All tests must pass before merge
- Markdown output must pass `markdownlint-cli2`
- Code format must pass `dotnet format --verify-no-changes`
- Pre-commit hooks enforce format and build

### 8.3 Markdown Quality

**Validation Layers:**

1. **Generation Time:**
   - Escape special characters in table cells (pipes, newlines)
   - Convert newlines to `<br/>` tags
   - Balance HTML tags (`<details>`, `<summary>`)
   - Proper heading hierarchy (H1 for title, H2 for sections, H3 for modules, H4 for resources)
   - Ensure compatibility with both GitHub and Azure DevOps markdown renderers

2. **Test Time:**
   - Parse all tables with Markdig
   - Verify no consecutive blank lines (MD012)
   - Verify no blank lines between table rows
   - Verify no raw newlines in table cells
   - Snapshot tests detect unexpected changes

3. **CI Time:**
   - Run `markdownlint-cli2` on comprehensive demo output
   - Fail build if markdown is invalid

4. **UAT Time:**
   - Post markdown to real GitHub and Azure DevOps PR comments (primary target platforms)
   - Manual review of rendering in both environments
   - Validate compatibility with both platforms' markdown parsers

**Platform-Specific Rendering Adjustments:**

*Azure DevOps Inline Diff Alignment:*

Azure DevOps markdown tables misalign inline code elements with default `display:inline-block` styling. To ensure proper vertical alignment of remove/add diff rows in table cells, inline diffs use block-level code elements:

```html
<code style="display:block; white-space:normal; padding:0; margin:0;">
  <!-- diff content -->
</code>
```

The `WrapInlineDiffCode` helper in `CodeFormatting.cs` applies this specialized styling, distinct from the standard `WrapInlineCode` used for non-diff values. This ensures character-level highlighting and semantic icons remain visible while maintaining proper cell alignment in both GitHub and Azure DevOps.

### 8.4 Rendering Architecture

All markdown generation uses a pure C# rendering pipeline (Feature 113, ADR-010). There are no template files or third-party template engine dependencies.

#### Rendering Pipeline

When `Render(model)` is called, the system:

1. **Instantiate `ReportRenderer`** with `RenderContext` carrying global options, formatters, and icons
2. **Generate report sections** in order: header → summary → module groups → resource changes → code analysis
3. **Dispatch each resource change** to the matching `IResourceRenderer` via `ResourceRendererRegistry`
4. **Normalize output** - Fix heading spacing, collapse multiple blank lines

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
sequenceDiagram
    participant Caller
    participant Renderer as MarkdownRenderer
    participant Report as ReportRenderer
    participant Registry as ResourceRendererRegistry
    participant Writer as MarkdownWriter
    
    Caller->>Renderer: Render(model)
    Renderer->>Report: Render(model, writer)
    Report->>Writer: Header + Summary sections
    
    loop For each resource change
        Report->>Registry: GetRenderer(resourceType)
        Registry-->>Report: IResourceRenderer
        Report->>Writer: Resource markdown via renderer
    end
    
    Renderer->>Renderer: NormalizeHeadingSpacing()
    Renderer-->>Caller: Final markdown
```

#### Renderer Resolution

Resource type strings are resolved to C# renderers via `ResourceRendererRegistry`:

1. Check registry for a provider-registered `IResourceRenderer` matching the resource type
2. Fall back to `DefaultResourceRenderer` if no match

Provider-specific renderers are registered during startup via `IResourceRendererProvider.RegisterResourceRenderers(registry)`.

#### Built-in Output Formats

The `--template` flag selects from two built-in report formats:

| Template name | Description |
|--------------|-------------|
| `default` | Full report with detailed resource changes (default when flag omitted) |
| `summary` | Compact summary with action counts and resource type breakdown only |

#### C# Helper Methods

Formatting logic is implemented as static C# methods in `MarkdownHelpers/`:

| Method | Purpose |
|--------|---------|
| `DiffArray` | Semantic diff of arrays by key property |
| `FormatDiff` | Format before/after values with `-`/`+` markers |
| `EscapeMarkdown` | Escape special characters for markdown |
| `EscapeMarkdownTableCell` | Escape characters for table cells |
| `FormatCodeTable` | Format value as inline code in tables |
| `FormatNameCodeTable` | Format a resolved name as code in tables; uses an HTML `<code>` element when the name contains a backtick or `&` |
| `FormatLargeValue` | Render large values with diff highlighting |
| `IsLargeValue` | Check if value exceeds size threshold |
| `CollectAttributes` | Collect and categorize attribute changes |
| `AzureRoleName` | Map Azure role definition ID to name |
| `AzureScope` | Parse Azure resource scope to readable format |
| `AzurePrincipalName` | Resolve Azure principal ID to name |

**Large-Only Resource Rendering:**

Resources containing only large attributes render their content inline without an inner collapsible section. `DefaultResourceRenderer` applies this logic in C# — resources with only large-valued attributes skip the nested `<details>` wrapper.

**Identity Resolution (Feature 147, [ADR-014](adr-014-identity-resolution-and-legend-markers.md)):**

Every displayed ID passes through one resolver. `CompositionRoot` creates a run-scoped `IdentityServices` (through `AzureIdentityServicesFactory`) and hands it to the model builder, the `ValueFormatterRegistry` and the renderer.

| Type (`MarkdownGeneration/Identity/`) | Responsibility |
|-------|---------------|
| `GenericIdentityResolver` | Decides eligibility (standalone GUID, or a keyword under a path hint), then asks the sources in order: mapping file, `PlanIdentityIndex`, built-in catalogs. Reports resolved, ambiguous or unresolved |
| `PlanIdentityIndex` | Indexes resources of the prior state and the resource changes by `id`, `object_id` and `client_id`. Providers name the kind of a resource through `IIdentityKindProvider` |
| `GenericIdentityValueFormatter` | Formatter with the lowest priority: resolves values that no attribute-specific formatter handles |
| `IdentityMarkerTable`, `IdentityMarkers` | Markers made of private-use characters that tie a formatted name to its legend row |
| `IdentityLegendFinalizer` | Turns the markers of one resource or drift entry into legend rows, adds the ID to names shared by different IDs, and removes the markers. `MarkdownWriter.Build` strips any marker that is left |
| `KnownAfterApplyIdentityLabels` | Names the plan resource that a known-after-apply value refers to |
| `UnresolvedGuidCollector`, `UnresolvedGuidReport` | Walk the report model for `--unresolved-guids`; `ProgramEntry` writes the file |

Attribute-specific formatters (principals, roles, tenants, subscriptions, Azure DevOps entities) still choose the name and report it through `IdentityServices`. Code that writes a name without doing so produces a cell without a legend row. With `--no-resolve-guids`, or in components built without `IdentityServices`, no markers exist and values render in the formats used before Feature 147. tfplan2md makes no network calls; an architecture test forbids dependencies on network clients, the Microsoft Graph lookup lives in `scripts/lookup-unresolved-guids.py`, and the Azure Resource Graph query for network names in `scripts/create-network-mapping.cs`.

**Role Assignment Condition Section (Feature 159):**

ABAC conditions on role assignments are rendered by a provider-neutral pipeline in `Platforms/Azure/RoleAssignmentConditions/`, which contains no Terraform resource or attribute names. Each provider extracts a `ConditionInput` (before/after text, version, sensitivity, unknown state) from its own attributes: `Providers/AzureRM/Models/RoleAssignmentConditionInput.cs` for `azurerm_role_assignment`, and `Providers/AzApi/Helpers/AzApiRoleAssignmentConditionInput.cs` for the azapi role assignment and PIM schedule request types. The provider then leaves the condition out of its attribute or body table (`RoleAssignmentViewModelFactory`'s `excludeCondition`, the azapi body planner's excluded paths) and renders the section after it.

`ConditionSectionBuilder` parses the text (`ConditionTokenizer` → `ConditionParser` AST), recognises the delegation pattern (`DelegationConditionRecognizer`, which never guesses: any unknown construct means "not recognised"), resolves role and principal GUIDs through the run's `IRoleDefinitionResolver` and `IPrincipalMapper` (so failures land in the `--debug` list) and other GUIDs through the identity resolver, and derives warnings and the change list. `ConditionSectionRenderer` writes the resulting `ConditionSectionModel`. Warnings are independent of the code-analysis pipeline; the providers pass "has condition warnings" to the `<details open>` decision in auto mode.

### 8.5 Error Handling Strategy

**Exception Hierarchy:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
classDiagram
    Exception <|-- TerraformPlanParseException
    Exception <|-- MarkdownRenderException
    Exception <|-- CliParseException
    Exception <|-- ServiceRegistrationException
    
    class Exception {
        <<built-in>>
    }
    class TerraformPlanParseException {
        +string Message
    }
    class MarkdownRenderException {
        +string Message
    }
    class CliParseException {
        +string Message
    }
    class ServiceRegistrationException {
        +string Message
    }
    
    style Exception fill:#8b5cf6,stroke:#a78bfa,stroke-width:2px,color:#ffffff
    style TerraformPlanParseException fill:#ef4444,stroke:#f87171,stroke-width:3px,color:#ffffff
    style MarkdownRenderException fill:#ef4444,stroke:#f87171,stroke-width:3px,color:#ffffff
    style CliParseException fill:#ef4444,stroke:#f87171,stroke-width:3px,color:#ffffff
    style ServiceRegistrationException fill:#ef4444,stroke:#f87171,stroke-width:3px,color:#ffffff
```

**Error Handling Principles:**
- Catch specific exceptions at the top level (Program.cs)
- Provide user-friendly error messages (not stack traces)
- Return appropriate exit codes (1 for errors)
- Log errors to stderr
- Never suppress errors silently

**Exit Codes:**

| Code | Meaning |
|------|---------|
| 0 | Success |
| 1 | Error (parse failure, render failure, invalid arguments) |
| 10 | Code analysis failures exceed configured severity threshold |

### 8.6 Immutability Pattern

**All data models are immutable:**
- `TerraformPlan`, `ResourceChange`, `Change` (parsing)
- `ReportModel`, `ResourceChangeModel`, `AttributeChangeModel` (rendering)
- `CliOptions` (CLI)

**Benefits:**
- Thread-safe (no shared mutable state)
- Easier to reason about (no unexpected mutations)
- Simplified testing (predictable inputs/outputs)

**Implementation:**
- Use `record` types with positional parameters
- Use `required init` properties for non-positional records
- Use `IReadOnlyList<T>` and `IReadOnlyDictionary<K,V>` for collections

### 8.7 Service Registry Pattern

The codebase uses a generic `PatternMatchingRegistry<T>` for specificity-based service resolution. This pattern enables providers to register specialized formatters and icons that are resolved based on resource type matching.

**Registry Architecture:**

```mermaid
%%{init: {'theme':'dark', 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
classDiagram
    class PatternMatchingRegistry~T~ {
        +Register(pattern, service)
        +Resolve(resourceType) T?
    }
    
    class ValueFormatterRegistry {
        +Register(pattern, formatter)
        +Format(name, value, resourceType) string
        +TryFormatDisplayValue(context) string?
    }
    
    class IconProviderRegistry {
        +Register(pattern, provider)
        +GetIcon(name, value, resourceType) string?
    }
    
    class ResourceModelMapperRegistry {
        +Register(resourceType, mapper)
        +Enrich(scriptObject, change)
    }
    
    PatternMatchingRegistry~T~ <|-- ValueFormatterRegistry : wraps
    PatternMatchingRegistry~T~ <|-- IconProviderRegistry : wraps
    
    class IValueFormatter {
        <<interface>>
        +Format(name, value) string
    }
    
    class IIconProvider {
        <<interface>>
        +GetIcon(name, value) string?
    }
    
    class IResourceModelMapper {
        <<interface>>
        +Enrich(scriptObject, change)
    }
    
    class IDisplayValueFormatter {
        <<interface>>
        +TryFormatDisplayValue(context) string?
    }

    IValueFormatter <|-- IDisplayValueFormatter
    ValueFormatterRegistry --> IValueFormatter
    IconProviderRegistry --> IIconProvider
    ResourceModelMapperRegistry --> IResourceModelMapper
    
    style PatternMatchingRegistry~T~ fill:#3b82f6,stroke:#60a5fa,stroke-width:3px,color:#ffffff
    style ValueFormatterRegistry fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    style IconProviderRegistry fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
    style ResourceModelMapperRegistry fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff
```

**How It Works:**
- Providers register services with glob-like patterns (e.g., `azurerm_*`, `azurerm_role_assignment`)
- More specific patterns take precedence over wildcards
- Resolution is AOT-compatible (no reflection)

---

## 9. Architecture Decisions

All significant architecture decisions are documented as ADRs:

| ADR | Title | Status |
|-----|-------|--------|
| [ADR-001](adr-001-scriban-templating.md) | Use Scriban for Markdown Templating | Accepted |
| [ADR-002](adr-002-chiseled-docker-image.md) | Use .NET Chiseled (Distroless) Docker Image | Superseded by NativeAOT scratch image |
| [ADR-003](adr-003-modern-csharp-patterns.md) | Use Modern C# 13 Patterns | Accepted |
| [ADR-004](adr-004-css-layers-for-example-isolation.md) | Use CSS Layers for Example Style Isolation | Accepted |
| [ADR-005](adr-005-scriban-template-loop-limit.md) | Scriban Template Loop Limit | Accepted |
| [ADR-006](adr-006-dependency-injection.md) | Pure Dependency Injection Strategy | Accepted |
| [ADR-007](adr-007-architecture-boundary-enforcement.md) | Architecture Boundary Enforcement with Tests | Accepted |
| [ADR-008](adr-008-multi-platform-binary-distribution.md) | Multi-Platform Binary Distribution (NativeAOT) | Accepted |
| [ADR-011](adr-011-upx-binary-compression.md) | UPX Binary Compression for Standalone Releases (LZMA) | Accepted |
| [ADR-013](adr-013-custom-renderer-attribute-completeness.md) | Custom Renderer Composition and Attribute Completeness Contract | Accepted |
| [ADR-014](adr-014-identity-resolution-and-legend-markers.md) | One Identity Resolver and Deferred Identity Markers for Name-Only Cells | Accepted |
| [ADR-015](adr-015-size-sensitive-framework-features.md) | No JSON Serializer, Run-Time Regex or Brotli in the Shipped Binary | Accepted |

---

## 10. Quality Requirements

### 10.1 Performance

| Requirement | Target | Measurement |
|-------------|--------|-------------|
| **Startup time** | < 1 second | Time from invocation to first output |
| **Processing time** | < 5 seconds for 1000 resources | End-to-end conversion time |
| **Memory usage** | < 200MB for 1000 resources | Peak memory during processing |
| **Docker image size** | < 20MB where applicable | Total image size on Docker Hub; AMD64 uses the NativeAOT scratch image |

### 10.2 Reliability

| Requirement | Target | Measurement |
|-------------|--------|-------------|
| **Parse success rate** | 100% for valid Terraform JSON | Test coverage with diverse plans |
| **Markdown validity** | 100% pass markdownlint-cli2 | CI checks |
| **Error recovery** | Graceful error messages for invalid input | Manual testing |

### 10.3 Security

| Requirement | Implementation |
|-------------|----------------|
| **Sensitive value masking** | Default masking with opt-in `--show-sensitive` |
| **No external network calls** | Tool operates entirely offline |
| **Minimal attack surface** | AMD64 NativeAOT binary in scratch; ARM64 self-contained app on pinned runtime-deps; both non-root |
| **Dependency scanning** | Dependabot for NuGet, Docker, GitHub Actions |

### 10.4 Maintainability

| Requirement | Implementation |
|-------------|----------------|
| **Code style enforcement** | `.editorconfig`, `dotnet format`, pre-commit hooks; comprehensive style guide in docs/commenting-guidelines.md |
| **Test coverage** | Comprehensive unit, integration, snapshot, fuzz, and architecture tests (TUnit) |
| **Architecture enforcement** | Automated architecture tests verify layer boundaries and dependency rules (docs/architecture-rules.md, NetArchTest.Rules) |
| **Documentation** | XML doc comments on all members (including private), arc42 architecture doc |
| **Automated versioning** | Conventional Commits + Versionize |

### 10.5 Extensibility

| Requirement | Implementation |
|-------------|----------------|
| **Built-in templates** | Users select a built-in template by name via `--template` flag (`default`, `summary`) |
| **Resource-specific renderers** | Renderer dispatch supports provider-specific overrides via `ResourceRendererRegistry` |
| **Simple render logic** | Complex logic implemented in C# (model builders, renderers) for compile-time safety and maintainability |
| **Future extensibility** | Architecture supports future additions such as custom icon configuration |

---

## 11. Risks and Technical Debt

### 11.1 Known Limitations

| Limitation | Impact | Mitigation |
|------------|--------|------------|
| **No backward compatibility with Terraform < 1.0** | May not parse older plan formats | Document minimum Terraform version |
| **No-op filtering** | Large plans with many no-ops may be verbose | Filter out no-ops via plan options |
| **No plan validation** | Malformed plans may cause cryptic errors | Validate plan structure during parsing |
| **No incremental rendering** | Large plans held in memory | Acceptable for typical plan sizes |

### 11.2 Technical Debt

| Debt Item | Priority | Resolution Plan |
|-----------|----------|----------------|
| **No plugin system for custom renderers** | Low | Architecture supports future plugin system for summary builders and formatters |
| **No caching for repeated template loads** | Low | Optimize if performance issues arise |
| **Limited resource-specific templates** | Medium | Add more provider-specific templates as needed (architecture supports easy addition) |
| **No user-configurable icons** | Low | Planned extensibility feature; architecture prepared for icon configuration |

### 11.3 Future Enhancements

| Enhancement | Priority | Notes |
|-------------|----------|-------|
| **Custom icon configuration** | Medium | Allow users to define custom icons for attributes and actions |

---

## 12. Glossary

| Term | Definition |
|------|------------|
| **Terraform Plan** | A JSON representation of proposed infrastructure changes generated by `terraform plan` |
| **Resource Change** | A single resource creation, update, deletion, or replacement in a Terraform plan |
| **Renderer** | A C# class implementing `IResourceRenderer` that produces markdown for a specific resource type |
| **NativeAOT** | .NET ahead-of-time compilation producing a self-contained native binary without runtime dependency |
| **Scratch Image** | A Docker image with no operating system; contains only the application binary and required libraries |
| **ADR** | Architecture Decision Record - Documents significant design decisions |
| **arc42** | A template for architecture documentation |
| **TUnit** | A modern .NET test framework used for unit, integration, and architecture tests |
| **UAT** | User Acceptance Testing - Manual validation in real environments |
| **SARIF** | Static Analysis Results Interchange Format - Standard format for code analysis results |
| **Semantic Diff** | Comparing arrays/lists by content, not by index (e.g., firewall rules) |
| **Sensitive Value** | Terraform attribute marked as sensitive (passwords, secrets) |
| **No-Op** | A resource with no changes (included in plan but not modified) |
| **Module Grouping** | Organizing resources by Terraform module hierarchy |
| **Parent-Child Merging** | Grouping child resources under their parent (e.g., NSG rules under NSG) |
| **Principal Mapping** | Converting Azure principal IDs to human-readable names |
| **Identity Resolution** | Showing the name of a user, group, application, role, tenant or similar object instead of its ID, with the ID in an identifier legend |
| **Path Hint** | The category of an ID, read from the attribute path (for example `includeUsers` holds users) |
| **Pure DI** | Dependency injection without a container; services wired explicitly in code |
| **Conventional Commits** | A commit message format for automated versioning |
| **Versionize** | A tool that automates semantic versioning from commit messages |
| **Provider Module** | A self-contained Terraform provider implementation using `IProvider` plus optional capability interfaces |

---

## Appendix A: References

- **arc42 Template:** https://arc42.org/
- **Terraform JSON Plan Format:** https://developer.hashicorp.com/terraform/internals/json-format
- **.NET 11 Documentation:** https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/overview
- **C# 15 Documentation:** https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-15
- **Conventional Commits:** https://www.conventionalcommits.org/
- **Semantic Versioning:** https://semver.org/

---

## Appendix B: Document Changelog

| Version | Date | Author | Changes |
|---------|------|--------|---------|
| 2.1 | 2026-12-22 | Claude Code (Opus 5.6) | HTML output: Reporting and HtmlGeneration components, HTML report as second output (feature 171, 2.0 pre-release) |
| 2.0 | 2026-02-16 | GitHub Copilot (Claude Sonnet 4) | Comprehensive update: NativeAOT/scratch Docker, TUnit, CodeAnalysis/Diagnostics components, AzureAD provider, Pure DI, updated model diagrams, all ADRs |
| 1.0 | 2025-12-29 | GitHub Copilot (Claude Sonnet 4.5) | Initial arc42 architecture documentation |
