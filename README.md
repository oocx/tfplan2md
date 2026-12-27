# tfplan2md

![tfplan2md](website/src/assets/images/logo-full.svg)

[![CI](https://github.com/oocx/tfplan2md/workflows/CI/badge.svg)](https://github.com/oocx/tfplan2md/actions/workflows/ci.yml) [![Release](https://github.com/oocx/tfplan2md/workflows/Release/badge.svg)](https://github.com/oocx/tfplan2md/actions/workflows/release.yml) [![Coverage](https://raw.githubusercontent.com/oocx/tfplan2md/coverage-data/assets/coverage-badge.svg)](https://raw.githubusercontent.com/oocx/tfplan2md/coverage-data/docs/coverage/history.json) [![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT) [![Docker Pulls](https://img.shields.io/docker/pulls/oocx/tfplan2md)](https://hub.docker.com/r/oocx/tfplan2md) [![.NET](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/) [![Docker](https://img.shields.io/badge/docker-recommended-2496ED?logo=docker&logoColor=white)](https://hub.docker.com/r/oocx/tfplan2md) [![Terraform](https://img.shields.io/badge/Terraform-1.0+-844FBA?logo=terraform)](https://www.terraform.io/) [![GitHub Copilot](https://img.shields.io/badge/GitHub%20Copilot-100%25-blue?logo=github)](https://github.com/features/copilot) [![Conventional Commits](https://img.shields.io/badge/Conventional%20Commits-1.0.0-yellow.svg)](https://conventionalcommits.org) [![OpenSSF Scorecard](https://api.securityscorecards.dev/projects/github.com/oocx/tfplan2md/badge)](https://securityscorecards.dev/viewer/?uri=github.com/oocx/tfplan2md)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/12853/badge)](https://www.bestpractices.dev/projects/12853)

**📘 [Official Website](https://oocx.github.io/tfplan2md/)**

Convert Terraform plan JSON files into human-readable Markdown reports.

**NOTE:** This project was developed 100% with GitHub Copilot to explore how far AI-assisted development can go. All code and specifications were generated with AI support.

## Use Cases

### Pull Request Reviews

Terraform plans are notoriously difficult to review in pull requests:

- **Wall of text output** - Raw `terraform plan` output is verbose and hard to scan
- **No structure** - Changes aren't grouped logically, making it difficult to understand impact
- **Cryptic JSON** - `terraform show -json` provides complete data but is unreadable for humans
- **Index-based diffs** - Changes to lists show as confusing index modifications (e.g., `firewall_rule[2]` deleted, `firewall_rule[1]` modified)
- **Lost context** - Hard to see the big picture: "What's actually changing and why?"

**tfplan2md solves this** by generating clean, readable Markdown reports that:

- ✅ **Structure changes logically** - Group by module, summarize by action type
- ✅ **Show semantic diffs** - See which firewall rules or NSG rules were added/removed, not index changes
- ✅ **Highlight key changes** - One-line summaries show what changed in each resource at a glance
- ✅ **Format for readability** - Collapsible sections, tables, and syntax highlighting make review efficient
- ✅ **Render natively** - GitHub and Azure DevOps display reports beautifully in PR comments

**Result:** Reviewers can quickly understand infrastructure changes, catch potential issues, and approve confidently.

### Other Use Cases

- **Release documentation** - Attach plan reports to release notes for audit trails
- **Compliance audits** - Generate human-readable change documentation for compliance reviews
- **Team communication** - Share infrastructure changes with stakeholders who don't read Terraform code
- **CI/CD integration** - Automatically post plan summaries to PRs, Slack, or Teams

## Features

- 🌐 **HTML report** (2.0 pre-release) - One self-contained, interactive file with filters, search and a module navigator, to attach to pull requests and pipeline runs; see [HTML report](#html-report-20-pre-release)
- 📄 **Convert Terraform plans to Markdown** - Generate clean, readable reports from `terraform show -json` output
- 🔍 **Static analysis integration** - Display security and quality findings from Checkov, Trivy, TFLint, and Semgrep (SARIF 2.1.0 format) directly in reports
- ✅ **Validated markdown output** - Comprehensive testing ensures GitHub/Azure DevOps compatibility
- 🔒 **Sensitive value masking** - Sensitive values are masked by default for security
-  **Multi-architecture Docker image** - AMD64 uses a compact NativeAOT scratch image; ARM64 uses a self-contained managed app on pinned Alpine runtime dependencies
- 📁 **Module grouping** - Resource changes are grouped by module and rendered as module sections
- 🆔 **Readable Azure Resource IDs** - Long Azure IDs are automatically formatted as readable scopes with values in code (e.g., Key Vault `kv` in resource group `rg`)
- 🎨 **Semantic icons** - Visual icons for values: 🌐 for IPs, 🔌 for ports, 📨/🔗 for protocols, ✅/❌ for booleans, 👤/👥/💻 for principals, 🛡️ for roles, 🆔 for identifiers, 📧 for emails
- 🪪 **Identity resolution** - GUIDs of users, groups, applications, roles, tenants, subscriptions and Conditional Access objects are shown by name in every attribute, with the full IDs in a collapsed `🆔 Identifiers` legend; built-in names work without configuration
- 📝 **Resource summaries** - Each resource change shows a concise one-line summary for quick scanning
- 🔄 **Replacement reasons** - Resources being replaced show which attributes forced the replacement
- 🔮 **Known-after-apply visibility** - Computed attributes (`after_unknown`) are shown in reports with `(known after apply)` labels, including the referenced resource and its name when available, instead of being silently omitted
- 🧩 **Name-matched object lists** - Lists of nested objects (listeners, rules, pools, …) are matched by `name` and shown as element groups, so an insertion never cascades into unrelated changes; summaries, large values and drift use paths such as `http_listener["app-http"].host_name`
- 🔧 **Specialized templates** - Custom rendering for complex resources (Azure Firewall rules and firewall policy rule collection groups, NSG rules, Azure DevOps build definitions and variable groups, Azure AD resources, and inline parent-child tables for memberships and Azure network resources)
- 📚 **Azure API documentation links** - Reliable links to Microsoft Learn REST API documentation for 92 Azure resource types (AzAPI provider)
- 🔇 **Case-insensitive Azure ID filter** - Azure resource ID attribute changes that differ only in casing (ARM API quirk) are suppressed by default (`--ignore-azure-id-case-changes`), reducing noise in reports
- 🎬 **Terraform 1.14/1.15 plan-JSON support** - Action invocations (`action_invocations[]`, `deferred_action_invocations[]`) rendered inline under their triggering resource; plan-context sections for drift detection (`🌀 Drift Detected`, with grouped and configurable drift entries; parent-collection drift checked against managed child resources, likely provider read-back grouped, and accepted drift removed with ignore rules), relevant attributes, and plan-status banners (errored / incomplete / not applyable when actionable); deprecation warnings for variables and outputs flagged `deprecated` in Terraform 1.15 plans
- ♻️ **Terraform 1.16/1.17 plan-JSON support** (2.0 pre-release) - Replacements that keep the old object (`destroy = false`), failed checks with their messages, the reasons for replacements and deletions, and what happens when an action fails; see [Terraform 1.16 / 1.17](docs/features.md#terraform-116--117-plan-json-support-20-pre-release)

## Installation

tfplan2md is distributed in multiple ways to suit different environments:

### Option 1: Homebrew (macOS and Linux)

Install tfplan2md using Homebrew:

```bash
brew tap oocx/tfplan2md
brew install tfplan2md
```

To upgrade to the latest version:

```bash
brew upgrade tfplan2md
```

**Supported Platforms:**
- macOS ARM64 (Apple Silicon - M1/M2/M3)
- Linux x64 (including WSL)

**Recommended for:**
- macOS and Linux users who prefer package manager installation
- Development environments where Homebrew is already installed
- Users who want automatic update notifications via `brew outdated`

### Option 2: Docker Image

```bash
docker pull oocx/tfplan2md:latest
```

The multi-architecture image keeps the same entrypoint and report behavior on both
platforms. AMD64 uses a statically linked NativeAOT binary in a minimal `scratch`
image. ARM64 uses a complete self-contained managed publish with pinned Alpine
runtime dependencies because NativeAOT compilation is currently not reliable for
the ARM64 Alpine target. Both variants run as non-root user 1654.

The Dockerfile runs `tfplan2md --help` in each target runtime stage so an image that
cannot start fails during the build. PR Validation separately loads the ARM64 image
(using QEMU when needed) and exercises help, stdin-to-mounted-output, and normalized
Markdown parity against AMD64. Release Buildx runs the target-image startup guard
as part of its build; that guard is distinct from the PR functional checks.

**Recommended for:**
- Containerized environments
- CI/CD pipelines with Docker support
- Users who prefer isolated, reproducible builds
- Alpine Linux or musl-based systems

### Option 3: Pre-built Binaries

Download pre-built binaries for your platform from [GitHub Releases](https://github.com/oocx/tfplan2md/releases):

#### Available Platforms

| Platform | Architecture | Archive | Notes |
|----------|-------------|---------|-------|
| **Linux** | x64 | `tfplan2md_VERSION_linux-x64.tar.gz` | Ubuntu 24.04+, Debian 13+, RHEL 10+ (glibc 2.39) |
| **Linux** | ARM64 | `tfplan2md_VERSION_linux-arm64.tar.gz` | Ubuntu 24.04+, Debian 13+, RHEL 10+ (glibc 2.39) |
| **Linux (musl)** | x64 | `tfplan2md_VERSION_linux-musl-x64.tar.gz` | Alpine Linux and other musl-based distributions |
| **Linux (musl)** | ARM64 | `tfplan2md_VERSION_linux-musl-arm64.tar.gz` | Alpine Linux ARM64 and other musl-based distributions |
| **Windows** | x64 | `tfplan2md_VERSION_windows-x64.zip` | Windows 10+ (x64) |
| **macOS** | Apple Silicon | `tfplan2md_VERSION_macos-arm64.tar.gz` | macOS 11+ (M1/M2/M3) |

#### Installation Steps

1. **Download the binary for your platform:**
   ```bash
   VERSION="1.x.x"  # Replace with desired version
   PLATFORM="linux-x64"  # Choose: linux-x64, linux-arm64, linux-musl-x64, linux-musl-arm64, windows-x64, macos-arm64
   
   # Linux/macOS (tar.gz)
   wget https://github.com/oocx/tfplan2md/releases/download/v${VERSION}/tfplan2md_${VERSION}_${PLATFORM}.tar.gz
   
   # Windows (zip) - use PowerShell
   # Invoke-WebRequest -Uri "https://github.com/oocx/tfplan2md/releases/download/v${VERSION}/tfplan2md_${VERSION}_windows-x64.zip" -OutFile "tfplan2md_${VERSION}_windows-x64.zip"
   ```

2. **Download and verify checksums:**
   ```bash
   # Download consolidated checksums
   wget https://github.com/oocx/tfplan2md/releases/download/v${VERSION}/SHA256SUMS
   
   # Verify (Linux/macOS)
   sha256sum -c SHA256SUMS --ignore-missing
   
   # Verify (Windows PowerShell)
   # $expectedHash = (Get-Content SHA256SUMS | Select-String "windows-x64").Line.Split()[0]
   # $actualHash = (Get-FileHash tfplan2md_${VERSION}_windows-x64.zip).Hash.ToLower()
   # if ($expectedHash -eq $actualHash) { "OK" } else { "FAILED" }
   ```
   Expected output: `tfplan2md_VERSION_PLATFORM.tar.gz: OK`

3. **Extract and run:**
   ```bash
   # Linux/macOS
   tar -xzf tfplan2md_${VERSION}_${PLATFORM}.tar.gz
   ./tfplan2md --help
   terraform show -json plan.tfplan | ./tfplan2md > plan.md
   
   # Windows (PowerShell)
   # Expand-Archive tfplan2md_${VERSION}_windows-x64.zip
   # .\tfplan2md.exe --help
   ```

#### Platform Requirements

**Linux:**
- glibc 2.39 or newer (binaries built on Ubuntu 24.04)
- No .NET runtime required (self-contained NativeAOT)
- Supported distributions:
  - Ubuntu 24.04 LTS or newer
  - Debian 13 (Trixie) or newer
  - RHEL 10 or newer
  - Other glibc-based distributions with glibc 2.39+
- **Note:** For Alpine Linux or other musl-based systems, use the `linux-musl-x64` or `linux-musl-arm64` binary or the Docker image

**Windows:**
- Windows 10 version 1607 or newer (x64)
- No .NET runtime required (self-contained NativeAOT)
- **Note:** Windows ARM64 builds are not currently available. Use x64 binary (runs via emulation) or Docker image.

**macOS:**
- macOS 11 (Big Sur) or newer for Apple Silicon builds
- No .NET runtime required (self-contained NativeAOT)
- **Note:** Intel (x64) builds are not currently available. Use Docker image or build from source.

#### Use Cases

**Recommended for:**
- Closed/air-gapped systems where Docker images cannot be pulled
- High compliance or regulatory environments
- Environments without container runtime or Homebrew
- Local development and testing without Docker overhead
- Windows users (Homebrew not available on native Windows)

### Option 4: Build from Source

Requires .NET 11 SDK.

```bash
git clone https://github.com/oocx/tfplan2md.git
cd tfplan2md
dotnet build
```

## Usage

### From stdin (pipe from Terraform)

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md
```

### From file

```bash
# Using Docker with mounted volume
docker run -v $(pwd):/data oocx/tfplan2md /data/plan.json

# Or with .NET
dotnet run --project src/Oocx.TfPlan2Md -- plan.json
```

### With output file

```bash
terraform show -json plan.tfplan | docker run -i -v $(pwd):/data oocx/tfplan2md --output /data/plan.md
```

### Summary-only output

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md --template summary
```

### HTML report (2.0 pre-release)

> Available from `2.0.0-beta.1`. Pre-releases are not tagged `latest`, so name the version:
> `oocx/tfplan2md:2.0.0-beta.2`. Everything else in this README also applies to 1.x.

```bash
# HTML only
tfplan2md plan.json --format html --output plan.html

# Markdown for the comment and HTML for the details, from one run
tfplan2md plan.json --output plan.md --html-output plan.html
```

The report is one file without external references, so it works offline and needs no web server. It is built for
current Chromium-based browsers (Chrome, Edge). It is complete without JavaScript; scripts only add search, copy
buttons, keyboard navigation and per-card Expand all.

For a GitHub pull request, post a short summary as a comment and link it to the full HTML report, published with
[PR Artifacts](https://github.com/github/gh-pr-artifact) (public preview, enabled per account). One run creates both:

```bash
tfplan2md plan.json --render-target github --template summary --output summary.md --html-output plan.html
```

[Complete workflows](docs/features.md#attaching-it-to-a-github-pull-request) for one plan and for several Terraform
roots are in the documentation.

In Azure DevOps, publish the report with the pipeline run:

```yaml
- publish: $(System.DefaultWorkingDirectory)/plan.html
  artifact: terraform-plan
```

HTML output never contains sensitive values: `--show-sensitive` is rejected when it is combined with it. See
[HTML Report](docs/features.md#html-report-20-pre-release) for what the report offers and how the options behave.

### CLI Options

| Option | Description |
|--------|-------------|
| `--output`, `-o <file>` | Write output to a file instead of stdout |
| `--format <markdown\|html>` | Output format of the report (2.0 pre-release, default: `markdown`) |
| `--html-output <file>` | Also write the [HTML report](#html-report-20-pre-release) to this file (2.0 pre-release) |
| `--template`, `-t <name>` | Use a built-in template by name (`default`, `summary`) |
| `--report-title <text>` | Override the level-1 heading in the generated report |
| `--render-target <github\|azuredevops\|bitbucket>` | Target platform for rendering: `github` (simple diff), `azuredevops` (inline diff, default), or `bitbucket` (markdown-only simple diff for Bitbucket PR comments) |
| `--details <auto\|open\|closed>` | Control resource details display: `auto` (expand resources with findings, default), `open` (expand all), `closed` (collapse all) |
| `--drift <all\|relevant\|none>` | Control drift display: `all` (show all displayable drift, default), `relevant` (show drift for resources with planned changes), or `none` (hide drift) |
| `--drift-ignore <rule>` | Ignore accepted drift matching `<resource type>.<attribute path>`, for example `azuredevops_git_repository.size`; `*` matches every type and `[*]` any index or key (can be specified multiple times) |
| `--drift-ignore-file <file>` | Read drift ignore rules from a JSON file, `{ "rules": [ { "rule": "...", "reason": "..." } ] }` (can be specified multiple times) |
| `--principal-mapping`, `--principals`, `-p <file>` | Map Azure principal IDs to names using a JSON file |
| `--network-mapping <file>` | Name networks and IP addresses with a JSON file, in addition to the names from the plan. See [Names for networks and IP addresses](#names-for-networks-and-ip-addresses) (2.0 pre-release) |
| `--no-network-names` | Show networks and IP addresses without names (2.0 pre-release) |
| `--no-resolve-guids` | Turn off [identity resolution](#identity-resolution) and its legends; attributes resolved by name, such as `tenant_id`, show name and ID inline |
| `--unresolved-guids <file>` | Write the GUIDs that could not be named, with their locations, as JSON |
| `--code-analysis-results <pattern>` | SARIF file pattern for static analysis findings (can be specified multiple times) |
| `--code-analysis-minimum-level <level>` | Minimum severity to display (critical, high, medium, low, informational) |
| `--fail-on-static-code-analysis-errors <level>` | Exit with code 10 when findings at or above this level exist |
| `--show-unchanged-values` | Include unchanged attribute values, named elements and table items (hidden by default) |
| `--summary-name-attributes <path1,path2,...>` | Replace the generic resource summary identity candidates, in the supplied order; paths may be nested (for example, `body.displayName`) |
| `--hide-unchanged-outputs` | Omit outputs whose Terraform action is no-op from root and module output sections |
| `--ignore-azure-id-case-changes` | Suppress attribute change rows where before/after values are Azure resource IDs that differ only in casing (see [below](#case-insensitive-azure-resource-id-filter)) |
| `--show-sensitive` | Show sensitive values unmasked (markdown only; rejected with HTML output) |
| `--hide-metadata` | Suppress tfplan2md version and generation timestamp from report header |
| `--debug` | Append diagnostic information to the report for troubleshooting |
| `--help`, `-h` | Display help information |
| `--version`, `-v` | Display version information |

For example, choose a project-specific generic resource identity order and omit
unchanged outputs:

```bash
tfplan2md --summary-name-attributes body.title,body.properties.title \
  --hide-unchanged-outputs plan.json
```

The identity option replaces the built-in generic fallback order. Empty entries
(including leading, trailing, or repeated commas) are rejected. Existing
resource-specific summaries keep their identifying content. Without
`--hide-unchanged-outputs`, output selection remains unchanged.

#### Render Target Selection

The `--render-target` flag controls platform-specific rendering behavior. Attributes with newlines or over 100 characters are automatically moved out of the main attribute table (while preserving custom value formatting and display-name resolution inside `Large values`). On platforms that support HTML details they render in collapsible sections; the Bitbucket target rewrites those sections into plain markdown because Bitbucket comments do not support arbitrary HTML:

- **`azuredevops`** (default, alias: `azdo`): Styled HTML with line-by-line and character-level diff highlighting. Optimized for Azure DevOps PR comments (GitHub strips styles but content remains readable).
- **`github`**: Traditional diff format with `+`/`-` markers. Fully portable and works on both GitHub and Azure DevOps.
- **`bitbucket`**: Markdown-only output for Bitbucket PR comments. Uses simple diff blocks and strips raw HTML such as `<details>`, `<summary>`, and `<code>`.

Example:
```bash
terraform show -json plan.tfplan | tfplan2md --render-target github

# Bitbucket PR comment rendering
terraform show -json plan.tfplan | tfplan2md --render-target bitbucket
```

**Migration note:** The `--large-value-format` flag has been deprecated and replaced by `--render-target`. Use `--render-target azuredevops` for `inline-diff` behavior, or `--render-target github` / `--render-target bitbucket` for `simple-diff` behavior.

#### Debug Output

When troubleshooting issues or verifying tfplan2md's behavior, enable debug mode to append diagnostic information to the report:

```bash
# Enable debug output
terraform show -json plan.tfplan | tfplan2md --debug

# With principal mapping
tfplan2md --debug --principal-mapping principals.json plan.json -o report.md
```

Debug information is added as a collapsible "Debug Information" section at the end of the report (collapsed by default to reduce visual clutter) and includes:

- **Principal mapping diagnostics**: Load status, principal type counts, and failed ID resolutions with context showing which resource referenced each missing ID
- **Enhanced error diagnostics** (when principal mapping fails):
  - File and directory existence checks
  - Specific error type (FileNotFound, JsonParseError, DirectoryNotFound, AccessDenied)
  - Line and column numbers for JSON syntax errors
  - Docker-specific troubleshooting guidance
  - Actionable solutions based on the error type
- **Renderer resolution**: Which C# renderer (resource-specific or default) was used for each resource type

This helps diagnose principal mapping failures, Docker volume mount issues, and understand renderer selection behavior.

#### Resource Details Display Control

The `--details` option controls whether resource details blocks are initially expanded or collapsed in the generated markdown report. This is particularly useful for large plans or when focusing on resources with code analysis findings:

```bash
# Collapse all resources by default (clean, scannable view)
terraform show -json plan.tfplan | tfplan2md --details closed

# Expand all resources by default
terraform show -json plan.tfplan | tfplan2md --details open

# Auto mode: expand only resources with code analysis findings (default)
terraform show -json plan.tfplan | tfplan2md --details auto \
  --code-analysis-results checkov-results.sarif
```

**Display Modes:**

- **`auto`** (default): Automatically expand resources that have code analysis findings attached, collapse others. This helps draw attention to security and quality issues while keeping the report clean.
- **`open`**: Expand all resource details blocks. Useful for small plans or when you want to review everything in detail.
- **`closed`**: Collapse all resource details blocks. Provides a clean overview where you can selectively expand resources of interest.

Users can always manually expand or collapse details blocks by clicking the summary line, regardless of the initial state. The debug information block (enabled with `--debug`) is always collapsed regardless of the `--details` setting.

#### Case-Insensitive Azure Resource ID Filter

The Azure ARM API occasionally returns resource IDs with different capitalisation on successive reads (for example, `/subscriptions/ABC123/resourceGroups/my-rg` versus `/subscriptions/abc123/resourceGroups/my-rg`). Terraform detects these as changes, and tfplan2md faithfully reports them — which can create noise for reviewers who need to focus on real infrastructure changes.

This filtering is **enabled by default**. The `--ignore-azure-id-case-changes` flag explicitly requests this behaviour (same as the default). To see all changes including Azure ID casing differences, this feature currently requires a custom template or running an older version.

```bash
# Suppress Azure ID casing noise (default behaviour, flag is optional)
tfplan2md plan.json --ignore-azure-id-case-changes
```

**Example:** A Terraform plan reports two changes on an `azurerm_role_assignment`:

| Attribute | Before | After |
|-----------|--------|-------|
| `scope` | `/subscriptions/ABC123/resourceGroups/my-rg` | `/subscriptions/abc123/resourceGroups/my-rg` |
| `role_definition_id` | `/subscriptions/ABC123/providers/Microsoft.Authorization/roleDefinitions/…` | `/subscriptions/abc123/providers/…` |
| `display_name` | `My App` | `My Application` |

By default (with `--ignore-azure-id-case-changes`), only the `display_name` row is shown — the two Azure ID casing rows are suppressed.

**Important notes:**

- Only **Azure resource ID** attribute values (subscription, resource group, resource, or management group scope) are subject to the filter. Plain display names, numeric values, boolean values, and null values are never suppressed.
- The filter applies to `azurerm` resources only. Resources from other providers (e.g., `azapi`, `aws`) are unaffected even if their attribute values look like Azure resource IDs.
- Rows suppressed by `--ignore-azure-id-case-changes` remain hidden **even when `--show-unchanged-values` is also active** — casing-only Azure ID changes take precedence.
- The summary counts (resources to add, change, destroy) are not affected by this flag.

#### Principal Mapping File Format

The `--principal-mapping` file can include Azure AD principals, Azure metadata (subscriptions, management groups, tenants, roles), Microsoft Entra objects (custom directory roles, applications, named locations) and Azure DevOps entities (users, groups, projects, repositories).
`users`, `groups`, `servicePrincipals`, `directoryRoles`, `applications` and `namedLocations` accept either shape: an array of `{ "id", "displayName" }` objects (as shown below and as the Azure CLI export commands produce) or an object map (`{ "guid": "name" }`). The Azure metadata sections (`subscriptions`, `managementGroups`, `tenants`, `roles`) use the array shape, and the Azure DevOps sections use the object-map shape. Existing principal-only files remain supported.

```json
{
  "users": [
    { "id": "user-guid", "displayName": "Jane Doe" }
  ],
  "groups": [
    { "id": "group-guid", "displayName": "DevOps Team" }
  ],
  "servicePrincipals": [
    { "id": "sp-guid", "displayName": "CI/CD Pipeline" }
  ],
  "subscriptions": [
    { "id": "d1828a48-fced-4ea2-b2ec-4b9623f327fd", "displayName": "Production" }
  ],
  "managementGroups": [
    { "id": "mg-production", "displayName": "Production Workloads" }
  ],
  "tenants": [
    { "id": "tenant-guid", "displayName": "Contoso Corp" }
  ],
  "roles": [
    { "id": "custom-role-guid", "displayName": "Custom Deployment Role" }
  ],
  "directoryRoles": [
    { "id": "aaaaaaaa-0000-4000-8000-00000000c0de", "displayName": "Tier-0 Helpdesk (custom)" }
  ],
  "applications": [
    { "id": "5b1e8f1c-4f3e-4a52-9c1d-2f0c8a6b7e10", "displayName": "HR Portal" }
  ],
  "namedLocations": [
    { "id": "6c9d2b0a-7e1f-4c33-8a5e-0b4d3c2a1f90", "displayName": "Branch offices" }
  ],
  "azdoUsers": {
    "4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b": "John Smith",
    "7f8e9d0c-1b2a-3c4d-5e6f-7a8b9c0d1e2f": "Alice Johnson"
  },
  "azdoGroups": {
    "vssgp.Uy0xLTktMTU1MTM...": "Platform Team",
    "aadgp.Uy0.ReleaseManagers": "Release Managers"
  },
  "azdoProjects": {
    "8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f": "Infrastructure Project",
    "1a2b3c4d-5e6f-7a8b-9c0d-1e2f3a4b5c6d": "Application Platform"
  },
  "azdoRepositories": {
    "a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d": "Infrastructure Repo",
    "f9e8d7c6-b5a4-3210-fedc-ba9876543210": "Web Application Repo"
  }
}
```

**Microsoft Entra sections** (optional):

- `directoryRoles`: Map custom Microsoft Entra directory roles to display names (`roles` holds Azure RBAC roles)
- `applications`: Map application (client) IDs, as listed in Conditional Access policies, to display names (`servicePrincipals` holds object IDs)
- `namedLocations`: Map Conditional Access named locations to display names

**Azure DevOps sections** (optional):
- `azdoUsers`: Map Azure DevOps user GUIDs or descriptors (including `svc.*` service identities) to display names
- `azdoGroups`: Map Azure DevOps group descriptors (`vssgp.*`, `aadgp.*`) to display names (supports long >100-character descriptors)
- `azdoProjects`: Map Azure DevOps project GUIDs to display names
- `azdoRepositories`: Map Azure DevOps repository GUIDs to display names

Azure DevOps entities are automatically resolved in group memberships, team rosters, project references, repository attributes, and `Large values` blocks regardless of descriptor length. Like every [resolved identity](#identity-resolution), they display as icon and name, for example `👥 Platform Team` or `🗃️ Infrastructure Repo`, and the descriptor or GUID is listed in the resource's `🆔 Identifiers` legend. Branch/ref attributes (e.g., `default_branch`, `branch_name`) are shown with the ⎇ icon for improved visual scanning.

#### Azure CLI Export Commands

Use the Azure CLI to export the Azure AD and Azure infrastructure mapping sections (each command returns the array-of-objects format):

```bash
# Principals (Azure AD)
az ad user list --all --query "[].{id:id,displayName:displayName}" -o json
az ad group list --query "[].{id:id,displayName:displayName}" -o json
az ad sp list --all --query "[].{id:id,displayName:displayName}" -o json

# Subscriptions
az account list --query "[].{id:id,displayName:name}" -o json

# Management groups
az account management-group list --query "[].{id:name,displayName:displayName}" -o json

# Tenants
az account tenant list --query "[].{id:tenantId,displayName:displayName}" -o json

# Custom roles
az role definition list --custom-role-only true --query "[].{id:name,displayName:roleName}" -o json

# Custom Microsoft Entra directory roles (directoryRoles)
az rest --method get --url "https://graph.microsoft.com/v1.0/roleManagement/directory/roleDefinitions" --query "value[?!isBuiltIn].{id:id,displayName:displayName}" -o json

# Applications by application (client) ID (applications)
az ad app list --all --query "[].{id:appId,displayName:displayName}" -o json

# Conditional Access named locations (namedLocations)
az rest --method get --url "https://graph.microsoft.com/v1.0/identity/conditionalAccess/namedLocations" --query "value[].{id:id,displayName:displayName}" -o json
```

The named locations command needs the `Policy.Read.All` permission in Microsoft Graph. If your Azure CLI session does not have it, read the same URL with [Graph Explorer](https://developer.microsoft.com/graph/graph-explorer).

**Azure DevOps sections** must be created manually as the Azure DevOps CLI does not provide direct export commands for this format. Collect user GUIDs or descriptors (including `svc.*` service identities), group descriptors, project GUIDs, and repository GUIDs from your Azure DevOps organization and add them to the `azdoUsers`, `azdoGroups`, `azdoProjects`, and `azdoRepositories` sections in the JSON file.

Use `scripts/validate-azure-cli-commands.sh` to validate the Azure AD and Azure infrastructure commands in your environment.

#### Identity Resolution

Resolved IDs show an icon and a name in the report, and a collapsed `🆔 Identifiers` legend below each resource lists the full ID and the source of each name:

```markdown
| body.conditions.users.excludeUsers | `👤 Break Glass Account` |
| body.conditions.users.includeRoles | `🛡️ Global Administrator` |

<details><summary>🆔 Identifiers (2)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Break Glass Account | `11111111-1111-4111-8111-111111111111` | mapping: users |
| Global Administrator | `62e90394-69f5-4237-9190-012177145e10` | built-in |

</details>
```

Names come from the mapping file, then from resources in the same plan, then from built-in catalogs (Microsoft Entra roles, authentication strengths, common Microsoft applications, Azure roles, Microsoft Graph permissions and Conditional Access keywords). Randomly generated GUIDs resolve in any attribute. Well-known IDs such as `00000000-0000-0000-0000-000000000004` resolve only where the attribute path names their category, for example `includeApplications`. Use `--no-resolve-guids` to turn this off.

To find the IDs that are missing from your mapping file, write them to a file and let the lookup script add them:

```bash
tfplan2md plan.json --principal-mapping principals.json --unresolved-guids unresolved.json
scripts/lookup-unresolved-guids.py unresolved.json principals.json
```

tfplan2md itself never calls a network service. The script asks Microsoft Graph through your signed-in Azure CLI session and needs Python 3. It never overwrites existing entries. See [Identity Resolution](docs/features.md#identity-resolution) for all rules.

#### Names for Networks and IP Addresses

*2.0 pre-release.* Next to a network or an IP address, tfplan2md shows its name:

```text
🌐 10.20.4.0/24 (snet-app)      🌐 10.10.5.31 (in snet-build)      🌐 203.0.113.7 (office-berlin)
```

Virtual networks, subnets and other Azure resources of the plan give names without any setup. For everything outside the plan, use a
mapping file:

```json
{
  "networks": [
    { "range": "10.10.5.0/24", "name": "snet-build", "description": "Build agents" },
    { "range": "203.0.113.7", "name": "office-berlin", "description": "VPN exit of the Berlin office" }
  ]
}
```

```bash
tfplan2md plan.json --network-mapping networks.json --output report.md --html-output report.html
```

`scripts/create-network-mapping.cs` creates this file from your Azure subscriptions. It needs the .NET 11 SDK and a signed-in Azure
CLI. Names and descriptions that you add stay when it runs again:

```bash
dotnet run scripts/create-network-mapping.cs -- networks.json --subscription "Shop Production"
```

**Before you publish a report,** note that names, descriptions and Azure resource IDs from the file become part of it, for example in a
public pull request. `--no-network-names` leaves them all out. See
[Names for networks and IP addresses](docs/features.md#names-for-networks-and-ip-addresses) for all rules.

#### Principal Mapping with Docker

When using Docker, you need to mount the `principals.json` file into the container:

```bash
# Mount from current directory
docker run -v $(pwd):/data oocx/tfplan2md \
  --principal-mapping /data/principals.json \
  /data/plan.json --output /data/plan.md

# Mount as read-only to specific path
docker run \
  -v $(pwd)/plan.json:/data/plan.json:ro \
  -v $(pwd)/principals.json:/app/principals.json:ro \
  oocx/tfplan2md --principal-mapping /app/principals.json /data/plan.json

# With debug output
docker run -v $(pwd):/data oocx/tfplan2md --debug \
  --principal-mapping /data/principals.json \
  /data/plan.json --output /data/plan.md
```

### HTML renderer (development tool)

Render existing tfplan2md reports to HTML with GitHub- or Azure-DevOps-like output using the standalone tool in [src/tools/Oocx.TfPlan2Md.HtmlRenderer](src/tools/Oocx.TfPlan2Md.HtmlRenderer):

```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.HtmlRenderer -- \
  --input artifacts/comprehensive-demo.md \
  --flavor github

dotnet run --project src/tools/Oocx.TfPlan2Md.HtmlRenderer -- \
  --input artifacts/comprehensive-demo.md \
  --flavor azdo \
  --template src/tools/Oocx.TfPlan2Md.HtmlRenderer/templates/azdo-wrapper.html \
  --output artifacts/comprehensive-demo.azdo.html
```

### Screenshot generator (development tool)

Generate PNG or JPEG screenshots from HTML using Playwright in [src/tools/Oocx.TfPlan2Md.ScreenshotGenerator](src/tools/Oocx.TfPlan2Md.ScreenshotGenerator). Install the browser once after build:

```bash
pwsh src/tools/Oocx.TfPlan2Md.ScreenshotGenerator/bin/Debug/net11.0/playwright.ps1 install chromium --with-deps
```

**Automated screenshot generation (recommended for website):**

### Screenshot Workflows

#### For Release Notes (Simplified)

Use `scripts/generate-release-screenshots.sh` for release notes - it generates a single 580×400 screenshot optimized for release documentation:

```bash
scripts/generate-release-screenshots.sh \
  --plan examples/firewall-with-static-analysis/plan.json \
  --output-prefix feature-065-icons \
  --output-dir docs/features/043-tenant-display-mapping \
  --selector "details:has(summary:has-text('azurerm_role_assignment'))" \
  --render-target github
```

This generates a single PNG file at the specified size (default 580×400) in light mode.

#### For Website (Full Control)

Use `scripts/generate-screenshot.sh` to automate the full workflow (plan → markdown → HTML → screenshots with all variants):

```bash
scripts/generate-screenshot.sh \
  --plan examples/firewall-with-static-analysis/plan.json \
  --output-prefix firewall-example \
  --selector "details:has(summary:has-text('azurerm_firewall'))" \
  --thumbnail-width 580 --thumbnail-height 400 \
  --lightbox-width 1200 --lightbox-height 900 \
  --render-target azdo \
  --open-details-selector "details"
```

This generates 12 screenshot files (thumbnail/lightbox × light/dark × 1x/2x DPI).

**Manual usage examples** (formats: png default, jpeg; WebP deferred):

```bash
# Default viewport (1920x1080), output derived from input name
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html

# Custom viewport
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/screenshot-1280x720.png \
  --width 1280 \
  --height 720

# Full-page capture
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/full-report.png \
  --full-page

# JPEG with quality
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/screenshot.jpg \
  --quality 85

# Capture specific resource by Terraform address
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/resource.png \
  --target-terraform-resource-id "azurerm_storage_account.example"

# Capture by selector with expanded details
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/firewall.png \
  --target-selector "details:has(summary:has-text('azurerm_firewall'))" \
  --open-details "details"
```

### Terraform show renderer (development tool)

Generate terminal-style output that mirrors `terraform show` for creating "before tfplan2md" examples. The default output includes ANSI color; add `--no-color` for plain text.

```bash
# Colored output
dotnet run --project src/tools/Oocx.TfPlan2Md.TerraformShowRenderer -- \
  --input src/tests/Oocx.TfPlan2Md.Tests/TestData/TerraformShow/plan1.json \
  --output artifacts/terraform-show-plan1.txt

# Plain text (no ANSI)
dotnet run --project src/tools/Oocx.TfPlan2Md.TerraformShowRenderer -- \
  --input src/tests/Oocx.TfPlan2Md.Tests/TestData/TerraformShow/plan1.json \
  --no-color \
  --output artifacts/terraform-show-plan1.nocolor.txt
```

## Example Output

All generated markdown is automatically validated and linted for correct formatting. Special characters in resource names and attribute values are properly escaped to ensure tables and headings render correctly on GitHub and Azure DevOps.

```markdown
# Terraform Plan Report

Generated by tfplan2md 0.30.0 (a1b2c3d) on 2026-01-03 14:23:15 UTC | Terraform 1.14.0

## Summary

| Action | Count | Resource Types |
|--------|-------|----------------|
| ➕ Add | 3 | 1 azurerm_resource_group<br/>2 azurerm_storage_account |
| 🔄 Change | 1 | 1 azurerm_key_vault |
| ♻️ Replace | 1 | 1 azuredevops_git_repository |
| ❌ Destroy | 1 | 1 azurerm_virtual_network |
| **Total** | **6** | |

## Resource Changes

### Module: root

#### ➕ azurerm_resource_group.main

**Summary:** `example-rg` (`westeurope`)

<details>

| Attribute | Value |
|-----------|-------|
| location | `westeurope` |
| name | 🆔 `example-rg` |

</details>

#### 🔄 azurerm_storage_account.logs

**Summary:** `stlogs` | Changed: custom_data, tags.environment

<details>

| Attribute | Before | After |
|-----------|--------|-------|
| tags.environment | `dev` | `production` |

</details>

<details>
<summary>Large values: custom_data (5 lines, 2 changed)</summary>

##### **custom_data:** — `azurerm_linux_virtual_machine.web`

<pre style="font-family: monospace; line-height: 1.5;"><code>#!/bin/bash
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: -4px;">echo "Installing<span style="background-color: #ffc0c0; color: #24292e;"> v1.0</span>"</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: -4px;">echo "Installing<span style="background-color: #acf2bd; color: #24292e;"> v2.0</span>"</span>
apt-get update
apt-get install -y nginx
</code></pre>

</details>
```

## Examples

A comprehensive demo is available in the repository:

```bash
# View the demo report (Docker - mount examples from cloned repo)
docker run --rm -v $(pwd)/examples:/examples oocx/tfplan2md /examples/comprehensive-demo/plan.json \
  --principals /examples/comprehensive-demo/demo-principals.json

# View the demo locally
dotnet run --project src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj -- \
  examples/comprehensive-demo/plan.json \
  --principals examples/comprehensive-demo/demo-principals.json
```

The demo includes:
- Module grouping (root, module.network, module.security, nested modules)
- All action types (create, update, replace, replace and keep the old object, delete, no-op, forget)
- Firewall rule semantic diffing
- Network security group rule semantic diffing
- Role assignments with principal mapping
- Sensitive value handling
- Complex nested attributes

See [examples/comprehensive-demo/README.md](examples/comprehensive-demo/README.md) for details.

## Built-in Templates

Select a built-in report template with the `--template` flag:

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md --template summary
```

Available templates:
- `default` (implicit when not specified): Full report with resource changes
- `summary`: Compact summary with Terraform version, plan timestamp, and action counts only

### Resource-Specific Templates

For complex resources like firewall rule collections, tfplan2md provides resource-specific templates that show semantic diffs instead of confusing index-based changes. The default renderer (used by the CLI) applies resource-specific templates automatically when a matching template is available while composing fallback attribute tables and `Large values` sections so unconsumed attributes, updates, tags, findings, and actions are never dropped.

**Currently supported:**
- `azapi_resource` - Flattens JSON body into dot-notation tables with before/after comparison for updates and replacements, top-level fallback attributes, Output Values, and reliable documentation links to Microsoft Learn for 92 Azure resource types across 37 services
- `azapi_update_resource` - Applies intelligent attribute grouping and array rendering to partial Azure resource updates; includes fallback top-level attributes and Azure API documentation links
- `azurerm_firewall_application_rule_collection` - Shows application firewall rules with FQDNs, protocols (HTTP/HTTPS/MSSQL), source addresses, and collection attribute changes
- `azurerm_firewall_network_rule_collection` - Shows network firewall rules with protocols, ports, IP addresses, and collection attribute changes
- `azurerm_firewall_policy_rule_collection_group` - Shows one section per rule collection (NAT, network, application) with merged source and destination columns and IP groups by name
- `azurerm_network_security_group` - Shows security rule changes with semantic diffing, complete source/destination address and port lists, uncolumned rule properties, and resource attributes
- `azurerm_role_assignment` - Displays human-readable role names, scopes, principal information, ABAC condition analysis, and fallback large/extra attributes
- `azuredevops_build_definition` - Shows pipeline variables, triggers, repository configuration, schedules, and jobs as structured tables with secret variable protection and unconsumed attributes
- `azuredevops_variable_group` - Shows all variables (regular and secret) with metadata and fallback attributes, hiding only secret values

Example output for a firewall rule update:

```markdown
### 🔄 azurerm_firewall_network_rule_collection.web_tier

**Collection:** `web-tier-rules` | **Priority:** 100 | **Action:** Allow

#### Rule Changes — `azurerm_firewall_network_rule_collection.web_tier`

| | Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports |
|---|-----------|-----------|------------------|----------------------|-------------------|
| ➕ | allow-dns | UDP | 10.0.1.0/24, 10.0.2.0/24 | 168.63.129.16 | 53 |
| 🔄 | allow-http | TCP | 10.0.1.0/24, 10.0.3.0/24 | * | 80 |
| ❌ | allow-ssh-old | TCP | 10.0.0.0/8 | 10.0.2.0/24 | 22 |
```

Unchanged rules and parent-child rows are hidden on update and replace; `--show-unchanged-values` shows them with ⏺️. When all child rows of an updated or replaced parent-child resource (such as route table routes, VNet subnets, or NSG rules) are unchanged, the section heading remains and displays `_{count} <items> unchanged._`.

See [docs/features/001-resource-specific-templates/specification.md](docs/features/001-resource-specific-templates/specification.md) for details on resource-specific renderers.

## Development

### Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) (for container builds and integration tests)
- [Git](https://git-scm.com/)

### Getting Started

```bash
# Clone the repository
git clone https://github.com/oocx/tfplan2md.git
cd tfplan2md

# Restore tools (including Husky for git hooks)
dotnet tool restore

# Install git hooks
dotnet husky install

# Build and test
dotnet build
dotnet test

Tests use **TUnit** with **AwesomeAssertions** for fluent, readable assertions.

### Coverage Helpers

Use the helper scripts to summarize coverage from Cobertura output:

```bash
# Print overall line/branch coverage
scripts/coverage-summary.sh

# List lowest branch coverage classes (default 30, can pass a count)
scripts/coverage-low-branches.sh 20
```
```

### Pre-commit Hooks

This project uses [Husky.Net](https://github.com/alirezanet/Husky.Net) for git hooks:

- **pre-commit**: Runs `dotnet format --verify-no-changes` and `dotnet build` (enforces code style and quality metrics)
- **commit-msg**: Validates commit messages follow [Conventional Commits](https://www.conventionalcommits.org/) format

**Code quality checks:** The build enforces cyclomatic complexity (≤15), maintainability index (≥20), and line length (≤160 characters). See [docs/development.md](docs/development.md) for details.

### Docker Build

```bash
docker build -t tfplan2md .
```

## Contributing

Bug reports, feature ideas and feedback are very welcome. Please
[open an issue](https://github.com/oocx/tfplan2md/issues/new/choose) or start a
[discussion](https://github.com/oocx/tfplan2md/discussions).

Pull requests that implement features or fix bugs are not accepted.
[CONTRIBUTING.md](CONTRIBUTING.md) explains why.
[docs/development.md](docs/development.md) describes how the project is built.

## CI/CD

This project uses GitHub Actions for continuous integration and deployment:

| Workflow | Trigger | Purpose |
|----------|---------|----------|
| **PR Validation** | Pull requests to `main` | Format check, build, test, coverage enforcement, vulnerability scan |
| **Coverage Data** | Push to `main` | Publish coverage badge + history to `coverage-data` branch |
| **CI** | Push to `main` | Auto-version with [Versionize](https://github.com/versionize/versionize) when Docker-relevant files change |
| **Release** | Version tags (`v*`) | Create GitHub Release, build and push Docker image |
| **CodeQL** | Push/PR to `main`, weekly schedule | Static analysis security scanning (C# source code) — managed by GitHub's CodeQL default setup |

### Code Coverage

Code coverage is automatically collected and enforced on every pull request:

- **Coverage badge**: The [![Coverage](https://raw.githubusercontent.com/oocx/tfplan2md/coverage-data/assets/coverage-badge.svg)](https://raw.githubusercontent.com/oocx/tfplan2md/coverage-data/docs/coverage/history.json) badge in the README shows current line coverage percentage
- **Coverage thresholds**: PRs must maintain or improve code coverage (currently 84.48% line coverage and 72.80% branch coverage)
- **Coverage history**: Historical coverage data is published to the `coverage-data` branch at [docs/coverage/history.json](https://raw.githubusercontent.com/oocx/tfplan2md/coverage-data/docs/coverage/history.json)
- **Coverage reports**: Detailed HTML coverage reports are available as workflow artifacts
- **Maintainer override**: PRs can bypass coverage requirements using the `coverage-override` label when justified

### Versioning

Versioning is automated using [Conventional Commits](https://www.conventionalcommits.org/):

- `feat:` commits bump the **minor** version
- `fix:` commits bump the **patch** version
- `BREAKING CHANGE` or `!` bumps the **major** version

## About the Development Team

### Mathias Raacke - Project Maintainer

<img src="assets/profile.jpg" alt="Mathias Raacke" width="150" height="150" align="right" style="border-radius: 50%; object-fit: cover; margin-left: 20px;" />

Mathias Raacke develops software professionally since 2000 and uses .net and c# since 2003. He currently works at [Diamant Software](https://www.diamant-software.de) as part of the Platform-Team that provides Azure Landingzones for the Diamant Software SaaS solution. The Diamant Software Azure platform is developed with 100% IaC and Terraform. Before he moved to the Platform Team, he has been working as software-architect at Diamant since 2012. In the past, Mathias used to work as independent trainer and consultant for .NET development and software architecture, and he developed the WPF localization addin NLocalize for Visual Studio with his own former company Neovelop GmbH.

[![LinkedIn](https://img.shields.io/badge/LinkedIn-mathiasraacke-0A66C2?logo=linkedin&logoColor=white)](https://www.linkedin.com/in/mathiasraacke/) [![GitHub](https://img.shields.io/badge/GitHub-oocx-181717?logo=github&logoColor=white)](https://github.com/oocx) [![YouTube](https://img.shields.io/badge/YouTube-Channel-FF0000?logo=youtube&logoColor=white)](https://www.youtube.com/channel/UCksGVtTPuok5ub267_mgVPA) [![Bluesky](https://img.shields.io/badge/Bluesky-oocx-1185FE?logo=bluesky&logoColor=white)](https://bsky.app/profile/oocx.bsky.social) [![Microsoft Certified](https://img.shields.io/badge/Microsoft-Certified-00A4EF?logo=microsoft&logoColor=white)](https://learn.microsoft.com/en-us/users/mathiasraacke/transcript/drl3qhq482qr91p)

### AI Development Partners

<img src="assets/github-copilot.png" alt="AI development partner" width="150" height="150" align="right" style="border-radius: 50%; object-fit: cover; margin-left: 20px; background: #d0d0d0" />

Effectively all of this project's code, tests and documentation were written by AI
agents working through a structured, role-based workflow: requirements, architecture,
test planning, implementation, documentation, review, UAT and release each run as a
distinct role with its own boundaries and deliverables. The workflow is documented in
[docs/workflow.md](docs/workflow.md) and defined in [`.agents/`](.agents/).

Models are assigned by what an error at that stage costs to unwind, not by preference:

- **Claude Opus** - requirements, bug analysis, architecture, and the workflow
  itself, where a mistake propagates through every later stage
- **Claude Sonnet** - implementation, test planning, release and UAT, where the work is
  constrained by an approved specification and mistakes surface in review or CI
- **Claude Haiku** - task planning, documentation, and the search and test runs that
  only need a pass or a path back
- **GPT-6.2 (Codex)** - code review, deliberately in a different model family from the
  author, so the review tests the code instead of ratifying the reasoning that produced it

[![Built with Claude Code](https://img.shields.io/badge/Built%20with-Claude%20Code-D97757?logo=anthropic&logoColor=white)](https://claude.com/claude-code) [![Reviewed by Codex](https://img.shields.io/badge/Reviewed%20by-Codex-000000?logo=openai&logoColor=white)](https://developers.openai.com/codex/cli)

## License

MIT
