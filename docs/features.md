# Features

This document describes the features of `tfplan2md` from a user perspective.

## Overview

`tfplan2md` is a CLI tool that converts Terraform plan JSON files into human-readable markdown reports. It is designed primarily for use in CI/CD pipelines and is distributed as a Docker image.

## Debug Output

**Status:** ✅ Implemented

tfplan2md can append diagnostic information to reports to help troubleshoot issues and understand the tool's behavior. Enable debug mode with the `--debug` flag to append a "Debug Information" section at the end of the markdown report.

### Features

- **Command-line flag**: Single `--debug` flag enables all diagnostics
- **Output location**: Debug information is appended to the markdown report in a collapsible `<details>` block (collapsed by default)
- **Collapsible format**: Debug section is wrapped in a `<details>` block to reduce visual clutter while keeping information accessible (Feature 087)
- **Principal mapping diagnostics**:
  - Load status (success/failure) and file path
  - Count of principals by type (users, groups, service principals)
  - Failed ID resolutions with resource context showing which resource referenced each missing ID
- **Template resolution diagnostics**: Shows which templates (custom, built-in resource-specific, or default) were used for each resource type
- **Non-intrusive**: No impact when debug flag is not used

### Usage

```bash
# Enable debug output
tfplan2md --debug plan.json

# With principal mapping
tfplan2md --debug --principal-mapping principals.json plan.json -o report.md

# Docker
docker run -v $(pwd):/data oocx/tfplan2md --debug /data/plan.json
```

### Debug Output Example

When `--debug` is enabled, the report includes a collapsible section like:

```markdown
<details>
<summary>🐛 Debug Information</summary>
<br>

### Principal Mapping

Principal Mapping: Loaded successfully from 'principals.json'
- Found 45 principals

Failed to resolve 2 principal IDs:
- `12345678-1234-1234-1234-123456789012` (referenced in `azurerm_role_assignment.example`)
- `87654321-4321-4321-4321-210987654321` (referenced in `azurerm_role_assignment.reader`)

### Template Resolution

- `azurerm_firewall_network_rule_collection`: Built-in resource-specific template
- `azurerm_role_assignment`: Built-in resource-specific template
- `azurerm_storage_account`: Default template

</details>
```

The debug information is collapsed by default to reduce visual clutter in PR reviews, but can be expanded by clicking the "🐛 Debug Information" summary line. This helps diagnose principal mapping failures and verify which templates are being applied to each resource type.

## Output Display Enhancements

**Status:** ✅ Implemented (Feature 087)

tfplan2md includes display enhancements that improve readability and user experience in markdown reports, particularly for PR reviews:

### Collapsible Debug Section

The debug information section (enabled with `--debug` flag) is displayed in a collapsed `<details>` block by default to reduce visual clutter while keeping debug information accessible when needed.

**Benefits:**
- **Cleaner reports**: Debug information doesn't dominate the visible report
- **Accessible when needed**: Users can expand the section by clicking the summary line
- **Professional appearance**: Reports look clean in PR reviews, especially when multiple modules are being reviewed

**Implementation:** The debug section is wrapped in `<details>` tags with `<summary>🐛 Debug Information</summary>` and is collapsed by default (no `open` attribute).

### Concise Summary Table

The Summary table only includes rows for actions and refactoring operations whose count is greater than zero, and adds dedicated rows for `⏏️ Replace, keep old` (replacements that leave the old object in place, separate from `♻️ Replace`), `⏏️ Forget` (resources removed from Terraform state via `removed` blocks with `destroy = false`, separate from `❌ Destroy`), `📥 Import`, and `🔀 Move` operations when present. When no row would have any content, the table is replaced by a simple "No changes" message instead of being shown empty.

**Refactoring & Deposed Instance Handling:**

- **Imports (`importing`)**: Recognizes ID-based imports (`importing.id`), Terraform 1.12+/1.14+ identity-based imports (`importing.identity`, rendered as `Identity:` `key`=`value` and masked to `Identity: (sensitive)` when sensitivity applies unless `--show-sensitive` is passed), and unknown-target imports (`importing.unknown: true`, rendered as `(known after apply)`), including on `no-op` resources.
- **Moves (`previous_address`)**: `actions = ["no-op"]` paired with `previous_address` renders neutrally as pending (`✅ Ready` and `🔀 Moved from ...` without a premature "already moved" warning), since Terraform omits `previous_address` once recorded in state.
- **Deposed objects (`deposed`)**: Predecessors from `create_before_destroy` retain distinct `(deposed <code>{key}</code>)` labels in resource summaries and `(deposed {key})` suffixes in per-resource headings. When both a live instance and one or more deposed objects share an address, SARIF findings and lifecycle action associations prefer the live instance cleanly without duplicate-address collisions.

**Example (plan with adds, imports, and moves only):**
```markdown
## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 2 | 1 azurerm_resource_group<br/>1 azurerm_virtual_network |
| 📥 Import | 2 | 1 azurerm_resource_group<br/>1 azurerm_storage_account |
| 🔀 Move | 1 | 1 azurerm_virtual_network |
| **Total** | **2** | |
```

**No-changes example:**
```markdown
## Summary

No changes
```

**Benefits:**
- **Cleaner tables**: Zero-count action rows no longer clutter the summary
- **Visibility for refactoring**: Imports and moves are now first-class entries in the summary
- **Professional appearance**: No-changes plans show a clean, simple message

**Implementation:** The renderer hides any row whose `ActionSummary.Count` is 0; if all rows are filtered out, "No changes" is rendered instead of the table. The Resource Changes section is omitted when there are no module changes to display.

### User Experience

These enhancements make tfplan2md reports cleaner, more professional, and easier to scan, especially in PR reviews where:
- Debug information may be enabled for troubleshooting but shouldn't clutter the main view
- Many plans may have no changes (e.g., unaffected modules in infrastructure monorepos)
- Reviewers need to quickly identify which modules have changes and which don't

## Markdown to HTML Renderer (Dev Tool)

**Status:** ✅ Implemented

A standalone .NET tool located at [src/tools/Oocx.TfPlan2Md.HtmlRenderer](../src/tools/Oocx.TfPlan2Md.HtmlRenderer) converts tfplan2md markdown reports into HTML fragments or complete documents. This tool approximates GitHub and Azure DevOps rendering, enabling:

- **Automated validation** - Verify markdown renders correctly on target platforms
- **Website examples** - Generate HTML versions of demo reports
- **Visual testing** - Create HTML for screenshot generation and regression testing
- **Documentation** - Produce standalone HTML versions of reports for sharing

### Report Metadata Display

**Status:** ✅ Implemented

Every report includes metadata about the tfplan2md build used to generate it, displayed in the header alongside Terraform version information:

- **Version information**: Shows tfplan2md semantic version (e.g., "0.30.0")
- **Build identification**: Includes short git commit hash (7 characters) for traceability; a binary built without git metadata (for example the Docker image, whose build context has no `.git`) shows `(unknown)`
- **Generation timestamp**: UTC timestamp when the report was generated
- **Single line format**: `Generated by tfplan2md X.Y.Z (abc1234) on YYYY-MM-DD HH:MM:SS UTC | Terraform 1.14.0`
- **CLI suppression**: Use `--hide-metadata` flag to suppress the entire metadata line
- **Test stability**: Metadata provider can be mocked for deterministic snapshot tests

**Usage:**
```bash
# Default (metadata displayed)
tfplan2md plan.json

# Suppress metadata line
tfplan2md plan.json --hide-metadata
```

**Example output:**
```markdown
# Terraform Plan Report

Generated by tfplan2md 0.30.0 (a1b2c3d) on 2026-01-03 14:23:15 UTC | Terraform 1.14.0

## Summary
...
```

### Features

- **Two HTML flavors**: `github` (strips inline styles to match GitHub's sanitization) and `azdo` (preserves inline styles for Azure DevOps compatibility)
- **Fragment or complete documents**: Generate HTML fragments for embedding, or complete HTML documents using wrapper templates
- **Platform-specific rendering**:
  - **GitHub flavor**: Strips `style` attributes from inline HTML (matching GitHub's security policy)
  - **Azure DevOps flavor**: Preserves inline styles for proper diff highlighting and theme-adaptive styling
- **Dark theme support**: Azure DevOps wrapper template supports both light and dark themes via `data-theme` attribute
- **Default wrapper templates**: Includes example templates with platform-approximating CSS and syntax highlighting via Highlight.js
- **Automatic output naming**: Derives output filename from input if not specified (e.g., `report.md` → `report.github.html`)

### CLI Options

| Option | Description |
|--------|-------------|
| `--input`, `-i <file>` | Path to input markdown file (required) |
| `--output`, `-o <file>` | Output HTML file path (auto-derived if omitted) |
| `--flavor`, `-f <github\|azdo>` | Target HTML flavor (required) |
| `--template`, `-t <file>` | Wrapper template file with `{{content}}` placeholder (optional) |
| `--help`, `-h` | Display help information |
| `--version`, `-v` | Display version information |

### Usage Examples

**Generate GitHub-flavored HTML fragment:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.HtmlRenderer -- \
  --input artifacts/comprehensive-demo.md \
  --flavor github
# Output: artifacts/comprehensive-demo.github.html
```

**Generate complete Azure DevOps document with template:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.HtmlRenderer -- \
  --input artifacts/comprehensive-demo.md \
  --flavor azdo \
  --template src/tools/Oocx.TfPlan2Md.HtmlRenderer/templates/azdo-wrapper.html \
  --output artifacts/comprehensive-demo.azdo.html
```

### Wrapper Templates

Wrapper templates are HTML files containing a `{{content}}` placeholder where the rendered markdown will be inserted. The tool includes two example templates:

- **github-wrapper.html**: GitHub-style CSS and color scheme
- **azdo-wrapper.html**: Azure DevOps-style CSS and color scheme with theme support
  - Light theme (default): Uses `data-theme="light"` attribute and light color palette
  - Dark theme: Uses `data-theme="dark"` attribute and dark color palette
  - Defines `--palette-neutral-10` CSS variable for theme-adaptive borders matching Azure DevOps behavior

Both templates include:
- Responsive HTML5 structure
- Platform-approximating CSS styles
- Highlight.js integration for syntax highlighting (via CDN)
- Proper emoji rendering support

## HTML Screenshot Generator (Dev Tool)

**Status:** ✅ Implemented

A standalone .NET tool located at [src/tools/Oocx.TfPlan2Md.ScreenshotGenerator](../src/tools/Oocx.TfPlan2Md.ScreenshotGenerator) that generates screenshots from HTML files using Playwright and Chromium. This tool enables visual regression testing, documentation screenshot generation, and automated testing workflows by converting HTML reports into image files.

### Resource Visual Enhancements

**Status:** ✅ Implemented

All resources in generated reports are wrapped in styled `<details>` blocks with consistent border styling to improve visual hierarchy and scanability:

- **Theme-adaptive borders**: Uses Azure DevOps CSS variable `--palette-neutral-10` with fallback to `#999` (applied as inline styles: `border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153))`)
- **Platform-specific handling**:
  - **Azure DevOps**: Preserves inline styles with automatic theme adaptation
    - **Light theme**: Borders use light gray from Azure DevOps theme system
    - **Dark theme**: Borders automatically adjust to subtle dark gray for comfortable viewing
  - **GitHub**: Strips inline styles (GitHub's markdown renderer removes them), but semantic structure remains intact
- **Consistent application**: All resource types use the same border styling
- **Expandable resources**: Resources without existing details blocks use `<details open>` to remain expanded by default
- **No nested borders**: Only the outermost resource block gets borders; nested details (for large attributes) remain unstyled

**Visual effect in Azure DevOps:**
Each resource appears in a bordered box that automatically adapts to the user's selected theme (light or dark), making it easy to scan multiple resources and understand the structure at a glance without visual strain.

**Visual effect in GitHub:**
Borders are not visible (styles stripped), but the semantic structure and content remain unchanged.

### Features

- **Multiple image formats**: PNG (default) and JPEG with configurable quality (WebP deferred per maintainer request)
- **Flexible viewport control**: Default 1920x1080 viewport with customizable dimensions via `--width` and `--height`
- **Full-page capture**: Captures entire scrollable content with variable height using `--full-page` flag
- **Partial capture**: Target specific elements for documentation screenshots:
  - **By Terraform resource address**: Use `--target-terraform-resource-id <address>` to capture a specific resource
  - **By selector**: Use `--target-selector <selector>` for flexible element matching (Playwright selector syntax)
  - **Union bounding box**: When multiple elements match, captures the union of their bounding boxes
  - **Error handling**: Fails with clear error message when target is not found
- **Automatic output naming**: Derives output filename from input if not specified (e.g., `report.html` → `report.png`)
- **Format detection**: Determines image format from output filename extension or explicit `--format` parameter
- **Browser automation**: Uses Playwright for reliable, cross-platform Chromium automation

### CLI Options

| Option | Description |
|--------|-------------|
| `--input`, `-i <file>` | Path to input HTML file (required) |
| `--output`, `-o <file>` | Output image file path (auto-derived if omitted) |
| `--width`, `-w <pixels>` | Viewport width in pixels (default: 1920) |
| `--height`, `-h <pixels>` | Viewport height in pixels (default: 1080; ignored if `--full-page` is set) |
| `--full-page`, `-f` | Capture full scrollable page height (default: false) |
| `--target-terraform-resource-id <address>` | Capture only the resource matching the Terraform address |
| `--target-selector <selector>` | Capture only elements matching a Playwright selector |
| `--open-details <selector>` | Open `<details>` elements matching selector before capture (Playwright syntax) |
| `--device-scale-factor <factor>` | Device scale factor for high-DPI screenshots (e.g., 2 for @2x) |
| `--format <png\|jpeg>` | Image format (auto-detected from output filename if omitted) |
| `--quality`, `-q <0-100>` | JPEG quality setting (default: 90) |
| `--help`, `-h` | Display help information |
| `--version`, `-v` | Display version information |

### Usage Examples

**Default viewport screenshot:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html
# Output: artifacts/comprehensive-demo.github.png (1920x1080)
```

**Custom viewport dimensions:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/screenshot-1280x720.png \
  --width 1280 \
  --height 720
```

**Full-page capture:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/full-report.png \
  --full-page
```

**JPEG with custom quality:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/screenshot.jpg \
  --quality 85
```

**Capture specific resource by Terraform address:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/resource.png \
  --target-terraform-resource-id "azurerm_storage_account.example"
```

**Capture by selector (Playwright syntax):**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/firewall.png \
  --target-selector "details:has(summary:has-text('azurerm_firewall'))"
```

**Capture with expanded details elements:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/firewall-expanded.png \
  --target-selector "details:has(summary:has-text('azurerm_firewall'))" \
  --open-details "details"
```

**High-DPI screenshot (2x):**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.ScreenshotGenerator -- \
  --input artifacts/comprehensive-demo.github.html \
  --output artifacts/firewall@2x.png \
  --target-selector "details:has(summary:has-text('azurerm_firewall'))" \
  --device-scale-factor 2
```

**Notes:**
- Terraform resource targeting matches resources by locating the module heading and resource summary text
- Selector targeting supports full Playwright selector syntax (not limited to CSS)
- When multiple elements match, a single screenshot of their union bounding box is captured
- The `--open-details` option expands `<details>` elements before capture, ensuring proper bounding box calculation
- The tool fails with a clear error if the target is not found

### Automated Screenshot Generation

### Screenshot Generation Workflows

#### Quick Start: Release Notes Screenshots

Use `scripts/generate-release-screenshots.sh` for release documentation - generates a single optimized screenshot:

```bash
scripts/generate-release-screenshots.sh \
  --plan examples/comprehensive-demo/comprehensive-demo.json \
  --output-prefix feature-example \
  --output-dir docs/features/XXX-feature-name \
  --selector "article:has(h2:has-text('azurerm_resource'))" \
  --render-target github
```

Output: Single 580×400 PNG (light mode, 1x DPI) suitable for release notes.

#### Advanced: Website Screenshots

For website screenshots, use the `scripts/generate-screenshot.sh` wrapper script that automates the complete workflow:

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

This script automatically:
- Generates markdown from the plan file
- Renders HTML for both light and dark themes
- Creates screenshots at 1x and 2x DPI
- Generates both thumbnail and lightbox crops
- Handles all ImageMagick cropping operations

### Prerequisites

Before using the screenshot generator, install Chromium browser binaries once after building:

```bash
pwsh src/tools/Oocx.TfPlan2Md.ScreenshotGenerator/bin/Debug/net11.0/playwright.ps1 install chromium --with-deps
```

For CI/CD environments, use the `--with-deps` flag to install system dependencies required by Chromium.

### Diff Format Handling

The tool correctly handles both diff formats generated by tfplan2md (controlled via `--render-target`):

- **`azuredevops` (default)**: Uses inline HTML `<span>` elements with CSS styles for character-level highlighting
  - **Azure DevOps flavor**: Preserves all inline styles (renders as intended)
  - **GitHub flavor**: Strips `style` attributes (content remains readable but loses highlighting)
- **`github`**: Uses markdown code blocks with `diff` language and `+`/`-` markers
  - **Both flavors**: Render identically

This mirrors how these formats behave when posted as comments on actual GitHub PRs and Azure DevOps PRs.

### Technical Details

- **Markdown parser**: Uses [Markdig](https://github.com/xoofx/markdig) with advanced extensions for GFM compatibility
- **Platform approximation**: Post-processes HTML to match platform-specific behaviors (e.g., style attribute stripping for GitHub)
- **Testing**: Integration tests validate rendering of all demo artifacts against both flavors

## Terraform Show Approximation Renderer (Dev Tool)

**Status:** ✅ Implemented

A standalone .NET tool located at [src/tools/Oocx.TfPlan2Md.TerraformShowRenderer](../src/tools/Oocx.TfPlan2Md.TerraformShowRenderer) that generates output approximating `terraform show` from Terraform plan JSON files. This tool is used to create authentic "before tfplan2md" examples for website feature comparison pages.

### Purpose

Website feature pages require side-by-side comparisons showing what Terraform plans look like WITHOUT tfplan2md (raw `terraform show` output) versus WITH tfplan2md (formatted markdown reports). However, the project only has JSON format plan files, not the binary `.tfplan` files that `terraform show` requires.

This tool solves the problem by reading Terraform plan JSON files and producing text output that matches the format, structure, and appearance of real `terraform show` output, including ANSI color codes for authentic terminal rendering.

### Features

- **Authentic output format**: Matches `terraform show` structure and appearance
- **ANSI color support**: Includes terminal color codes (green for additions, yellow for updates, red for deletions)
- **Plain text mode**: `--no-color` flag strips ANSI codes for non-terminal contexts
- **All plan operations**: Supports create, update, delete, replace, read, no-op, and forget (Terraform 1.7+) actions
- **Complete sections**: Generates legend, resource details with attribute diffs, and plan summary
- **Terraform-style formatting**: Proper action symbols (`+`, `~`, `-`, `-/+`, `<=`), indentation, and diff markers
- **Known-after-apply indicators**: Shows `(known after apply)` for computed values
- **Sensitive value handling**: Renders `(sensitive value)` for sensitive attributes
- **Action reasons**: Includes replacement reasons in parentheses when present

### CLI Options

| Option | Description |
|--------|-------------|
| `--input`, `-i <file>` | Path to Terraform plan JSON file (required) |
| `--output`, `-o <file>` | Output text file path (writes to stdout if omitted) |
| `--no-color` | Suppress ANSI color codes (plain text output) |
| `--help`, `-h` | Display help information |
| `--version`, `-v` | Display version information |

### Usage Examples

**Generate colored terminal output:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.TerraformShowRenderer -- \
  --input examples/comprehensive-demo/plan.json \
  --output examples/comprehensive-demo/terraform-show.txt
```

**Plain text without ANSI codes:**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.TerraformShowRenderer -- \
  --input src/tests/Oocx.TfPlan2Md.Tests/TestData/TerraformShow/plan1.json \
  --no-color \
  --output artifacts/terraform-show-plan1.txt
```

**Output to stdout (for piping):**
```bash
dotnet run --project src/tools/Oocx.TfPlan2Md.TerraformShowRenderer -- \
  --input plan.json
```

### Example Output

```
Terraform will perform the following actions:

  # azurerm_storage_account.example will be created
  + resource "azurerm_storage_account" "example" {
      + account_replication_type = "LRS"
      + account_tier             = "Standard"
      + id                       = (known after apply)
      + location                 = "westeurope"
      + name                     = "stexample123"
      + resource_group_name      = "example-rg"
    }

  # azurerm_key_vault.example will be updated in-place
  ~ resource "azurerm_key_vault" "example" {
        id                      = "/subscriptions/.../resourceGroups/rg/providers/Microsoft.KeyVault/vaults/kv"
        name                    = "kv"
      ~ sku_name                = "standard" -> "premium"
        # (10 unchanged attributes hidden)
    }

Plan: 1 to add, 1 to change, 0 to destroy.
```

### Target Audience

This tool is intended for:

- **Website maintainers** generating authentic-looking Terraform output examples
- **Contributors** creating "before" examples when demonstrating new tfplan2md features
- **Documentation writers** showing realistic Terraform output without requiring actual Terraform binary plan files

### Limitations

This is a development tool only, explicitly **not** for production use:

- Does not process actual Terraform binary plan files (`.tfplan`)
- Does not execute Terraform commands or require Terraform installation
- Not distributed in Docker images (source-only tool)
- Not intended for CI/CD pipeline integration

## Architecture Boundary Enforcement

**Status:** ✅ Implemented  
**Since:** Feature 066  
**Specification:** [Feature 066](features/066-architecture-boundary-enforcement/specification.md)

Automated enforcement of architectural layer boundaries using architecture tests. The tfplan2md codebase has clear namespace organization (CLI, Parsing, MarkdownGeneration, Platforms, Providers) representing distinct architectural layers. Architecture tests automatically verify dependency rules between these layers to prevent architectural drift and maintain clean separation of concerns.

### Features

- **Automated boundary enforcement** - Architecture tests run in CI with every PR to catch violations before merge
- **14 architecture rules** - 7 forbidden dependencies + 4 allowed dependencies (documentation) + 3 naming conventions
- **Clear error messages** - Test failures include rule statement, rationale, violations, and links to guidance
- **Fast execution** - All tests complete in ~3 seconds
- **Living documentation** - Rules are documented as executable tests that serve as architectural documentation
- **Known exemptions** - 8 files with documented exemptions for violations requiring refactoring

### Layer Dependency Rules

Key architectural rules enforced by tests:

- ✅ **Parsing** layer must NOT depend on `MarkdownGeneration` (prevents circular dependencies)
- ✅ **Platforms** layer CAN depend on `MarkdownGeneration` (platform-specific rendering uses general infrastructure)
- ✅ **MarkdownGeneration** layer must NOT depend on `Providers` (general rendering independent of specific providers)
- ✅ Exception classes must end with `Exception` suffix (naming convention)

### Usage

Architecture tests run automatically as part of standard test execution:

```bash
# Run all tests (includes architecture tests)
dotnet test

# Run only architecture tests
dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --treenode-filter /*/*/ArchitectureBoundaryTests/*
```

### Documentation

- **Architecture Rules:** [docs/architecture-rules.md](architecture-rules.md) - Complete list of layer definitions and dependency rules
- **ADR:** [ADR-007](adr-007-architecture-boundary-enforcement.md) - Technical decision rationale
- **Test Location:** `src/tests/Oocx.TfPlan2Md.TUnit/Architecture/ArchitectureBoundaryTests.cs`

This is an **internal infrastructure feature** for maintainers and contributors - it does not affect tfplan2md's functionality or user-facing behavior.

## Markdown Quality Validation

**Status:** ✅ Implemented (v0.26.0+)

All generated markdown is validated to ensure correct rendering on GitHub and Azure DevOps:

- **Automated linting** - CI runs markdownlint-cli2 on generated reports
- **Property-based invariants** - Tests verify markdown properties that must always hold (no consecutive blank lines, proper table structure, balanced HTML tags)
- **Snapshot testing** - Detects unexpected changes in output
- **Template isolation testing** - Each template is tested independently
- **Fuzz testing** - Edge cases (special characters, Unicode, long values) are automatically tested
- **Docker-based tools** - No local tool dependencies required

See [docs/markdown-specification.md](markdown-specification.md) for the supported markdown subset and [docs/testing-strategy.md](testing-strategy.md) for testing details.

## Consistent Value Formatting

**Status:** ✅ Implemented

To improve readability and scannability, `tfplan2md` uses a consistent formatting strategy across all reports:

- **Data Values**: All actual data values (resource names, IP addresses, configuration settings) are formatted as `inline code` (backticks). This makes them visually distinct from labels and descriptions.
- **Labels & Keys**: Attribute names, table headers, and descriptive text are rendered as plain text.
- **Summaries**: Resource summaries use code formatting for all identifiers and configuration values (e.g., `name`, `resource_group`, `location`).
- **Diffs**: Large value diffs support both styled HTML (`azuredevops` target) and simple text (`github` target) formats, configurable via `--render-target` CLI option.

This ensures that the most important information—the values changing in your infrastructure—always stands out.

### Semantic Icons for Naming Attributes

**Status:** ✅ Implemented

Common naming attributes are enhanced with semantic icons to improve visual scanning and clarity:

- **Resource names** (`name` attribute): 🆔 icon (ID button)
  - Applied across all providers to the `name` attribute
  - Format: `🆔 my-resource-name`
  - Helps quickly identify resource names in tables and summaries

- **Azure resource group names** (`resource_group_name` attribute): 📁 icon (folder)
  - Applied to `resource_group_name` in Azure resources
  - Format: `📁 my-resource-group`
  - Provides visual distinction for resource group references

**Formatting rules:**
- Icons use a non-breaking space (`&nbsp;`) between the icon and the value
- The value itself is still wrapped in backticks for consistency with other code values
- Icons appear in both attribute tables and resource summary lines
- Context-aware: Icons are only applied to the specific attributes, not to all uses of those strings

**Example in attribute table:**
```markdown
| Attribute | Value |
|-----------|-------|
| name | 🆔 `storage-account-prod` |
| resource_group_name | 📁 `rg-production` |
| location | `eastus` |
```

**Example in resource summary:**
```markdown
#### ➕ azurerm_storage_account.example

**Summary:** 🆔 `storage-prod` in 📁 `rg-demo` (eastus)
```

These icons complement the existing semantic icon system for other value types (🌐 for IPs, 🔌 for ports, 👤 for users, etc.).

## Universal Azure Resource ID Formatting

**Status:** ✅ Implemented

Long Azure resource IDs from the `azurerm` provider are rendered as readable scopes instead of raw GUID paths and are kept inside attribute tables (not relegated to the “Large attributes” section).

- **Automatic detection**: Pattern-based detection recognizes subscription, resource group, and resource IDs across all `azurerm` resources.
- **Readable output**: IDs are formatted via `AzureScopeParser`, with semantic icons and values wrapped as inline code (e.g., Key Vault `🆔 kv-demo` in resource group `📁 rg-demo` of subscription `🔑 00000000-0000-0000-0000-000000000000`).
- **Stays in tables**: Azure IDs are exempt from large-value classification, so even very long IDs remain in the main attribute table.
- **Model-driven routing**: Large-value classification is computed in C#, and templates rely on `attr.is_large` without needing provider context.
- **Summaries included**: Resource summaries use the same formatting, preventing raw IDs from appearing in the header lines.
- **Non-Azure unaffected**: Other providers still render values as backticked inline code.

**Before:**
````markdown
| Attribute | Value |
|-----------|-------|
| key_vault_id | `/subscriptions/.../resourceGroups/.../providers/Microsoft.KeyVault/vaults/kv-demo` |
````

**After:**
````markdown
| Attribute | Value |
|-----------|-------|
| key_vault_id | Key Vault `🆔 kv-demo` in resource group `📁 rg-demo` of subscription `🔑 00000000-0000-0000-0000-000000000000` |
````

## Custom Report Title

**Status:** ✅ Implemented

Users can provide a custom title for generated reports via the `--report-title` CLI option. This allows for better context when sharing reports or distinguishing between different pipeline runs.

- **Contextual Titles**: Add repository names, environment identifiers, or purpose (e.g., "Drift Detection") to the report title.
- **Automatic Escaping**: Special characters in titles are escaped exactly once when the heading is rendered, so a title such as `repo (__default)` displays as written.
- **Template Support**: The custom title is used by both built-in templates (`default` and `summary`).
- **Fallback**: If no title is provided, the built-in templates fall back to their default titles (e.g., "Terraform Plan Report").

Example:
```bash
tfplan2md plan.json --report-title "Drift Detection Results"
```

## Input

- **Stdin (default)**: Read Terraform plan JSON from standard input
  ```bash
  terraform show -json plan.tfplan | tfplan2md
  ```
- **File path**: Read from a file specified as an argument
  ```bash
  tfplan2md plan.json
  ```

## Output

- **Stdout (default)**: Write markdown to standard output
- **File**: Write to a file using the `--output` flag
  ```bash
  tfplan2md plan.json --output plan.md
  ```

- **HTML** (2.0 pre-release): Write a self-contained HTML report instead of, or in addition to, markdown; see
  [HTML Report](#html-report-20-pre-release)

## HTML Report (2.0 pre-release)

**Status:** pre-release, from `2.0.0-beta.1`. 1.x versions do not have it.

The HTML report shows the same facts as the markdown report, in one file that is easier to work with when a plan is
large. It has no external references and makes no network requests, so it can be opened from disk, attached to a pull
request or stored as a pipeline artifact.

### Creating it

| Command | Result |
|---------|--------|
| `tfplan2md plan.json --format html --output plan.html` | Only the HTML report |
| `tfplan2md plan.json --format html > plan.html` | The same, through stdout |
| `tfplan2md plan.json --output plan.md --html-output plan.html` | Both reports from one run |

The default stays markdown. The file extension never changes the format: `--output plan.html` alone writes markdown.

### What it offers

- **Verdict** at the top: destroyed and replaced resources, replaced objects that stay in place without Terraform,
  failed checks, critical and high findings, and plan errors
- **Navigator** beside the report on wide pages: each module with its change counts and a bar of their mix, each
  resource with a link of its own that also opens its section, and a mark with the number and highest severity of its
  findings
- **Filters** by action, module, provider, type and "has findings", with a live count of what is shown
- **Expand all / Collapse all**, "Changed attributes only" (with `--show-unchanged-values`), and an inline or
  side-by-side layout for the diffs of large values, with the changed words highlighted
- **Popovers** on hover, focus or click: the full ID behind a name, the findings of an attribute, a preview of a large
  value, and what a well-known port is used for
- **Change map** at the end of the summary, from 50 resources: one square per resource, grouped by module and sorted by
  risk, with a mark for findings. A square opens the resource's card. Resources hidden by a filter are dimmed
- **Replacement causes:** if one replacement leads to other replacements or changes, a drawing connects them and starts
  with the edit that comes first, with its old and new value. A table below it has the same data. References through module inputs and outputs are followed
- **Same change, many resources:** five or more resources of one type that change in the same way form a group. It shows
  the change once and lists the resources that also change something else. Each resource keeps its own card, and a
  filter can hide the equal ones
- **Resource previews:** a name or ID that belongs to another resource of the plan opens a small card with that
  resource's change, its findings and a link. For an identity or group it also lists its role assignments and members in
  this plan
- **Network map:** the card of a virtual network shows its address space and subnets to scale, before and after the change,
  from inline and separate `azurerm_subnet` resources. It warns about subnets that overlap or are outside the address
  space, and about a peered network with the same addresses
- **Traffic matrix:** the card of a network security group shows which source reaches which port, before and after the
  change, for both directions. It counts Azure's default rules and separate `azurerm_network_security_rule` resources.
  Each result names the rule that decides it, and opens the rule on hover, focus or click. If the plan does not show
  whether a rule applies, the result is "Not certain". It warns if the plan opens port 22, 3389, 5985 or 5986 to the
  Internet, and if a changed rule never takes effect because earlier rules cover all of its traffic. The results and
  warnings are about IPv4 unless a rule names an IPv6 address
- **Access tree:** if a plan changes at least one of two or more Azure role assignments, a section before the resource
  changes shows management groups, subscriptions, resource groups and resources with their role assignments, also
  eligible ones. Select an identity to see each scope it reaches, and which access is inherited from where. It warns if
  an identity gets a role at a wider scope than before, or a role that can give access to others: Owner, User Access
  Administrator or Role Based Access Control Administrator
- **Conditional Access flow:** the card of a policy (`azuread_conditional_access_policy`, or the same policy as
  `msgraph_resource`) shows who, to what, when and then, with what is excluded. It warns if a user, group or role is newly
  excluded, a grant control is removed, or a policy no longer works because it is off or report-only
- **Lifecycle timeline:** the card of an `azurerm_storage_management_policy` shows how long each rule keeps data in each
  tier and when it deletes it, before and after. It warns if data is deleted earlier, if a rule that deletes data applies
  to more data, for example because a prefix is removed, or if data leaves a tier before its minimum time, which costs a
  fee. A new limit that counts from another event, such as creation instead of the last change, is noted with both limits
- **Review notes:** the warnings of these five views stand in the card, and "Review before applying" links to them
- **Value explanations** for IPv4 ranges, durations such as `P14D`, the schedules of Container Apps jobs, storage
  replication types and App Service plan sizes. If the value changes, the explanation compares both sides
- **Search**, copy buttons and keyboard navigation (`/`, `j`, `k`, `e`)
- **Light and dark theme**

Everything except search, copying and keyboard navigation works without JavaScript, because some viewers block scripts.

### Switching views on and off

During the beta, all of these views are on. Each has two options:

| View | On | Off |
|------|----|-----|
| Change map | `--html-change-map` | `--no-html-change-map` |
| Same change, many resources | `--html-same-changes` | `--no-html-same-changes` |
| Replacement causes | `--html-replacement-causes` | `--no-html-replacement-causes` |
| Resource previews | `--html-resource-previews` | `--no-html-resource-previews` |
| Network map | `--html-network-map` | `--no-html-network-map` |
| Traffic matrix | `--html-traffic-matrix` | `--no-html-traffic-matrix` |
| Access tree | `--html-access-tree` | `--no-html-access-tree` |
| Conditional Access flow | `--html-conditional-access-flow` | `--no-html-conditional-access-flow` |
| Lifecycle timeline | `--html-lifecycle-timeline` | `--no-html-lifecycle-timeline` |
| Value explanations | `--html-value-explanations` | `--no-html-value-explanations` |

- If both forms are given, the last one wins. The defaults can change before the 2.0 release, so a pipeline that depends
  on a view should name its choice.
- The options need HTML output (`--format html` or `--html-output`). Without it, tfplan2md stops with an error before it
  reads the plan.
- Well-known ports, full IDs and resolved names keep their popovers when these views are off.
- The views use only this plan. A preview's list of role assignments does not include those made elsewhere, and it says so
  when an assignment in the plan cannot be matched. Sensitive values are neither explained nor compared.
- A resource counts as equal only if all its changes are the same. A change with a sensitive value, or with one that is
  known only after apply, never counts as equal. Azure IDs that differ only in upper and lower case are ignored if
  `--ignore-azure-id-case-changes` is on, as in the rest of the report.
- The plan file does not contain everything about causes: not what a local value refers to, not the resource behind
  `replace_triggered_by`, and nothing about `dynamic` blocks. The drawing names a cause only if the plan proves it, and
  says so otherwise.
- A map shows only subnets in this plan: others can use space that looks empty. A range that is sensitive or known only
  after apply is named, but neither drawn nor compared. IPv6 ranges are compared, but shown only in the table.
- A traffic matrix shows what the rules of one group do. Routes, other groups and rules outside the plan can change the
  result. Membership in a service tag or an application security group is not in a plan, and a private range may or may
  not be part of the virtual network, so results that depend on it are "Not certain". A group that needs more than 12
  rows, 12 columns or 6 tables per direction shows only its rules. If a group has hundreds of rules for the same port,
  some checks for warnings are left out, and the card says so.
- An access tree shows only role assignments in this plan. Access that was granted elsewhere is missing, and members of
  a group are not listed one by one. A subscription stands inside a management group only if the plan says so. If a scope
  is known only after apply, the tree says what it refers to, and what it *may* inherit. The list has at most 12
  identities, those with changes first; the table has all.
- A flow shows what happens under this policy; other policies can apply too. A policy that is only partly in the plan
  (`msgraph_update_resource`) has no flow. Settings that the flow does not know are named and stay in the attribute table.
- A timeline never compares days that count from different events (creation, last change, last access). Other rules can
  also move or delete the data.
- Explanations come from tables inside tfplan2md, with no network request. A value that is not in them gets none.

**Browsers:** the report targets the latest stable Chromium-based browsers (Chrome, Edge, and the preview of GitHub PR
Artifacts). Other browsers show the content, but some interactive parts may not work.

### Attaching it to a GitHub pull request

The recommended setup is a short summary as a pull request comment, with a link to the full HTML report. One run
creates both files, because `--template` only affects the markdown:

```bash
tfplan2md plan.json --render-target github --template summary --output summary.md --html-output plan.html
```

The HTML report is published with [PR Artifacts](https://github.com/github/gh-pr-artifact), a public preview that each
account enables for itself. GitHub shows it in the *Artifacts* tab of the pull request. To try it by hand:

```bash
gh extension install github/gh-pr-artifact
gh pr-artifact publish 123 plan.html
```

Publishing a file with the same name again adds a new version. Each version belongs to the head commit of the pull
request, and GitHub marks it as outdated after a new push. PR Artifacts displays reports of 5 MB: the report of a
plan with 1,000 changed resources stays below that, but a plan with many very large values can exceed it.

#### One plan

Add the credentials and variables that your providers need. Later runs update the same artifact and the same comment.

```yaml
name: Terraform plan
on: pull_request
permissions:
  contents: read
  pull-requests: write
concurrency: terraform-plan-${{ github.event.pull_request.number }}
jobs:
  plan:
    runs-on: ubuntu-latest
    env:
      GH_TOKEN: ${{ github.token }}
      GH_REPO: ${{ github.repository }}
      PR: ${{ github.event.pull_request.number }}
    steps:
      - uses: actions/checkout@v7
      - uses: hashicorp/setup-terraform@v4
        with:
          terraform_wrapper: false
      - name: Create the plan
        run: |
          terraform init -input=false
          terraform plan -input=false -out=plan.tfplan
          terraform show -json plan.tfplan > plan.json
      - name: Create both reports
        run: |
          docker run --rm --user "$(id -u):$(id -g)" -v "$PWD:/data" oocx/tfplan2md:2.0.0-beta.2 \
            /data/plan.json --render-target github --report-title "Terraform plan" \
            --template summary --output /data/summary.md --html-output /data/plan.html
      - name: Publish the HTML report and link it in the summary
        run: |
          gh extension install github/gh-pr-artifact
          gh pr-artifact publish "$PR" "plan.html#plan.html"
          url=$(gh pr-artifact list "$PR" --json name,url,creator --jq \
            '.[] | select(.name == "plan.html" and .creator.login == "github-actions[bot]") | .url')
          test -n "$url"
          printf '\n**[Open the full report](%s)**\n' "$url" >> summary.md
      - name: Create or update the comment
        env:
          MARKER: "<!-- tfplan2md -->"
        run: |
          { echo "$MARKER"; cat summary.md; } > comment.md
          id=$(gh api "repos/$GH_REPO/issues/$PR/comments" --paginate --jq \
            '.[] | select(.user.login == "github-actions[bot]" and (.body | startswith(env.MARKER))) | .id')
          if [ -n "$id" ]; then
            gh api -X PATCH "repos/$GH_REPO/issues/comments/$id" -F body=@comment.md --silent
          else
            gh api "repos/$GH_REPO/issues/$PR/comments" -F body=@comment.md --silent
          fi
```

- The hidden marker in the first line of the comment identifies it. `gh pr comment --edit-last` is shorter, but it can
  overwrite the comment of another workflow, because all workflows post as `github-actions[bot]`.
- `--user` lets the container write into the checkout, which belongs to the user of the runner.
- `terraform_wrapper: false` keeps the output of the wrapper script out of `plan.json`.
- Do not upload `plan.json` or `plan.tfplan` as an artifact: unlike the reports, they contain sensitive values.
- For a pull request from a fork, `GITHUB_TOKEN` is read-only by default, so the workflow cannot publish or comment.

#### Several Terraform roots, one comment for each

Every plan needs its own artifact name and its own marker; otherwise the plans overwrite each other. A matrix sets both
from the name of the root. Keep everything above `jobs:` from the first example:

```yaml
jobs:
  plan:
    strategy:
      fail-fast: false
      matrix:
        include:
          - { name: network, path: infra/network }
          - { name: app, path: infra/app }
    runs-on: ubuntu-latest
    env:
      GH_TOKEN: ${{ github.token }}
      GH_REPO: ${{ github.repository }}
      PR: ${{ github.event.pull_request.number }}
    steps:
      - uses: actions/checkout@v7
      - uses: hashicorp/setup-terraform@v4
        with:
          terraform_wrapper: false
      - name: Create the plan
        working-directory: ${{ matrix.path }}
        run: |
          terraform init -input=false
          terraform plan -input=false -out=plan.tfplan
          terraform show -json plan.tfplan > plan.json
      - name: Create both reports
        working-directory: ${{ matrix.path }}
        run: |
          docker run --rm --user "$(id -u):$(id -g)" -v "$PWD:/data" oocx/tfplan2md:2.0.0-beta.2 \
            /data/plan.json --render-target github --report-title "Terraform plan: ${{ matrix.name }}" \
            --template summary --output /data/summary.md --html-output /data/plan.html
      - name: Publish the HTML report and link it in the summary
        working-directory: ${{ matrix.path }}
        run: |
          gh extension install github/gh-pr-artifact
          gh pr-artifact publish "$PR" "plan.html#plan-${{ matrix.name }}.html"
          url=$(gh pr-artifact list "$PR" --json name,url,creator --jq \
            '.[] | select(.name == "plan-${{ matrix.name }}.html" and .creator.login == "github-actions[bot]") | .url')
          test -n "$url"
          printf '\n**[Open the full report](%s)**\n' "$url" >> summary.md
      - name: Create or update the comment
        working-directory: ${{ matrix.path }}
        env:
          MARKER: "<!-- tfplan2md:${{ matrix.name }} -->"
        run: |
          { echo "$MARKER"; cat summary.md; } > comment.md
          id=$(gh api "repos/$GH_REPO/issues/$PR/comments" --paginate --jq \
            '.[] | select(.user.login == "github-actions[bot]" and (.body | startswith(env.MARKER))) | .id')
          if [ -n "$id" ]; then
            gh api -X PATCH "repos/$GH_REPO/issues/comments/$id" -F body=@comment.md --silent
          else
            gh api "repos/$GH_REPO/issues/$PR/comments" -F body=@comment.md --silent
          fi
```

This suits a few roots with different reviewers. To plan the same root for several environments, add an entry for each
environment with its own `name`, and pass its variables to `terraform plan`.

#### Several Terraform roots, one comment for all

With many roots, a single comment keeps the pull request readable. In the example above, replace the step *Create or
update the comment* with an upload of the summary:

```yaml
      - uses: actions/upload-artifact@v7
        with:
          name: tfplan2md-summary-${{ matrix.name }}
          path: ${{ matrix.path }}/summary.md
```

Then add a second job, which joins the summaries in the order of their names:

```yaml
  comment:
    needs: plan
    runs-on: ubuntu-latest
    env:
      GH_TOKEN: ${{ github.token }}
      GH_REPO: ${{ github.repository }}
      PR: ${{ github.event.pull_request.number }}
    steps:
      - uses: actions/download-artifact@v8
        with:
          pattern: tfplan2md-summary-*
          path: summaries
      - name: Create or update the comment
        env:
          MARKER: "<!-- tfplan2md -->"
        run: |
          { echo "$MARKER"; cat summaries/*/summary.md; } > comment.md
          id=$(gh api "repos/$GH_REPO/issues/$PR/comments" --paginate --jq \
            '.[] | select(.user.login == "github-actions[bot]" and (.body | startswith(env.MARKER))) | .id')
          if [ -n "$id" ]; then
            gh api -X PATCH "repos/$GH_REPO/issues/comments/$id" -F body=@comment.md --silent
          else
            gh api "repos/$GH_REPO/issues/$PR/comments" -F body=@comment.md --silent
          fi
```

The comment is updated only when all plans succeed. GitHub limits a comment to 65,536 characters, which is enough for
the summaries of many roots, but not for full markdown reports.

### Attaching it to an Azure DevOps pipeline run

```yaml
steps:
  - script: |
      terraform show -json plan.tfplan > plan.json
      docker run --rm --user "$(id -u):$(id -g)" \
        -v "$(System.DefaultWorkingDirectory):/data" oocx/tfplan2md:2.0.0-beta.2 \
        /data/plan.json --output /data/plan.md --html-output /data/plan.html
    displayName: Create plan reports
  - publish: $(System.DefaultWorkingDirectory)/plan.html
    artifact: terraform-plan
    displayName: Publish HTML report
```

Post `plan.md` as the pull request comment as before, and download the HTML report from the run's artifacts.

### Options

The options for content apply to both formats: `--show-unchanged-values`, `--hide-unchanged-outputs`,
`--report-title`, `--hide-metadata`, `--principal-mapping`, `--network-mapping`, `--no-network-names`,
`--no-resolve-guids`, `--code-analysis-*`, `--drift*`,
`--ignore-azure-id-case-changes`, `--summary-name-attributes`, `--unresolved-guids` and `--debug`. In addition:

- `--details` sets which resource cards are open when the report is opened.
- `--render-target` and `--template` are for markdown only. `--format html` rejects them; with `--html-output` they
  change only the markdown report.
- `--show-sensitive` is rejected together with `--format html` or `--html-output`. A sensitive value never appears
  anywhere in the HTML file, also not in hidden parts. Use a separate markdown run when you need the values.

### Breaking changes in 2.0

| Change | Migration |
|--------|-----------|
| `--large-value-format` is no longer supported. 1.x versions already stop with an error when it is used. | Use `--render-target` (`github`, `azuredevops` or `bitbucket`) |
| Markdown shows a name after a network or IP address when the plan or the mapping file has one. | If a tool reads the addresses from the markdown, pass `--no-network-names` |
| Markdown shows the additions for Terraform 1.16 and 1.17 when the plan contains them, for example failed checks. | None |

## Report Content

The default report includes:

- **Summary**: Overview of changes with count and resource type breakdown for each action (e.g., "3 to add: 1 azurerm_resource_group, 2 azurerm_storage_account")
- **Detailed changes**: List of affected resources with their actions and attribute changes

### Summary Resource Type Breakdown

The summary table includes a "Resource Types" column that shows which resource types are affected by each action. This helps users quickly understand what types of resources are being created, modified, replaced, or destroyed without reading through the detailed changes section.

**Features:**
- Shows count and full resource type name for each type (e.g., "3 azurerm_storage_account")
- Resource types are sorted alphabetically within each action
- Each resource type appears on its own line using HTML `<br/>` tags
- Empty when an action has 0 resources
- The Total row shows only the sum of displayed actions (Add + Change + Replace + Replace, keep old + Destroy + Forget), excluding no-op resources

    - **`bitbucket`**: Markdown-only output that removes HTML-only constructs and rewrites them into plain markdown for Bitbucket comments.
**Example:**
```markdown
| Action | Count | Resource Types |
|--------|-------|----------------|
| ➕ Add | 6 | 1 azurerm_resource_group<br/>3 azurerm_storage_account<br/>2 azurerm_virtual_network |
| 🔄 Change | 3 | 2 azurerm_app_service<br/>1 azurerm_sql_database |
| ♻️ Replace | 1 | 1 azurerm_kubernetes_cluster |
| ❌ Destroy | 0 | |
| **Total** | **10** | |
```

**Note**: The space between each action icon (➕, 🔄, ♻️, ❌, ⏏️) and the action label (Add, Change, Replace, Destroy, Forget) is a non-breaking space (U+00A0) to prevent the icon from wrapping to a different line than its label in narrow layouts.

### No-Op Resources

Resources with no changes (no-op) are **excluded from the Total count** and are **not displayed** in the detailed changes section. This design choice:
- Keeps the Total consistent with the visible action rows in the summary table
- Reduces output noise when reviewing plans with many unchanged resources
- Enables processing of large Terraform plans without hitting template iteration limits

The `summary.no_op` count is available to custom templates but not shown in the default template.

### Action Symbols

Resources are displayed with emoji symbols indicating the action. These symbols appear in both the summary table and resource summaries, with a non-breaking space (U+00A0) between the icon and following text to prevent wrapping:
- `➕` - create (add new resource)
- `🔄` - update (modify existing resource)
- `❌` - delete (remove resource)
- `♻️` - replace (delete and recreate resource)
- `♻️` with *Old object is kept* - replace without destroying the old object (`destroy = false`, Terraform 1.16+; shown in its own `⏏️ Replace, keep old` summary row, not counted in Replace or Destroy)
- `⏏️` - forget (remove resource from Terraform state without destroying infrastructure, Terraform 1.7+; shown in its own Forget summary row, not counted in Destroy)
- `⚠️` - unknown (unrecognized action combination; reported as a warning in debug output)

### Resource Summaries

**Status:** ✅ Implemented

Each resource change displays a concise one-line summary above the `<details>` section to help users quickly scan and understand changes without expanding every resource.

**Summary formats by action:**

- **CREATE**: Shows resource name and key identifying attributes based on resource type
  - Example: `` `sttfplan2mdlogs` in `rg-tfplan2md-demo` (eastus) | Standard LRS ``
  - Uses resource-specific attribute mappings for 43 azurerm resources, plus fallbacks for azuredevops, azapi, and msgraph providers (Azure AD summaries are handled by provider templates)

### Large Attribute Value Display

**Status:** ✅ Implemented

Large attribute values (multi-line text or strings > 100 characters) are automatically moved from the main attribute table to a separate collapsible `<details>` section to improve readability.

**Features:**
- **Automatic Detection**: Values with newlines or exceeding 100 characters are treated as large. Registered value formatters (such as Azure DevOps principal/group mappings and resource scope formatters) run regardless of string length, and formatted leaves inside large collections keep their resolved display names.
- **Short display values stay in the table**: A value that is large only because of a long identifier, but resolves to a display value of at most 100 characters (a mapped Azure DevOps descriptor), keeps a row in the attribute table with just the display value; its `Large values` entry shows the display value together with the identifier.
- **Collapsible Section**: Large values are grouped in a `<details>` section below the resource table.
- **Summary Line**: The summary shows the number of lines and changed lines for each large attribute.
- **Formatting Options** (via `--render-target`):
  - `azuredevops` (default, alias `azdo`): Azure DevOps-optimized HTML with character-level diff highlighting.
  - `github`: GitHub-compatible markdown diff blocks with traditional `+`/`-` markers.
- **Complete Replacement**: If a value is completely replaced (no common lines), it shows separate "Before" and "After" blocks.

**Usage:**
```bash
# Default (Azure DevOps format)
tfplan2md plan.json

# GitHub format
tfplan2md plan.json --render-target github
```

- **UPDATE**: Shows resource name and list of changed attributes (up to 3, then "+ N more")
  - Example: `` `sttfplan2mddata` | Changed: account_replication_type, tags.cost_center ``

- **REPLACE**: Shows resource name and replacement reason when available (Terraform 1.2+)
  - With reason: `` recreate `snet-db` (address_prefixes changed: force replacement) ``
  - Without reason: `` recreating `nsg-app` (1 changed) ``
  - Shows up to 3 attributes that forced replacement, then "+ N more"

- **DELETE**: Shows resource name
  - Example: `` `sttfplan2mdlegacy` ``

**Provider-specific mappings:**

The summary builder includes intelligent attribute selection for multiple providers:
- **azurerm**: 43 resource types with specific mappings (storage accounts, VMs, networks, databases, etc.)
- **azuredevops**: Projects and pipelines
- **azuread**: Users, invitations, groups (with and without members), group membership, service principals
- **azapi**: Generic resources and actions
- **msgraph**: Microsoft Graph API resources

When no specific mapping exists, the tool falls back to provider-level defaults (e.g., azurerm → name, resource_group_name, location) or generic fallbacks (name, display_name).

**Replacement reasons:**

For resources with action "replace", the summary includes which attribute(s) caused the replacement. This information is parsed from the `replace_paths` field in Terraform plan JSON (available in Terraform 1.2+). When this field is not available, the summary shows the count of changed attributes instead.

All summary values are automatically escaped to ensure valid markdown output.

### Sensitive Values

- Sensitive values are **masked by default** for security
- Each side of a change follows its own mark: a value that is only sensitive before the change is hidden there, and the new value is visible, and the other way round
- When a plan makes a value sensitive without changing it, the old value is hidden too, because it is the sensitive value now
- The same applies inside JSON text (`jsonencode`), in every attribute: when a plan makes the text sensitive, the values in it that stay the same are replaced by `(sensitive)` in the old text, and the rest of the old text stays visible. Other formats, such as YAML or connection strings, are compared as one value
- Use `--show-sensitive` flag to reveal sensitive values in the output

Masking is applied comprehensively across all rendering paths:

- **Attribute tables** — individual attributes marked sensitive by Terraform are shown as `(sensitive)`
- **Primitive collections** — a collection marked sensitive as a whole is shown as `(sensitive)`; otherwise only its marked entries are shown as `(sensitive)`, each with its change marker (see [Compact Collection Diffs](#compact-collection-diffs-feature-148))
- **AzApi body tables** — flattened JSON body properties (create, update, delete, replace) are masked when the corresponding `before_sensitive` / `after_sensitive` metadata marks them as sensitive; a `body` or `output` that the plan holds as JSON text (`jsonencode`) follows the same rules value by value, and a section that shows such a text as one value (resource drift) hides the whole text when it contains a sensitive value
- **Azure DevOps variables** — a variable value is masked as `(sensitive / hidden)` when the variable is in `secret_variable` or has `is_secret: true`; when a variable gains or loses secret status, only the secret side is masked; `secret_value` is never shown, and a changed `secret_value` shows the variable as modified with a masked value. A per-element mark (for example `{"variable": [{}, {"value": true}]}`) masks the marked cells as `(sensitive)`, including a marked name in the summary line; a mark masks the cell only in the version of the variable that has it, and a mark on the whole resource masks every cell. A mark on the whole `variable` set, which Terraform writes for every plan with a secret, is ignored, so non-secret variables stay readable
- **Summaries, tag badges and metadata** — the `<summary>` line, tag badges and AzApi metadata show a sensitive value as `(sensitive)` in place
- **Provider views** — every customized view stays in place for a resource with sensitive values: network security group rules, firewall rule collections and their summaries, role assignments, the header and block tables of build definitions and variable groups, AzApi metadata and tags, and parent-child tables (inline lists and merged child resources). Only the sensitive cells show `(sensitive)`; rules and children are still matched and compared on their real values, so a changed rule still shows as changed. Sensitive booleans and numbers in these tables show `(sensitive)`, not `-`, and a changed sensitive header line (including a firewall rule collection's name, priority or action) or AzApi tag moves to the attribute table like any changed one; a changed sensitive firewall policy collection priority or action shows `(sensitive)` → `(sensitive)` in its heading, and a changed sensitive extra attribute of an Azure DevOps variable shows masked before and after lines
- **Outputs** — an output is masked when it or any of its nested values or list elements is marked sensitive

**Hierarchical sensitivity detection** handles all Terraform sensitivity encodings:

| Terraform encoding | Example | Effect |
|---|---|---|
| Exact path | `{"password": true}` | `password` is masked |
| Root boolean | `before_sensitive: true` | Every attribute in the resource is masked |
| Array-parent | `{"secrets": true}` | `secrets[0]`, `secrets[1]`, … are all masked; a primitive list is shown as one masked row |
| Per-entry list | `{"secrets": [false, true, false]}` | Only the marked entries are masked, each at its position; the other entries of a primitive list are shown (see [Compact Collection Diffs](#compact-collection-diffs-feature-148)) |
| Multi-dimensional nested list | `{"input": [true, []]}` or `{"a": true}` | Any marked ancestor at any depth (`input[0][0]`, `obj.input[0][0]`, `a[0][0].b`) masks all nested descendants while unmasked sibling branches stay visible |
| Nested / literal map keys | `{"properties.accessPolicies": true}` or `{"a.b": true}` | Nested object paths and literal keys containing `.`, `[`, `]`, `"`, `\`, or whitespace preserve distinct structure without colliding or stripping paths |

### Attribute Tables

Attribute tables in the default template now vary by the resource change action to make output more concise and meaningful:

- **create**: 2-column table (`Attribute | Value`) showing the *after* values
- **delete**: 2-column table (`Attribute | Value`) showing the *before* values
- **update** and **replace**: 3-column table (`Attribute | Before | After`)

**Literal map keys & JSON type changes:**

- Literal map/object property names containing `.`, `[`, `]`, `"`, `\`, or whitespace/control characters display as quoted segments (for example `tags["kubernetes.io/app"]`, `["a.b"]`, or `["foo]"].bar`), staying distinct from nested objects (`a.b`) regardless of JSON key order and resolving `after_unknown` accurately.
- Scalar updates that only change JSON type (`true` ↔ `"true"`, `42` ↔ `"42"`, `null` ↔ `"null"`) are reported as real changes and quote the string value on display to disambiguate equal-looking text.

**Unchanged attribute filtering (default behavior):**
- Attributes where the before and after values are identical are **hidden by default** to reduce noise and help users quickly identify actual changes
- Use `--show-unchanged-values` flag to display all attributes including unchanged ones
- This filtering applies to all attribute change tables regardless of which template is used

Attributes where both the before and after values are null (and the attribute is not computed) are omitted from the tables to avoid meaningless rows. Sensitive attributes are masked unless `--show-sensitive` is used. Computed attributes (marked `after_unknown` in the plan) are shown with a `(known after apply)` placeholder — see [Known-After-Apply Rendering](#known-after-apply-rendering) below.

## Known-After-Apply Rendering

**Status:** ✅ Implemented (Feature 127)

When Terraform cannot determine an attribute's final value until apply time (for example, because it depends on a resource that doesn't exist yet), plans encode this as `after_unknown: true`. Previously, tfplan2md silently dropped these attributes from reports. Now they are surfaced correctly.

### Computed Attributes in Tables

Attributes marked as computed in the plan JSON are shown in attribute tables with a `(known after apply)` placeholder:

```markdown
| Attribute | Value |
|-----------|-------|
| group_object_id | `(known after apply)` |
| id | `(known after apply)` |
```

When the Terraform configuration contains a resolvable reference (for example `group_object_id = azuread_group.admins.object_id`), the reference is shown alongside the placeholder:

```markdown
| Attribute | Value |
|-----------|-------|
| group_object_id | `(known after apply: azuread_group.platform_engineers)` |
| member_object_id | `(known after apply: azuread_user.admin)` |
```

When the referenced resource has a display name in the plan, the cell shows that name and the referenced attribute instead (see [Identity Resolution](#values-known-after-apply)):

```markdown
| member_object_id | `👥 Platform Engineers` (known after apply: object_id of `azuread_group.platform_engineers`) |
```

**Reference priority** (most to least specific):
1. Static resource reference — `type.name` (e.g., `azuread_group.platform_engineers`)
2. `each.value.attribute` — conveys the for-each source attribute (e.g., `each.value.group_object_id`)
3. `var.something` or `local.something` — identifies the variable source
4. `(known after apply)` — used when no resolvable reference is found

### Sensitive and Computed Attributes

When an attribute is **both sensitive and computed** (for example, a secret that will be rotated on apply), the After column shows:

```markdown
| Attribute | Before | After |
|-----------|--------|-------|
| primary_access_key | `(sensitive)` | `🔒(known after apply)` |
```

The 🔒 lock icon indicates the before value was sensitive, making key rotations and secret regeneration clearly visible in PR reviews.

### Whole-Resource Unknown

When an entire new resource has all attribute values resolved only after apply (the plan has `after_unknown: true` at the root level rather than per-attribute), the resource block shows:

```markdown
_(all values known after apply)_
```

instead of the default `_No attribute changes._` placeholder.

### AzureAD Group Member Summaries

AzureAD group member resources (`azuread_group_member`) display a meaningful summary line even when both `group_object_id` and `member_object_id` are computed. Configuration references are used to construct a readable label:

**Before (blank summary):**
```
➕ azuread_group_member `platform_admin_member` — `` → ``
```

**After (with references):**
```
➕ azuread_group_member `platform_admin_member` — `azuread_group.platform_engineers` → `azuread_user.admin`
```

## Large Attribute Value Display

**Status:** ✅ Implemented

To improve readability, large attribute values (multi-line or >100 characters) are automatically moved from the main attribute table to a collapsible `<details>` section below the resource summary.

**Features:**
- **Automatic detection**: Attributes with newlines or long values are automatically identified.
- **Collapsible section**: All large attributes are grouped in a single "Large attributes" section.
- **Summary line**: Shows the count of large attributes and total lines (e.g., "Large attributes (2 attributes, 147 lines)").
- **Display formats** (via `--render-target`):
  - **`azuredevops`** (default, alias `azdo`): Azure DevOps-optimized HTML with line-by-line and character-level diff highlighting. Note that GitHub strips these HTML styles (content remains readable), so this format is best for Azure DevOps.
  - **`github`**: Cross-platform markdown code blocks with `diff` syntax highlighting and `+`/`-` markers. This format is fully portable and works on both GitHub and Azure DevOps.

**Usage:**
Control the display format using the `--render-target` CLI option:
```bash
tfplan2md plan.json --render-target github
tfplan2md plan.json --render-target bitbucket
```

## Bitbucket Render Target

**Status:** ✅ Implemented (Feature 127)

tfplan2md supports a dedicated Bitbucket render target for environments where Bitbucket pull request comments do not reliably render HTML-enhanced markdown.

### Features

- **New CLI option**: `--render-target bitbucket`
- **Markdown-only degradation**: rewrites HTML-only constructs such as `<details>`, `<summary>`, `<code>`, `<pre><code>`, `<b>`, and `<span>` into plain markdown or plain text
- **Safer inline code rendering**: decoded literal characters remain readable inside markdown code spans
- **Large-value compatibility**: large values use fenced markdown code blocks instead of HTML code blocks
- **Bitbucket-focused readability**: removes raw HTML that would otherwise render poorly or not at all in Bitbucket comments

### Usage

```bash
tfplan2md plan.json --render-target bitbucket
```

Use this target when the report will be pasted into Bitbucket pull request comments or descriptions.

### Module Grouping (NEW)

Resource changes in the report are now grouped by Terraform module. Each module with at least one change is rendered as its own section (module sections for modules without changes are omitted to keep reports concise).

- **Module header**: Each module is shown as an H3 heading ("### 📦 Module: <module_address>"), where `module_address` is the full module path from the Terraform plan (e.g., `module.network.module.subnet`). The root module is shown as `root`. The 📦 icon is followed by a non-breaking space (U+00A0) to prevent wrapping.
- **Resources**: Resources within a module are collapsible `<details>` sections, not headings. Headings inside a resource (H4 sections such as `Members` or `Body`, H5 `Large values` attribute names, H6 AzApi body groups) end with the resource's module-relative address, for example ``#### Members — `azuredevops_group.engineering` ``, so they are unique within the module and pass markdownlint MD024 ([#706](https://github.com/oocx/tfplan2md/issues/706)). See the [Report Style Guide](report-style-guide.md#resource-section-headings).
- **Ordering**: Modules are listed so that the root module appears first, followed by other modules in lexicographic order. Nested modules are presented in a flat list but the sort order ensures child modules follow their parent modules.
- **Module grouping**: The C# `ReportRenderer` groups resource changes by module and emits a `📦 Module: \`module_address\`` heading for each non-root module. Each item has:
  - `module_address` (string, empty for root)
  - `changes` (array of resource change objects)

This grouping is enabled by default and cannot be disabled (it keeps reports concise and improves readability for multi-module plans).

## CI/CD Integration

### Cumulative Release Notes

When creating GitHub releases and Docker deployments, the release workflow automatically generates cumulative release notes that include all changes since the last release. This is particularly useful when not every version is deployed to Docker Hub.

**How it works:**
- The release workflow queries the GitHub API to find the last published release
- It extracts all changelog sections between that version and the current version being released
- GitHub release notes include accumulated changes from all intermediate versions
- If no previous release exists (first release), only the current version's changes are included

**Example:**
- Last Docker release: v0.8.0
- Versions created since then: v0.9.0, v0.10.0, v0.11.0
- When releasing v0.12.0, the release notes will include changes from v0.9.0, v0.10.0, v0.11.0, and v0.12.0

This ensures Docker Hub users can see the complete set of changes included in each deployment, even when intermediate versions were skipped.

## Markdown Quality and Validation

tfplan2md ensures generated markdown is valid and renders correctly on GitHub and Azure DevOps:

- **Automatic escaping**: All external input (resource names, attribute values, module addresses) is automatically escaped to prevent broken tables and headings
- **Selective escaping**: Only structural characters that break markdown (pipes `|`, backticks `` ` ``, angle brackets `<>`, ampersands `&`, backslashes `\`) are escaped; readable characters like parentheses, brackets, asterisks, and underscores are preserved
- **Newline normalization**: Newlines in attribute values are converted to `<br/>` tags for table compatibility
- **Heading spacing**: Blank lines are automatically added before and after headings to ensure proper rendering
- **Table formatting**: Tables use padded separator rows that satisfy markdownlint requirements
- **CI validation**: The comprehensive demo output is validated with markdownlint-cli2 on every PR and commit to main

Escaping logic is centralized in the `Markdown` C# helper class and applied automatically during rendering.

For details on the markdown subset and formatting rules, see [docs/markdown-specification.md](markdown-specification.md).

## Templates

Reports are generated using a pure C# rendering pipeline. Two built-in output formats can be selected by name.

### Built-in Templates

tfplan2md includes multiple built-in templates that can be selected by name:

- **`default`** (used when no template is specified): Full report with summary and detailed resource changes
- **`summary`**: Compact summary showing only Terraform version, plan timestamp, and action counts with resource type breakdown

Select a built-in template using the `--template` option:
```bash
tfplan2md plan.json --template summary
```

### Template Variables

The rendering context provides the following data to the C# renderers:

- **`terraform_version`** - Terraform version string (e.g., "1.14.0")
- **`format_version`** - Plan format version (e.g., "1.2")
- **`tf_plan2_md_version`** - tfplan2md semantic version (e.g., "0.30.0")
- **`commit_hash`** - Short git commit hash (7 characters) of the tfplan2md build
- **`generated_at_utc`** - UTC timestamp when the report was generated
- **`hide_metadata`** - Boolean indicating whether the metadata line should be suppressed
- **`timestamp`** - Plan generation timestamp in RFC3339 format, if available
- **`show_unchanged_values`** - Boolean indicating whether unchanged attribute values are included
- **`summary`** - Summary object with action details (counts and breakdowns by resource type)
- **`changes`** - List of resource changes (no-op resources excluded)
- **`module_changes`** - Resource changes grouped by module

## CLI Interface

Simple single-command interface with flags:

| Flag | Description |
|------|-------------|
| `--output <file>` | Write output to a file instead of stdout |
| `--format <markdown\|html>` | Output format (2.0 pre-release, default: `markdown`); see [HTML Report](#html-report-20-pre-release) |
| `--html-output <file>` | Also write the HTML report to this file (2.0 pre-release) |
| `--template <name>` | Use a built-in template by name (`default`, `summary`) |
| `--report-title <text>` | Override the report's level-1 heading |
| `--render-target <github\|azuredevops\|bitbucket>` | Target platform for rendering: `github` (simple diff), `azuredevops` (inline diff, default), or `bitbucket` (markdown-only output for Bitbucket comments) |
| `--principal-mapping <file>` | Map Azure principal IDs to names using a JSON file |
| `--no-resolve-guids` | Turn off [identity resolution](#identity-resolution) and its legends; attributes resolved by name, such as `tenant_id`, show name and ID inline |
| `--unresolved-guids <file>` | Write the GUIDs that could not be named, with their locations, as JSON |
| `--drift <all\|relevant\|none>` | Control drift display: `all` (default), `relevant` (planned-change resources only), or `none` |
| `--drift-ignore <rule>` | Ignore drift matching `<resource type>.<attribute path>`, for example `azuredevops_git_repository.size`; `*` matches every type and `[*]` any index or key (repeatable) |
| `--drift-ignore-file <file>` | Read drift ignore rules from a JSON rules file (repeatable) |
| `--show-unchanged-values` | Include unchanged attribute values, named elements and table items (hidden by default) |
| `--show-sensitive` | Show sensitive values unmasked (markdown only; rejected with HTML output) |
| `--hide-metadata` | Suppress tfplan2md version and generation timestamp from report header |
| `--debug` | Append diagnostic information to the report for troubleshooting |
| `--help` | Display help information |
| `--version` | Display version information |

## Error Handling

- **Exit codes**: `0` on success, non-zero on failure
- **Error messages**: Clear and actionable, written to stderr
- **No partial output**: The tool fails cleanly without producing incomplete reports
- **Lenient parsing**: Processes the plan as long as required fields are valid (no strict format validation)

## Terraform Compatibility

- Supports Terraform **1.14 and later**
- Lenient parsing approach—does not validate the full plan format, only the fields needed for report generation
- A plan without `resource_changes`, or with the value `null`, gives the same report as with an empty list. Terraform leaves the list out when a plan changes no resource, for example only outputs
- JSON without `resource_changes` counts as a plan when `format_version` and `terraform_version` are not empty and at least one of these sections is present and not `null`: `planned_values`, `configuration`, `output_changes`, `resource_drift`, `relevant_attributes`, `prior_state`, `action_invocations`, `deferred_action_invocations`, `applyable`, `complete` or `errored`
- Any other JSON without `resource_changes`, such as a state file, ends with an error and exit code 1. No output file is created or changed:

  ```text
  Error: The input is not a Terraform plan: it has no 'resource_changes' and no other plan section. Create the input with 'terraform show -json <plan file>'.
  ```

## Azure Display Enhancements

**Status:** ✅ Implemented  
**Related specification:** [docs/features/063-azure-display-enhancements/specification.md](features/063-azure-display-enhancements/specification.md)

tfplan2md automatically enhances the display of Azure resources and identities across all Azure providers (azurerm, azapi, azuread, azdevops) by formatting Azure resource IDs, resolving human-readable names for subscriptions, management groups, tenants, and role definitions, and providing descriptive summaries for specific Azure resource types.

### Universal Azure Resource ID Detection

Any attribute value matching the Azure resource ID pattern is automatically detected and formatted with readable scope information, regardless of provider or attribute name. This extends the existing "Universal Azure Resource ID Formatting" feature to detect Azure IDs anywhere they appear in attribute values.

**Example:**
```markdown
| key_vault_id | Key Vault `🆔 kv-demo` in resource group `📁 rg-demo` of subscription `🔑 Production` |
```

The subscription ID moves to the resource's `🆔 Identifiers` legend (see [Identity Resolution](#identity-resolution)).

### Subscription Display Names

When a mapping file is provided with the `--principal-mapping` flag, subscription IDs are shown by name everywhere they appear; the ID is listed in the resource's `🆔 Identifiers` legend:

- Within readable resource names
- In standalone subscription ID attributes
- In scope descriptions across all Azure resources

**Before:**
```markdown
| subscription_id | `d1828a48-fced-4ea2-b2ec-4b9623f327fd` |
```

**After (with mapping):**
```markdown
| subscription_id | `🔑 Production` |
```

### Management Group Display Names

Management group IDs are resolved to display names when mappings are provided, displayed with the 🗂️ icon. Root management groups (where the management group ID matches the tenant ID) are formatted specially as "🗂️ Tenant `<tenant_name>` root" to clearly indicate the tenant root scope. The tenant ID is in the resource's identifier legend; with `--no-resolve-guids` it follows the name.

**Example with mapping:**
```markdown
| management_group_id | `🗂️ Production Workloads` |
```

**Root management group example:**
```markdown
| management_group_id | `🗂️ Tenant Contoso Corp root` |
```

### Tenant Display Names

Tenant IDs are resolved to display names when mappings are provided, displayed with the 🏢 icon; the ID is listed in the resource's `🆔 Identifiers` legend:

**Before:**
```markdown
| tenant_id | `12345678-1234-1234-1234-123456789012` |
```

**After (with mapping):**
```markdown
| tenant_id | `🏢 Contoso Corp` |
```

### Role Definition Names

tfplan2md automatically recognizes all 473 built-in Azure role definition GUIDs and displays their friendly names. Custom role definitions can be mapped via the mapping file, and custom mappings can override built-in role names if needed.

Role definitions are displayed across all Azure resources wherever they appear (not just in role assignments):

**Before:**
```markdown
| role_definition_id | `/subscriptions/.../providers/Microsoft.Authorization/roleDefinitions/8e3af657-a8ff-443c-a75c-2fe8c4bcb635` |
```

**After (with built-in role recognition):**
```markdown
| role_definition_id | `🛡️ Owner` |
```

The role GUID is listed in the resource's `🆔 Identifiers` legend with the source `built-in` (or `mapping: roles` for a custom role).

### Role Assignment Conditions (ABAC)

Role assignments can carry an Azure ABAC condition that limits what the assignee may do. tfplan2md shows such a condition in its own section below the attribute table, instead of as one long code value in a table row.

**Where conditions are read:**

- `condition` and `condition_version` of `azurerm_role_assignment`.
- `properties.condition` and `properties.conditionVersion` in the `body` of an `azapi_resource` of type `Microsoft.Authorization/roleAssignments`, `Microsoft.Authorization/roleEligibilityScheduleRequests` or `Microsoft.Authorization/roleAssignmentScheduleRequests` (any API version, type matched case-insensitively). The section follows the body table.

The condition and its version never appear as table rows. A `condition_version` without a condition stays in the table. A role assignment without a condition renders exactly as before.

**Heading.** The section starts with `**Condition (ABAC v2.0):**` followed by a verdict. A version change shows as `ABAC v1.0 → v2.0`. A sensitive version shows as `ABAC version (sensitive)`. When only one side of a change is sensitive, the other one stays visible, for example `ABAC version (sensitive) → v2.0`.

| Verdict | When |
| ------- | ---- |
| `role assignment delegation` | create or delete of a condition that matches the delegation pattern |
| `not summarised` | a condition that does not match the pattern (for example a storage data-plane condition) |
| `added` / `removed` / `changed` / `unchanged` | update or replace |
| `unchanged (reformatted)` | update where only formatting, value order or clause order changed |
| `(sensitive)` / `(known after apply)` | the condition is masked or unknown; nothing else is shown |

**Delegation pattern.** A condition is summarised only when it consists of one or two clauses of the form "action is not `roleAssignments/write` (or `roleAssignments/delete`), or the constraints hold", where the constraints compare the role definition, principal type or principal ID with a list (`GuidEquals`/`StringEqualsIgnoreCase` and their `ForAnyOfAnyValues:` forms for "only these", or `GuidNotEquals`/`StringNotEqualsIgnoreCase` and their `ForAnyOfAllValues:` forms for "all except"). Whitespace, line breaks, redundant parentheses, clause and comparison order, keyword case and the forms `&&`, `||`, `!` do not matter. A condition that is only partly understood is never summarised.

**Summary table.** A recognised condition is shown as one row per action:

```markdown
**Condition (ABAC v2.0):** role assignment delegation

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Any other action | not restricted by this condition | | |
```

Cells show `any` when the clause does not constrain that dimension, `all except …` for an exclusion, and values in the order of the condition. An action without a clause shows `not restricted by this condition`.

**ID resolution.** Role GUIDs resolve to built-in role names, or to custom roles from the mapping file. Principal GUIDs resolve through the principal mapping file, with the principal type icon. A GUID that cannot be resolved is shown unchanged as a code span and is listed in the `--debug` failed-resolution list with the resource address. Other GUIDs in a condition (not compared with a role or principal attribute) resolve through [identity resolution](#identity-resolution) when they are random GUIDs found in the mapping file, the plan or a built-in catalog; with `--no-resolve-guids` they stay `not resolved`. Condition GUIDs are not repeated in the resource's identifier legend.

**Warnings.** For create, and for update and replace when the condition text changed, the section lists warnings between the heading and the table:

| Severity | Raised when |
| -------- | ----------- |
| ⚠️ High | `Assign roles` has no clause while `Remove roles` has one: any role may be assigned to anyone |
| ⚠️ High | the roles allowed for `Assign roles` include a privileged role: Owner, User Access Administrator or Role Based Access Control Administrator (for an "all except" list: each of these not excluded) |
| ⚠️ High | an update or replace removes the condition or leaves it empty |
| ⚠️ Medium | `Remove roles` has no clause while `Assign roles` has one: any role assignment at the scope may be removed |
| ℹ️ Low | both actions are constrained but allow different roles, principal types or principals |

The privileged roles are the built-in roles that grant `Microsoft.Authorization/roleAssignments/write` without a condition of their own; custom roles are never treated as privileged. Condition warnings are a tfplan2md check, not code-analysis findings: they are not counted in the Code Analysis Summary, not filtered by `--code-analysis-minimum-level`, and do not affect `--fail-on-static-code-analysis-errors`. With `--details auto` (the default), a resource with a condition warning is expanded.

**Changes.** When both sides of an update are recognised and differ, a `Changes:` list names each change per action, for example `Assign roles — allowed roles: added 🛡️ Storage Queue Data Reader`, `Remove roles: now restricted`, or `Assign roles — allowed principal types: any → 💻 ServicePrincipal`. The table then shows the condition after the change (`Before the change:` when the condition is removed). A delete shows the removed condition's table without warnings or change list.

**Raw view.** Every section with a known, unmasked condition ends with a collapsed `Raw condition` block (a `(sensitive)` or `(known after apply)` section shows only its heading): the exact condition text (for updates, a diff in the target's large-value format), and a `Referenced IDs` table that lists each GUID in the condition with its resolution or `not resolved`.

### Enhanced Resource Summaries

Three Azure resource types receive specialized summary formatting for improved readability:

#### azurerm_private_dns_a_record

Private DNS A records display as FQDN format (`name.zone_name`) in the resource summary line:

**Before:**
```markdown
### ➕ azurerm_private_dns_a_record `example`
```

**After:**
```markdown
### ➕ azurerm_private_dns_a_record `record1.contoso.local`
```

#### azurerm_pim_eligible_role_assignment

PIM (Privileged Identity Management) eligible role assignments display as "Assign `<role_name>` to `<principal_name>`" when mappings are available:

**Before:**
```markdown
### ➕ azurerm_pim_eligible_role_assignment `example`
```

**After (with mappings):**
```markdown
### ➕ azurerm_pim_eligible_role_assignment `example`: Assign `Contributor` to `Jane Doe`
```

#### azurerm_role_management_policy

Role management policies display as "`<role_name>` in `<scope_display_name>`" with resolved role names and enriched scope information:

**Before:**
```markdown
### 🔁 azurerm_role_management_policy `this`
```

**After (with mappings):**
```markdown
### 🔁 azurerm_role_management_policy `this`: `Contributor` in resource group `foo` of subscription `Production`
```

### Visual Icons

Azure entities are displayed with distinctive icons for quick identification:

| Icon | Entity Type | Format Example |
|------|-------------|----------------|
| 🏢 | Tenant | `🏢 Contoso Corp` |
| 🗂️ | Management Group | `🗂️ Production Workloads` |
| 🛡️ | Role Definition | `🛡️ Owner` |

The identifier behind each name is listed in the resource's `🆔 Identifiers` legend.

### Extended Mapping File Format

The mapping file used with `--principal-mapping` now supports Azure infrastructure metadata in addition to principals. The new sections use an array-of-objects format for consistency. `users`, `groups`, `servicePrincipals`, `directoryRoles`, `applications` and `namedLocations` accept either that array shape or an object map (`{ "guid": "name" }`), and both shapes can be mixed in one file:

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
  ]
}
```

Two sections look similar but hold different objects: `roles` are Azure RBAC role definitions, `directoryRoles` are Microsoft Entra directory roles. `applications` uses the application (client) ID, which Conditional Access policies list; `servicePrincipals` uses the object ID. [Identity Resolution](#identity-resolution) describes how the sections are used.

**Backward compatibility:** Existing principal-only mapping files continue to work without modification. The new sections are optional.

### Azure CLI Export Commands

Use the Azure CLI to generate the mapping data for each section:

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

**Multi-tenant scenarios:** When authenticated to multiple tenants but only needing mappings for specific ones, filter by tenant ID:

```bash
# Get specific tenants only
az account tenant list --query "[?tenantId=='12345678-...' || tenantId=='87654321-...'].{id:tenantId, displayName:displayName}" -o json

# Get principals from specific tenant
az ad user list --tenant 12345678-1234-1234-1234-123456789012 --query "[].{id:id, displayName:displayName}" -o json

# Get subscriptions from specific tenants
az account list --query "[?tenantId=='12345678-...' || tenantId=='87654321-...'].{id:id, displayName:name}" -o json
```

Use `scripts/validate-azure-cli-commands.sh` to validate these commands in your environment.

### Debug Output

When `--debug` is enabled, failed mapping resolutions are reported with context showing which resource referenced each unmapped ID:

```markdown
## Debug Information

### Principal Mapping

Principal Mapping: Loaded successfully from 'azure-mappings.json'
- Found 45 principals
- Found 3 subscriptions
- Found 2 management groups
- Found 1 tenant
- Found 5 custom roles

Failed to resolve 4 IDs:
- Subscription `12345678-1234-1234-1234-123456789012` (referenced in `azurerm_resource_group.example`) - not found in mapping file
- Management group `mg-unknown` (referenced in `azurerm_management_group_policy_assignment.test`) - not found in mapping file
- Tenant `87654321-4321-4321-4321-210987654321` (referenced in `azuread_user.example`) - not found in mapping file
- Role definition `abcdef12-3456-7890-abcd-ef1234567890` (referenced in `azurerm_role_assignment.reader`) - not found in mapping file or built-in roles
```

### Fallback Behavior

When mappings are not available or an ID is not found:
- Subscriptions display as raw GUID
- Management groups display as raw ID (without 🗂️ icon)
- Tenants display as raw GUID (without 🏢 icon)
- Role definitions display as raw GUID or the `role_definition_name` attribute if available (without 🛡️ icon)
- All Azure resource IDs continue to use readable formatting with the IDs they contain

### Usage

```bash
# Without mapping (uses raw IDs and built-in roles)
tfplan2md plan.json

# With extended mapping
tfplan2md --principal-mapping azure-mappings.json plan.json

# Docker with extended mapping
docker run -v $(pwd):/data oocx/tfplan2md \
  --principal-mapping /data/azure-mappings.json \
  /data/plan.json --output /data/plan.md

# With debug output to see failed resolutions
tfplan2md --debug --principal-mapping azure-mappings.json plan.json
```

## Identity Resolution

**Status:** ✅ Implemented  
**Related specification:** [docs/features/147-guid-display-name-resolution/specification.md](features/147-guid-display-name-resolution/specification.md)

tfplan2md shows the name behind an ID wherever a report displays one: attribute tables, collections, `Large values`, drift entries, resource summary lines and references to values known after apply. A resolved value shows its icon and name in the cell, and a collapsed `🆔 Identifiers (N)` legend below the resource keeps the full ID and says where the name came from. This applies to attributes of any resource and provider, including generic ones such as `msgraph_resource` and `azapi_resource`.

Resolution is on by default. Built-in names and resources of the plan need no configuration; a [mapping file](#extended-mapping-file-format) adds your own users, groups, applications and other objects. tfplan2md never calls a network service.

```markdown
| Attribute | Value |
| ----------- | ------- |
| body.conditions.applications.excludeApplications | `Microsoft Admin Portals` |
| body.conditions.applications.includeApplications | `💻 Microsoft Graph`<br>`💻 Windows Azure Service Management API`<br>`💻 Office 365 Exchange Online`<br>`💻 Azure Portal` |
| body.conditions.users.excludeUsers | `👤 Break Glass Account` |
| body.conditions.users.includeRoles | `🛡️ Global Administrator` |
| body.grantControls.authenticationStrength.id | `🔑 Multifactor authentication` |
```

### What is resolved

- **Standalone GUIDs.** The whole value must be a GUID in the hyphenated form; upper and lower case are equal. GUIDs inside longer text, URLs or map keys are not resolved. Azure resource IDs have [their own formatting](#universal-azure-resource-id-detection).
- **Randomly generated GUIDs** (version 4) resolve in any attribute when they exactly match an entry of a source.
- **Well-known IDs that are not random**, such as `00000000-0000-0000-0000-000000000004`, also appear as placeholders. They resolve only where the attribute path names their category (see [Path hints](#path-hints)).
- **Attributes that tfplan2md recognises by name** resolve as described in [Azure Display Enhancements](#azure-display-enhancements), [Azure DevOps Principal Mapping](#azure-devops-principal-mapping) and [Azure AD App Role Assignment Enhancement](#azure-ad-app-role-assignment-enhancement-feature-124): for example `principal_id`, `tenant_id`, `subscription_id`, `role_definition_id`, `app_role_id` and Azure DevOps members. They use the same cell format and legend.

A resource's own `id`, `object_id` and `client_id` stay raw. An ID without a match stays in the cell in full. Names never decide whether two values are equal: comparison always uses the raw value.

### Sources and precedence

The first source with an unambiguous match wins:

1. **The mapping file** passed with `--principal-mapping`. When a section lists the same GUID twice, in any case, the last entry wins. Azure DevOps descriptors are case-sensitive.
2. **The plan itself.** Every resource of the plan or its prior state that has a GUID in `id`, `object_id` or `client_id` gives that ID its display name. A resource without a display name is named by its address, for example `random_uuid.role_id`.
3. **Built-in catalogs:** Microsoft Entra built-in roles, the three built-in authentication strengths, common Microsoft first-party applications, Azure RBAC built-in roles, Microsoft Graph application permissions and Conditional Access keywords.

| Icon | Object | Mapping sections |
| ---- | ------ | ---------------- |
| 👤 | User | `users` |
| 👥 | Group | `groups` |
| 💻 | Application or service principal | `applications` (by application (client) ID), `servicePrincipals` (by object ID) |
| 🛡️ | Microsoft Entra role, Azure role or app permission | `directoryRoles` (Entra), `roles` (Azure RBAC) |
| 📍 | Conditional Access named location | `namedLocations` |
| 🔑 | Authentication strength or subscription | `subscriptions` |
| 🏢 | Tenant | `tenants` |
| 🗂️ | Management group | `managementGroups` |

When an ID is in several mapping sections and no path hint selects one, the cell keeps the raw ID and the legend lists every candidate as `(ambiguous)`.

### Path hints

The last named segment of the attribute path can name the category of its values. Upper and lower case, underscores and list indices do not matter, so `includeUsers` in a Microsoft Graph body and `included_users` of `azuread_conditional_access_policy` both match.

| Path | Category | Conditional Access keywords |
| ---- | -------- | --------------------------- |
| ends with `Users` | users | `All` → All users, `None` → None, `GuestsOrExternalUsers` → All guest and external users |
| ends with `Groups` | groups | |
| ends with `Roles` | directory roles | |
| ends with `Applications` | applications | `All` → All cloud apps, `None` → None, `Office365` → Office 365, `MicrosoftAdminPortals` → Microsoft Admin Portals |
| ends with `Locations` | named locations | `All` → Any location, `AllTrusted` → All trusted locations |
| `tenantId` | tenants | |
| `authenticationStrength.id`, `authenticationStrengthPolicyId` | authentication strengths | |

A hint allows well-known IDs and keywords of its category, and it selects the section when an ID is in more than one.

### Identifier legend

Each resource with at least one resolved value ends with a legend, after its tables and `Large values` and before `Provider settings`. It lists each ID once, in order of first appearance, and stays collapsed whatever `--details` says:

```markdown
<details><summary>🆔 Identifiers (9)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Microsoft Admin Portals | `MicrosoftAdminPortals` | built-in keyword |
| Microsoft Graph | `00000003-0000-0000-c000-000000000000` | built-in (path hint) |
| Windows Azure Service Management API | `797f4846-ba00-4fd7-ba43-dac1f8f63013` | built-in |
…
```

| Source | Name comes from |
| ------ | --------------- |
| `mapping: <section>` | a section of the mapping file (`mapping: principals` for the flat format) |
| `plan: <address>` | a resource of the same plan |
| `built-in` | a built-in catalog |
| `built-in (path hint)` | a well-known ID, resolved because of its attribute path |
| `built-in keyword` | a Conditional Access keyword |
| `… (ambiguous)` | one of several candidates; the cell keeps the raw ID |

When two different IDs shown in one resource have the same name, each cell also shows the full ID, so they never look alike:

```markdown
| body.conditions.users.excludeUsers | ➖ `👤 John Smith (aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa)` | ➕ `👤 John Smith (bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb)` |
```

A masked value is never resolved, never listed in a legend and never written to the unresolved GUIDs file. A resource whose name is masked gives no name to others.

### Summary lines of Microsoft Graph resources

The summary line of an `msgraph_resource` or `msgraph_update_resource` says what the object is, based on its `url`:

| `url` | Kind |
| ----- | ---- |
| `identity/conditionalAccess/policies` | 🔐 CA policy |
| `identity/conditionalAccess/namedLocations` | 📍 Named location |
| `policies/crossTenantAccessPolicy/partners` | 🤝 Cross-tenant partner |
| `groups` | 👥 Group |
| `applications` | 💻 Application |
| `servicePrincipals` | 💻 Service principal |
| `roleManagement/directory/roleAssignments` | 🛡️ Directory role assignment |

A Conditional Access policy also shows its state: 🟢 On, 🧪 Report-only or ⚪ Off, with a transition when the state changes. A cross-tenant partner shows its tenant, by name when it resolves and by ID otherwise:

```markdown
<summary>🔄 msgraph_resource <b><code>conditional_access_policies["require_mfa_guests"]</code></b> — <code>🔐 CA policy</code> <code>Require MFA for guests</code> <code>🧪 Report-only → 🟢 On</code> | 1 🔧 body.state</summary>
<summary>🔄 msgraph_update_resource <b><code>cross_tenant_partner["fabrikam"]</code></b> — <code>🤝 Cross-tenant partner</code> <code>🏢 Fabrikam Ltd</code> | 2 🔧 …</summary>
```

### Summary lines of other resource types

Summary lines show resolved names the same way as table cells: icon and name on the line, the ID in the legend. A line names an ID exactly when the attribute's table cell names it, whether the name comes from the mapping file, the plan or a built-in catalog. The icon is the one of the object's kind, for example 💻 for a service principal:

```markdown
<summary>➕ azuread_app_role_assignment <b><code>graph_user_read</code></b> — <code>💻 Deployment Pipeline</code> → <code>🛡️ User.Read.All</code> → <code>🎯 Microsoft Graph</code></summary>
```

The legend lists these names also when no table shows the value. An update of a role assignment's description, for example:

```markdown
<summary>🔄 azurerm_role_assignment <b><code>subscription_reader</code></b> — <code>👤 Sam Patel</code> → <code>🛡️ Reader</code> on subscription <code>🔑 Production</code></summary>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| description | `Temporary access` | `On-call access` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Sam Patel | `40404040-4040-4040-8040-404040404040` | mapping: users |
| Reader | `acdd72a7-3385-48ef-bd42-f606fba81ae7` | built-in |
| Production | `d1828a48-fced-4ea2-b2ec-4b9623f327fd` | mapping: subscriptions |

</details>
```

This applies to `azuread_group_member`, `azuread_app_role_assignment`, `azuread_directory_role_assignment`, `azuread_service_principal_delegated_permission_grant`, `azurerm_role_assignment`, `azurerm_role_management_policy` and `azurerm_pim_eligible_role_assignment`, to the `application_id` of `azuread_service_principal`, and to a `subscription_id` or a `--summary-name-attributes` value on the summary line of any other type. Summary lines still show an ID when:

- no source knows its name, or it is ambiguous; the legend lists the candidates of an ambiguous ID
- two objects shown in the resource have the same name, as in table cells
- the name comes from the resource's own attributes, such as `resource_display_name`: this is not a resolution, so no legend row lists the ID

`🎯` marks the target of an assignment or grant (`resource_object_id`), whatever its kind. When the mapping file does not tell the kind of a principal, the line keeps the icon of its attribute. `azurerm_subscription` names itself and keeps its own ID.

### Values known after apply

A value that comes directly from another resource of the plan shows that resource's name and the referenced attribute:

```markdown
| body.conditions.locations.excludeLocations | `📍 Corporate egress` (known after apply: id of `msgraph_resource.named_location[0]`) |
```

Values driven by `each.value`, `each.key`, `count.index`, variables or locals, and references to a resource without a name, keep the marker described in [Known-After-Apply Rendering](#known-after-apply-rendering). The referenced attribute (`id of`) is left out when the expression uses several attributes of the resource, because the plan does not say which one the value comes from. These values have no ID yet, so they add no legend row.

### Drift

Drift values resolve like planned values. An entry for a single resource also shows the resource's display name, and each entry with a resolved value contains its own legend:

```markdown
<details><summary>🚩 azuread_group <code>azuread_group.ca_exclusion</code> — <code>👥 CA Exclusion - Emergency</code> — 1 <code>members</code> entry not managed by any <code>azuread_group_member</code> in this state: <code>👤 Sam Patel</code></summary>

- ➕ <code>👤 Sam Patel</code>

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Sam Patel | `40404040-4040-4040-8040-404040404040` | mapping: users |

</details>

</details>
```

### Turning resolution off

`--no-resolve-guids` turns off the names described in this section, and with them every legend. Attributes that tfplan2md recognises by name are still resolved, but show the ID beside the name, because no legend holds it:

```text
Default:             | tenant_id | `🏢 Fabrikam Ltd` |
--no-resolve-guids:  | tenant_id | `🏢 Fabrikam Ltd (33333333-3333-4333-8333-333333333333)` |
```

Summary lines that name users, groups, applications or scopes show the ID beside the name again, with the same icons as in earlier versions. The kind, display name and state on summary lines of Microsoft Graph resources do not depend on the option.

### Finding unresolved GUIDs

`--unresolved-guids <file>` writes every GUID that tfplan2md considered but could not name, with the places where it occurs. The report does not change, and the file is written even when the list is empty. A path that cannot be written is an error with a non-zero exit code.

```json
{
  "unresolved": [
    {
      "id": "7e7e7e7e-7e7e-4e7e-8e7e-7e7e7e7e7e7e",
      "paths": [
        "module.ca_edge.msgraph_resource.edge_cases: body.notes.ticketId"
      ]
    }
  ]
}
```

`scripts/lookup-unresolved-guids.py` in the [repository](https://github.com/oocx/tfplan2md) looks these IDs up in Microsoft Graph and adds them to the mapping file, so the next run shows their names:

```bash
tfplan2md plan.json --principal-mapping principals.json --unresolved-guids unresolved.json
scripts/lookup-unresolved-guids.py unresolved.json principals.json
```

The script needs Python 3 and a signed-in Azure CLI session (`az login`) with permission to read directory objects. It adds users, groups, service principals and applications, never overwrites an existing entry, creates the mapping file when it does not exist, and prints the IDs it could not find. It refuses a mapping file in the legacy flat format, because tfplan2md ignores flat entries once a file has sections. Custom directory roles and named locations are not directory objects; use the [export commands](#azure-cli-export-commands) for them. The script is not part of the Docker image.

## Names for Networks and IP Addresses

**Status:** pre-release, from `2.0.0-beta.2`. 1.x versions do not have it.  
**Related specification:** [docs/features/171-html-output/specification-network-names.md](features/171-html-output/specification-network-names.md)

Wherever a report marks a network or an IP address with 🌐, it also shows the name, in markdown and HTML:

| Shown | Meaning |
|-------|---------|
| `🌐 10.20.4.0/24 (snet-app)` | The network with exactly this range |
| `🌐 10.10.5.31 (in snet-build)` | The smallest named network around the address |
| `🌐 10.0.1.0/24 (snet-a or snet-b)` | Several networks have this range. The plan does not show which one is meant. |
| `🌐 10.20.9.0/24 (snet-batch, removed)` | This plan removes the network |
| `🌐 10.20.1.0/24 (snet-new, before: snet-old)` | This plan replaces one network by another with the same range |
| `🌐 10.20.1.0/24 (snet-app, before)` | The network stays, but gives up this range |
| `🌐 198.51.100.24` | Nobody named this address |

The address itself always stays visible. `0.0.0.0/0`, `::/0`, `*` and service tags never get a name. If networks or subnets share a
name, the name of the virtual network is put before it: `vnet-hub/default`. The card of a network does not repeat its own name.

### Options for names

| Option | Description |
|--------|-------------|
| `--network-mapping <file>` | Name networks and IP addresses with a JSON file, in addition to the names from the plan |
| `--no-network-names` | Show networks and IP addresses without names; the mapping file is not read |

### Names from the plan

They need no option. Virtual networks, subnets, network interfaces, private endpoints, public IP addresses and prefixes, load balancers,
firewalls and local network gateways of `azurerm` give names, and virtual networks and subnets of `azapi`. Data sources and resources
without changes count, too.

### Network mapping file

```json
{
  "networks": [
    {
      "range": "10.20.1.0/24",
      "name": "snet-web",
      "description": "Web servers behind the application gateway",
      "resourceId": "/subscriptions/.../virtualNetworks/vnet-shop-prod/subnets/snet-web"
    },
    { "range": "203.0.113.7", "name": "office-berlin", "description": "VPN exit of the Berlin office" }
  ]
}
```

| Field | Required | Meaning |
|-------|----------|---------|
| `range` | yes | A network or a single address, IPv4 or IPv6 |
| `name` | yes, unless `resourceId` is there | Short name. Without it, the name of the resource is used. |
| `description` | no | Your own text. Only the HTML report shows it. |
| `resourceId` | no | Azure ID of the network, or of the resource that has the address |

- The same `range` may occur more than once, because separate networks often use the same addresses. All names are then shown. To
  avoid that, use one file per environment.
- If the plan has the same network, the name and description of the file count.
- Without a `description`, the HTML report makes one from the resource ID: "Virtual Machine vm-build-01 in subscription Shared
  Services". The name of the subscription comes from the [principal mapping](#extended-mapping-file-format).
- Unknown fields are ignored. An entry with a mistake gives a warning, and all others count. A file that cannot be read gives a
  warning, and the report is written without its names.
- `--debug` lists how many entries were read, which names were used and which addresses have none.

### Creating the file from Azure

[`scripts/create-network-mapping.cs`](https://github.com/oocx/tfplan2md/blob/main/scripts/create-network-mapping.cs) reads virtual
networks, subnets, network interfaces, public IP addresses and prefixes, load balancers, application gateways, firewalls and API
Management services with Azure Resource Graph. It is a C# file that needs no project, but the .NET 11 SDK and a signed-in Azure CLI
(`az login`). It is not part of the Docker image, and tfplan2md itself never uses the network.

```bash
dotnet run scripts/create-network-mapping.cs -- networks.json --subscription "Shared Services" --subscription "Shop Production"
```

| Option | Effect |
|--------|--------|
| *(none)* | Reads the active subscription |
| `--subscription <name or ID>` | Reads this subscription. Can be repeated. |
| `--management-group <ID>` | Reads all subscriptions below it |
| `--networks-only` | Only virtual networks and subnets, no single addresses |
| `--prune` | Removes entries that Azure no longer has |

Run it again at any time. It adds what is new and never changes a `name` or a `description`, so you can edit both. Entries without a
`resourceId` are yours, and the script does not touch them. Entries that Azure no longer returns are listed, but stay in the file: a
missing resource can also mean that the account may not read it. `--prune` removes them, except entries with a description, and entries
of a subscription for which Azure returned nothing at all.

### In the HTML report

- The popover of an address shows the description, the resource ID, the networks around it, what this plan does with the network, and
  where the name comes from. For a wide range such as `10.0.0.0/8` it lists the named networks inside.
- The traffic matrix and the review notes about security rules show the names, too.
- The search finds all resources that show a name.

### What becomes public

Names, descriptions and resource IDs become part of the report. If you publish reports of a private network, for example in a public pull
request, readers see more than before. The report contains only entries for addresses that it shows, the networks around them and the
networks in a wide range. `--no-network-names` leaves out all of them.

A sensitive address is hidden, gets no name and is not used as a name for others.

### Known limits

- Ranges of IPv6 addresses (`fd00:20::/48`) in ordinary attribute tables have never been marked as networks, so they get no name there.
  Single IPv6 addresses do, and so do IPv6 ranges in the traffic matrix.
- Names do not appear in large values, scripts, JSON code and free text.

## Enhanced Azure Role Assignment Display

The `azurerm_role_assignment` resource uses a table-based format with human-readable summaries, semantic icons, and clean resource naming instead of cryptic GUIDs and technical paths.

**Features:**
- **Semantic icons**: Principal types show `👤 User`, `👥 Group`, or `💻 ServicePrincipal`; roles show `🛡️` shield icon
- **Local resource names**: Summaries show clean names (e.g., `rg_reader`) instead of full module paths
- **Comprehensive built-in role mapping**: All 473 Azure built-in role definition GUIDs are automatically mapped to friendly names (e.g., "Reader", "Contributor", "Storage Blob Data Reader")
- **Hierarchical scope display**: Azure resource scopes are parsed and displayed with clear context:
  - Management Groups: `my-mg (Management Group)`
  - Subscriptions: `subscription sub-id`
  - Resource Groups: `my-rg in subscription sub-id`
  - Resources: Recognizes 20+ common Azure resource types with friendly names:
    - Compute: Virtual Machine, Virtual Machine Scale Set, AKS Cluster, Managed Disk
    - Storage: Storage Account, Key Vault, Container Registry, Cosmos DB Account
    - Networking: Virtual Network, Subnet, Load Balancer, Application Gateway, Azure Firewall, Private Endpoint
    - Web/Apps: App Service, App Service Plan, SQL Server, SQL Database
    - Monitoring: Log Analytics Workspace, Application Insights
    - Data: Azure Cache for Redis, Event Hubs Namespace, Service Bus Namespace
    - Graceful fallback to capitalized type names for unmapped resources
- **Optional principal mapping**: Map principal IDs to names using a JSON file with the `--principal-mapping` (or `--principals`, `-p`) flag
- **Table-based output**: Clean collapsible `<details>` sections with attribute tables
- **Smart summaries**: One-line summary showing principal → role → scope relationship

**Example output:**
```markdown
<details>
<summary>➕ azurerm_role_assignment <b><code>rg_reader</code></b> — <code>👤 Jane Doe</code> → <code>🛡️ Reader</code> on <code>📁 rg-tfplan2md-demo</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-tfplan2md-demo` in subscription `🔑 Production` |
| role_definition_id | `🛡️ Reader` |
| principal_id | `👤 Jane Doe` |
| principal_type | `👤 User` |
| role_definition_name | `🛡️ Reader` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Jane Doe | `00000000-0000-0000-0000-000000000001` | mapping: users |
| Reader | `acdd72a7-3385-48ef-bd42-f606fba81ae7` | built-in |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>
```

Note how the summary shows:
- Local resource name `rg_reader` instead of full module path
- Principal with icon: `👤 Jane Doe`
- Role with icon: `🛡️ Reader`

**Usage:**
```bash
# Without principal mapping (role and scope are still enhanced)
tfplan2md plan.json

# With principal mapping
tfplan2md --principal-mapping principals.json plan.json

# Docker with principal mapping
docker run -v $(pwd):/data oocx/tfplan2md \
  --principal-mapping /data/principals.json /data/plan.json
```

**Creating a principal mapping file:**

The mapping file supports principals plus Azure metadata (subscriptions, management groups, tenants, and custom roles). The new sections use an array-of-objects format; existing principal-only files remain supported.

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
```

**Multi-tenant mapping (specific tenants only):**

Use per-tenant queries when you're signed into multiple tenants but only want a subset. The simplest approach is to switch the active tenant and run the queries for each one.

```bash
# Pick a tenant ID from your allowed tenants
az account tenant list --query "[].{id:tenantId,displayName:displayName}" -o json

# Repeat these commands per tenant
TENANT_ID="12345678-1234-1234-1234-123456789012"
az account set --tenant "$TENANT_ID"

# Principals (Azure AD) for this tenant
az ad user list --all --query "[].{id:id,displayName:displayName}" -o json
az ad group list --query "[].{id:id,displayName:displayName}" -o json
az ad sp list --all --query "[].{id:id,displayName:displayName}" -o json

# Subscriptions for this tenant
az account list --query "[?tenantId=='$TENANT_ID'].{id:id,displayName:name}" -o json

# Management groups for this tenant
az account management-group list --query "[].{id:name,displayName:displayName}" -o json

# Custom roles for this tenant
az role definition list --custom-role-only true --query "[].{id:name,displayName:roleName}" -o json
```

Export commands for `directoryRoles`, `applications` and `namedLocations` are in [Azure CLI Export Commands](#azure-cli-export-commands).

If you're collecting data from multiple tenants, repeat the block for each tenant and merge the resulting JSON arrays (for example, using `jq -s 'add'`) before assembling the final mapping file.

The extended mapping JSON format:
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
  ]
}
```

The type (User, Group, ServicePrincipal) is automatically read from the Terraform plan's `principal_type` attribute and shown as the icon: `👤 Jane Doe`. The principal ID is listed in the resource's `🆔 Identifiers` legend.

## Enhanced Azure AD Resource Display

**Status:** ✅ Implemented  
**Related specification:** [docs/features/053-azuread-resources-enhancements/specification.md](features/053-azuread-resources-enhancements/specification.md)

Azure AD resources now use specialized templates with semantic icons and informative summaries that make identity infrastructure changes easier to review at a glance. Resource summaries display key identity attributes with visual icons, enabling quick scanning without expanding details.

**Supported resources:**
- `azuread_user` - Users with display name, UPN, and email
- `azuread_invitation` - Guest user invitations
- `azuread_group_member` - Group membership relationships
- `azuread_group` - Groups with member count by type
- `azuread_service_principal` - Service principals with application ID
- `azuread_group_without_members` - Groups without member tracking

**Icon mapping:**

| Icon | Meaning | Used For |
|------|---------|----------|
| 👤 | User | User principals, user display names |
| 👥 | Group | Group principals, group display names |
| 💻 | Service Principal | Service principal display names |
| 🆔 | Identifier | User principal names, application IDs, group names |
| 📧 | Email | Email addresses (mail, user_email_address) |
| ❓ | Unknown | Principals with unresolvable type |

**Key features:**
- **Semantic icons**: Visual indicators for principal types, identifiers, and emails
- **Concise summaries**: Key attributes visible without expanding details
- **Member counting**: Groups show member counts by type (users, groups, service principals)
- **Type-adaptive icons**: Group member icons adapt based on member type
- **Principal mapping support**: Resolves principal IDs to names when mapping file is provided
- **Graceful degradation**: Missing optional attributes (description, mail) are omitted cleanly

**Example: azuread_user**

```markdown
<details>
<summary>➕ azuread_user <b><code>jane</code></b> — <code>👤 Jane Doe</code> (<code>🆔 jane.doe@example.com</code>) <code>📧 jane.doe@example.com</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| display_name | `👤 Jane Doe` |
| user_principal_name | `🆔 jane.doe@example.com` |
| mail | `📧 jane.doe@example.com` |

</details>
```

**Example: azuread_group with member counts**

```markdown
<details>
<summary>➕ azuread_group <b><code>platform</code></b> — <code>👥 Platform Team</code> - Core platform engineering team | <code>2 👤 1 👥 1 💻 1 ❓</code> | ➕ 5 members</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Core platform engineering team` |
| display_name | `Platform Team` |

#### Members — `azuread_group.platform`

| Change | Member |
| -------- | -------- |
| ➕ | `user-100` |
| ➕ | `user-101` |
| ➕ | `group-100` |
| ➕ | `spn-200` |
| ➕ | `unknown-999` |

</details>
```

`azuread_group` has its own renderer, so its members appear in a provider-specific **Members** table rather than as a generic attribute row. The member count `2 👤 1 👥 1 💻 1 ❓` shows:
- 2 Users (👤)
- 1 Group (👥)
- 1 Service Principal (💻)
- 1 Unknown principal type (❓)

**Example: azuread_group_member with principal mapping**

```markdown
<details>
<summary>➕ azuread_group_member <b><code>devops_jane</code></b> — <code>👥 DevOps Team</code> → <code>👤 Jane Doe</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| group_object_id | `group-100` |
| member_object_id | `user-100` |

<details><summary>🆔 Identifiers (2)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| DevOps Team | `group-100` | mapping: groups |
| Jane Doe | `user-100` | mapping: users |

</details>

</details>
```

When principal mapping is provided (`--principal-mapping principals.json`), group and member IDs are resolved to friendly names with appropriate icons, and the legend lists the IDs. The arrow (`→`) clearly shows the membership relationship: group → member.

**Example: azuread_service_principal**

```markdown
<details>
<summary>➕ azuread_service_principal <b><code>terraform_spn</code></b> — <code>💻 terraform-spn</code> (<code>🆔 app-123-456</code>) Terraform automation service principal</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| display_name | `terraform-spn` |
| application_id | `app-123-456` |
| description | `Terraform automation service principal` |

</details>
```

**Usage:**

```bash
# Without principal mapping (shows IDs)
tfplan2md plan.json

# With principal mapping (resolves names)
tfplan2md --principal-mapping principals.json plan.json

# Docker with principal mapping
docker run -v $(pwd):/data oocx/tfplan2md \
  --principal-mapping /data/principals.json /data/plan.json
```

**Principal mapping file format:**

The nested format organizes principals by type. Each of `users`, `groups` and `servicePrincipals` is either an object map (below) or an array of `{ "id", "displayName" }` objects, the shape the `az ad … list` export commands produce:

```json
{
  "users": {
    "user-guid-1": "Jane Doe",
    "user-guid-2": "John Smith"
  },
  "groups": {
    "group-guid-1": "DevOps Team",
    "group-guid-2": "Platform Team"
  },
  "servicePrincipals": {
    "spn-guid-1": "Terraform Automation"
  }
}
```

The legacy flat format (all principals in one dictionary) is also supported for backwards compatibility.

## Azure DevOps Principal Mapping

**Status:** ✅ Implemented  
**Related specification:** [docs/features/086-azdo-principal-mapping/specification.md](features/086-azdo-principal-mapping/specification.md)

tfplan2md now supports mapping Azure DevOps user IDs, group descriptors, and project IDs to human-readable display names using the same principal mapping JSON file as Azure AD entities. This enhancement makes Terraform plans for Azure DevOps resources significantly more readable by replacing cryptic GUIDs and descriptors with recognizable names.

### Features

- **Three entity types**: Map Azure DevOps users or identity descriptors, groups, and projects to display names
- **Automatic resolution**: Entities are automatically resolved in group memberships, team rosters, and project references
- **Unified mapping file**: Add `azdoUsers`, `azdoGroups`, and `azdoProjects` sections to your existing principals.json
- **Consistent display format**: Azure DevOps entities display as icon and name, like all [resolved identities](#identity-resolution); the GUID or descriptor is listed in the resource's `🆔 Identifiers` legend
- **Full descriptor support**: Group, user and mapped service identity descriptors, such as `vssgp.*`, `aad.*` and `svc.*`, resolve in attribute tables, in parent-child member and administrator tables (`azuredevops_group`, `azuredevops_team`) and in `Large values` blocks, whatever their length. The legend shows the descriptor in full
- **Long descriptors stay out of `Large values`**: A descriptor longer than 100 characters that resolves shows only its name in the attribute table. In a list, a long entry without a mapping shows `(see Large values)` in the table cell and stays in full in `Large values`, next to the names of the other entries
- **Diagnostic support**: Debug output shows entity counts and failed resolutions

### Mapping File Format

Add three new optional sections to your principal mapping JSON file:

```json
{
  "users": {
    "00000000-0000-0000-0000-000000000001": "Jane Doe"
  },
  "groups": {
    "00000000-0000-0000-0000-000000000002": "DevOps Team"
  },
  "azdoUsers": {
    "4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b": "John Smith",
    "7f8e9d0c-1b2a-3c4d-5e6f-7a8b9c0d1e2f": "Alice Johnson",
    "svc.<descriptor>": "Project Collection Build Service"
  },
  "azdoGroups": {
    "vssgp.Uy0xLTktMTU1MTM...": "Platform Team",
    "aadgp.Uy0.ReleaseManagers": "Release Managers"
  },
  "azdoProjects": {
    "8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f": "Infrastructure Project",
    "1a2b3c4d-5e6f-7a8b-9c0d-1e2f3a4b5c6d": "Application Platform"
  }
}
```

All sections are optional—include only what you need. `azdoUsers` accepts the user GUIDs returned by Azure DevOps as well as the descriptors emitted in membership attributes, including `svc.*` service identities.

### Rendered Output

**Before** (without mapping):
```markdown
#### Members — `azuredevops_group.release_managers`

| Change | Member | Terraform Resource |
| -------- | -------- | -------------------- |
| ➕ | aadgp.Uy0.AliceUser | `azuredevops_group_membership.release_managers_membership_alice` |
| ➕ | aadgp.Uy0.BobUser | `azuredevops_group_membership.release_managers_membership_bob` |
```

**After** (with mapping):
```markdown
#### Members — `azuredevops_group.release_managers`

| Change | Member | Terraform Resource |
| -------- | -------- | -------------------- |
| ➕ | `👤 Alice Smith` | `azuredevops_group_membership.release_managers_membership_alice` |
| ➕ | `👤 Bob Johnson` | `azuredevops_group_membership.release_managers_membership_bob` |

<details><summary>🆔 Identifiers (2)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Alice Smith | `aadgp.Uy0.AliceUser` | mapping: azdoUsers |
| Bob Johnson | `aadgp.Uy0.BobUser` | mapping: azdoUsers |

</details>
```

### Debug Output

When `--debug` is enabled, diagnostic output includes Azure DevOps entity counts and failed resolutions:

```markdown
## Debug Information

### Principal Mapping

Principal Mapping: Loaded successfully from 'principals.json'
- Found 45 principals
- Found 3 azdo users, 2 azdo groups, 1 azdo project

Failed to resolve 1 azdo entity:
- User `unknown-guid` (referenced in `azuredevops_group_membership.example`)
```

### Usage

```bash
# Without mapping
tfplan2md plan.json

# With Azure DevOps mapping
tfplan2md --principal-mapping principals.json plan.json

# Docker with mapping
docker run -v $(pwd):/data oocx/tfplan2md \
  --principal-mapping /data/principals.json \
  /data/plan.json --output /data/plan.md

# With debug output
tfplan2md --debug --principal-mapping principals.json plan.json
```

**Result:** Azure DevOps resources are easier to review by showing recognizable names instead of GUIDs and descriptors, improving the quality of Azure DevOps infrastructure change reviews.

## Azure DevOps Repository Mapping and Branch/Repo Icons

**Status:** ✅ Implemented  
**Related specification:** [docs/features/098-azdo-repo-mapping-and-icons/specification.md](features/098-azdo-repo-mapping-and-icons/specification.md)

This feature extends the principal mapping system to support Azure DevOps repositories and adds semantic icons for repositories and branches/refs, making Terraform plans for Azure DevOps resources more readable and scannable.

### Features

- **Repository mapping**: Map Azure DevOps repository GUIDs to human-readable display names via `azdoRepositories` section
- **Repository icon (🗃️)**: Automatically applied to repository-related attributes (`repo_id`, `repository_id`, `source_repo_id`, `target_repo_id`)
- **Branch icon (⎇)**: Automatically applied to branch/ref attributes (`default_branch`, `branch_name`, `ref_name`, `source_branch`, `target_branch`)
- **Consistent display format**: Mapped repositories display as icon and name, for example `🗃️ Infrastructure Repo`, with the GUID in the resource's `🆔 Identifiers` legend; unmapped repositories display as `🗃️ <GUID>`
- **Unified mapping file**: Uses the same principals.json file as Azure AD and other Azure DevOps entities
- **Provider-agnostic icons**: Semantic icons apply to any provider using matching attribute names
- **Diagnostic support**: Debug output shows repository mapping counts and failed resolutions

### Mapping File Format

Add the optional `azdoRepositories` section to your principal mapping JSON file:

```json
{
  "azdoUsers": {
    "4a2c5e2b-3b4f-4e6f-8a9b-1c2d3e4f5a6b": "John Smith"
  },
  "azdoGroups": {
    "vssgp.Uy0xLTktMTU1MTM...": "Platform Team"
  },
  "azdoProjects": {
    "8f7e6d5c-4b3a-2c1d-0e9f-8a7b6c5d4e3f": "Infrastructure Project"
  },
  "azdoRepositories": {
    "a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d": "Infrastructure Repo",
    "f9e8d7c6-b5a4-3210-fedc-ba9876543210": "Web Application Repo"
  }
}
```

### Rendered Output

**Before** (without mapping or icons):
```markdown
| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection |
| ---- | ------- | ------ | --------- | ------------- | ------------------ |
| `TfsGit` | `a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d` | `refs/heads/main` | `azure-pipelines.yml` | `✅ true` | - |
```

**After** (with mapping and icons):
```markdown
| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection |
| ---- | ------- | ------ | --------- | ------------- | ------------------ |
| `TfsGit` | `🗃️ Infrastructure Repo` | `⎇ refs/heads/main` | `azure-pipelines.yml` | `✅ true` | - |

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Infrastructure Repo | `a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d` | mapping: azdoRepositories |

</details>
```

### Usage

```bash
# With repository mapping
tfplan2md --principal-mapping principals.json plan.json

# With debug output to see repository counts
tfplan2md --debug --principal-mapping principals.json plan.json
```

**Result:** Azure DevOps resources referencing repositories and branches are visually clearer with semantic icons, and repository GUIDs are replaced with recognizable names, making build definitions, branch policies, and git repository resources easier to review.

## Parent-Child Resource Grouping (Inline Child Tables)

**Status:** ✅ Implemented  \
**Related specification:** [docs/features/068-parent-child-resource-grouping/specification.md](features/068-parent-child-resource-grouping/specification.md)

Some Terraform providers model related data in a parent-child pattern: children can be managed either inline on the parent resource (via an attribute like `members`) or as separate standalone resources (like `azuread_group_member`).

tfplan2md detects these configured parent-child relationships and renders the children as tables inside the parent resource section. This reduces scrolling and makes it easier to understand “what belongs to what” during reviews.

### Supported patterns

**Azure Active Directory:**
- `azuread_group` → inline `members` / separate `azuread_group_member`

**Azure DevOps:**
- `azuredevops_group` → inline `members` / separate `azuredevops_group_membership`
- `azuredevops_team` → inline `members` / separate `azuredevops_team_members`
- `azuredevops_team` → inline `administrators` / separate `azuredevops_team_administrators`

**Azure Resource Manager (Network Resources):**
- `azurerm_virtual_network` → inline `subnet` / separate `azurerm_subnet`
- `azurerm_dns_zone` → separate DNS records (`azurerm_dns_a_record`, `azurerm_dns_aaaa_record`, `azurerm_dns_cname_record`, `azurerm_dns_mx_record`, `azurerm_dns_ns_record`, `azurerm_dns_ptr_record`, `azurerm_dns_srv_record`, `azurerm_dns_txt_record`, `azurerm_dns_caa_record`)
- `azurerm_private_dns_zone` → separate private DNS records (same types as public, prefixed with `azurerm_private_dns_*`)
- `azurerm_route_table` → inline `route` / separate `azurerm_route`
- `azurerm_network_security_group` → inline `security_rule` / separate `azurerm_network_security_rule`

A name in Azure is unique only within its resource group. So a separate child resource is grouped only under a parent of the same resource group, and never under one whose resource ID does not fit. If several parents still fit, for example because the plan does not say the resource group yet, the resource ID, the reference in the configuration and the module decide. If they don't either, the child keeps a section of its own, so it is never shown under the wrong parent.

### Table behavior

- **Create/Delete**: Child tables omit the “Change” column (the parent action already implies the change).
- **Update/Replace**: Child tables include a “Change” column using the same indicators as resource changes (➕, 🔄, ❌, ⏺️).
- **Terraform Resource column**:
  - Inline children show the inline attribute name (for example: `members attribute`).
  - Separate child resources show their original Terraform address (for example: `azuredevops_group_membership.release_managers_membership_alice`).
- **Mixed inline + separate children**: When both sources appear for the same parent, the report shows a warning and renders both.

### Example (Azure Virtual Network with subnets)

```markdown
<details>
<summary>➕ azurerm_virtual_network <b><code>hub_vnet</code></b> — <code>🆔 vnet-hub</code> in <code>📁 rg-network</code> <code>🌍 eastus</code> | ➕ 3 subnets</summary>

| Attribute | Value |
| ----------- | ------- |
| name | `🆔 vnet-hub` |
| location | `🌍 eastus` |
| resource_group_name | `📁 rg-network` |
| address_space | `🌐 10.0.0.0/16` |

#### Subnets — `azurerm_virtual_network.hub_vnet`

| Change | Name | Address Prefixes | NSG | Delegation | Terraform Resource |
| -------- | ------ | ------------------ | ----- | ------------ | -------------------- |
| ➕ | `🆔 snet-app` | `🌐 10.0.1.0/24` | `🛡️ nsg-app` | - | `subnet` attribute |
| ➕ | `🆔 snet-data` | `🌐 10.0.2.0/24` | `🛡️ nsg-data` | - | `subnet` attribute |
| ➕ | `🆔 snet-firewall` | `🌐 10.0.3.0/24` | - | `Microsoft.Network/azureFirewalls` | `subnet` attribute |

</details>
```

When a subnet defines extra uncolumned attributes (such as `service_endpoints` or `private_endpoint_network_policies`), the table automatically includes an `Other` column to display them while keeping `Delegation` dedicated to delegations; when no subnet carries extra attributes, `Other` is omitted.

### Example (Network Security Group with rules)

```markdown
<details>
<summary>➕ azurerm_network_security_group <b><code>app_nsg</code></b> — <code>🆔 nsg-app-tier</code> in <code>📁 rg-network</code> <code>🌍 eastus</code> | ➕ 4 rules</summary>

| Attribute | Value |
| ----------- | ------- |
| name | `🆔 nsg-app-tier` |
| location | `🌍 eastus` |
| resource_group_name | `📁 rg-network` |

#### Security Rules — `azurerm_network_security_group.app_nsg`

| Change | Name | Priority | Direction | Access | Protocol | Source | Destination | Ports | Terraform Resource |
| -------- | ------ | ---------- | ----------- | -------- | ---------- | -------- | ------------- | ------- | -------------------- |
| ➕ | `🆔 allow-https-inbound` | `100` | `⬇️ Inbound` | `✅ Allow` | `🔗 TCP` | `✳️` | `✳️` | `🔌 443` | `security_rule` attribute |
| ➕ | `🆔 allow-http-inbound` | `110` | `⬇️ Inbound` | `✅ Allow` | `🔗 TCP` | `✳️` | `✳️` | `🔌 80` | `security_rule` attribute |
| ➕ | `🆔 allow-sql-outbound` | `200` | `⬆️ Outbound` | `✅ Allow` | `🔗 TCP` | `✳️` | `🌐 10.0.2.0/24` | `🔌 1433` | `security_rule` attribute |
| ➕ | `🆔 deny-all-inbound` | `4096` | `⬇️ Inbound` | `⛔ Deny` | `✳️` | `✳️` | `✳️` | `✳️` | `security_rule` attribute |

</details>
```

## Azure API Documentation Mapping

**Status:** ✅ Implemented  
**Related specification:** [docs/features/048-azure-api-doc-mapping/specification.md](features/048-azure-api-doc-mapping/specification.md)

When rendering `azapi_resource` resources, tfplan2md includes links to official Microsoft Learn REST API documentation. Instead of using heuristic URL guessing (which often produced broken links), the tool now uses curated mappings from authoritative Azure sources.

**Features:**
- **Reliable documentation links**: 92 Azure resource types across 37 services have verified documentation URLs
- **Clean degradation**: Unmapped resource types omit the link rather than showing a broken URL
- **Version-agnostic**: API version suffixes (e.g., `@2023-03-01`) are stripped during lookup; mappings work across all versions
- **Fast lookup**: O(1) dictionary lookup using `FrozenDictionary` for optimal performance
- **Embedded mappings**: JSON mappings are compiled into the application for offline use
- **Maintainable**: Discovery script (`scripts/update-azure-api-mappings.py`) automates mapping generation from official sources

**Example output:**

When a mapping exists:
```markdown
**Type:** `Microsoft.Automation/automationAccounts@2021-06-22`

📚 [View API Documentation](https://learn.microsoft.com/rest/api/automation/automation-accounts/)
```

When no mapping exists:
```markdown
**Type:** `Microsoft.UnknownService/unknownResource@2023-01-01`
```
*(No documentation link shown)*

**Supported Azure Services (37 total):**

The current mappings cover major Azure services including Compute, Storage, Networking, Key Vault, SQL, Cosmos DB, Container Instances, API Management, Automation, Analysis Services, Cognitive Services, and many more. See the full list in [AzureApiDocumentationMappings.json](../src/Oocx.TfPlan2Md/Providers/AzApi/Data/AzureApiDocumentationMappings.json).

**Updating mappings:**

Maintainers can refresh mappings by running the discovery script:
```bash
# Generate updated mappings from Microsoft Learn
python3 scripts/update-azure-api-mappings.py

# Validate URLs (slow, not recommended for routine use)
python3 scripts/update-azure-api-mappings.py --validate

# Custom output location
python3 scripts/update-azure-api-mappings.py --output custom-path.json
```

The script scrapes the Azure SDK Specs Inventory to discover all Azure resource types and their documentation URLs, ensuring mappings stay current with Microsoft's official documentation structure.

## Distribution

### Docker Image

tfplan2md is distributed as a multi-architecture Docker image optimized for CI/CD pipelines:

- **AMD64**: NativeAOT-compiled native binary in a minimal `scratch` image
- **ARM64**: Complete self-contained managed publish on pinned Alpine runtime dependencies
- **Security**: Non-root user (UID 1654); AMD64 has no shell or package manager because it uses `scratch`, while ARM64 uses pinned Alpine runtime dependencies (including `/bin/sh`)
- **Startup validation**: The Dockerfile's target-stage guard runs `tfplan2md --help`; PR Validation then loads the ARM64 image and checks help, stdin-to-mounted-output, and normalized Markdown parity against AMD64. Release Buildx runs the target-image startup guard separately.
- **Registry**: Docker Hub (`oocx/tfplan2md`)
- **Tagging**: Semantic versioning with multiple tags per release:
  - Full version: `1.2.3`
  - Minor version: `1.2` (updated with each patch)
  - Major version: `1` (updated with each minor/patch)
  - `latest` (always points to the most recent release)

#### Performance Characteristics

- **Container startup**: Both platform variants are checked with `--help` before the image build completes; AMD64 starts as native code without JIT, while ARM64 starts the self-contained managed application
- **Build time**: AMD64 NativeAOT and ARM64 managed cross-publish use separate build paths
- **Runtime behavior**: Both variants use the same entrypoint and produce the same report format

#### Technical Details

The AMD64 Docker variant uses NativeAOT (Ahead-of-Time) compilation with full
trimming to produce a self-contained native binary:

- **Runtime**: linux-musl-x64 in the AMD64 `scratch` image
- **Trimming**: TrimMode=full with aggressive size optimizations
- **Globalization**: Invariant globalization (no culture-specific assemblies)
- **Reflection**: All reflection patterns handled through explicit mapping (AotScriptObjectMapper)

The ARM64 variant instead copies the complete self-contained `linux-musl-arm64`
publish output into a pinned `dotnet/runtime-deps:11.0-alpine` image. This supplies
the musl runtime dependencies required by the managed apphost and includes Alpine
utilities such as `/bin/sh`. Templates, principal mapping, metadata extraction, and
embedded resources work identically on both variants.

### Usage Example

```bash
# From stdin (using latest)
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md

# Pin to specific version
docker run -i oocx/tfplan2md:1.2.3

# Pin to minor version (get patch updates automatically)
docker run -i oocx/tfplan2md:1.2

# From file (mounted volume)
docker run -v $(pwd):/data oocx/tfplan2md /data/plan.json --output /data/plan.md

# With principal mapping (mount file from host)
docker run -v $(pwd):/data oocx/tfplan2md \
  --principal-mapping /data/principals.json \
  /data/plan.json --output /data/plan.md

# With principal mapping (mount as read-only)
docker run \
  -v $(pwd)/plan.json:/data/plan.json:ro \
  -v $(pwd)/principals.json:/app/principals.json:ro \
  oocx/tfplan2md --principal-mapping /app/principals.json /data/plan.json
```

### Pre-built Binaries

**Status:** ✅ Implemented (Phase 1: Linux x64)

Starting with the next release, tfplan2md provides pre-built native binaries as GitHub Release assets alongside the Docker image. These self-contained executables enable usage in environments without container runtime support.

#### Current Platform Support

**Phase 1 (Available):**
- **linux-x64** - Standard Linux distributions with glibc (Ubuntu, Debian, Fedora, RHEL, CentOS, etc.)

**Phase 2 (Planned):**
- linux-arm64 - ARM-based cloud instances and servers
- darwin-arm64 - macOS Apple Silicon (M1/M2/M3) ✅ **Now Available**
- darwin-x64 - macOS Intel ✅ **Now Available**
- win-x64 - Windows 10/11/Server ✅ **Now Available**

**Phase 3 (Future):**
- linux-musl-x64 - Alpine Linux standalone
- linux-musl-arm64 - ARM Alpine

**Note:** Windows ARM64 builds are not currently provided due to lack of native ARM64 Windows runners in GitHub Actions. Windows ARM64 users can use the x64 binary (runs via emulation on Windows 11) or the Docker image.

#### Binary Characteristics

- **Self-contained**: No .NET runtime or external dependencies required
- **Native AOT compiled**: Fast startup, optimized performance
- **Single executable**: One file per platform, no installation needed
- **Compressed size**: 1.9 MB tar.gz archive (linux-x64)
- **Security**: SHA256 checksums provided for verification
- **Naming convention**: `tfplan2md_<version>_<os>_<arch>.tar.gz` (OpenTofu-style)

#### Download and Usage

```bash
# Download binary and checksum
VERSION="1.x.x"  # Replace with desired version
wget https://github.com/oocx/tfplan2md/releases/download/v${VERSION}/tfplan2md_${VERSION}_linux_x64.tar.gz
wget https://github.com/oocx/tfplan2md/releases/download/v${VERSION}/SHA256SUMS

# Verify integrity
sha256sum -c SHA256SUMS --ignore-missing

# Extract
tar -xzf tfplan2md_${VERSION}_linux_x64.tar.gz

# Run
./tfplan2md --help
terraform show -json plan.tfplan | ./tfplan2md > plan.md
```

#### Use Cases

Pre-built binaries are ideal for:

- **Closed/air-gapped systems**: Organizations that cannot pull images from public Docker registries
- **Non-containerized environments**: Systems without Docker or container runtime installed
- **Local development**: Quick testing without Docker overhead
- **CI/CD without containers**: Build agents or legacy systems without container support
- **Simplified deployment**: Direct binary execution without container orchestration

For containerized environments, the multi-architecture Docker image remains the
recommended distribution method. AMD64 uses the smallest scratch-based package;
ARM64 uses pinned Alpine runtime dependencies while preserving the same CLI behavior.

### Homebrew Installation

**Status:** ✅ Implemented (Feature 091)

tfplan2md is available via Homebrew for macOS and Linux users, providing a convenient package manager experience with automatic updates.

#### Installation

```bash
# Add the tfplan2md tap
brew tap oocx/tfplan2md

# Install tfplan2md
brew install tfplan2md

# Verify installation
tfplan2md --version
```

#### Supported Platforms

- **macOS x64** - Intel-based Macs (macOS 10.15+)
- **macOS ARM64** - Apple Silicon Macs (M1/M2/M3, macOS 11+)
- **Linux x64** - Linux distributions with Homebrew (including WSL)

#### Features

- **Automatic updates**: Get notified of new versions with `brew outdated`
- **Simple upgrades**: Update to the latest version with `brew upgrade tfplan2md`
- **No manual downloads**: Homebrew handles binary download, verification, and PATH configuration
- **Platform detection**: Formula automatically selects the correct binary for your platform
- **Security**: SHA256 checksum verification for all downloads

#### How It Works

The Homebrew formula downloads pre-built native binaries from GitHub Releases (the same binaries available for direct download). The formula:
- Detects your platform (macOS Intel, macOS ARM64, or Linux x64)
- Downloads the appropriate archive from GitHub Releases
- Verifies the SHA256 checksum
- Installs the binary to Homebrew's bin directory
- Adds the binary to your PATH automatically

The formula is automatically updated when new stable releases are published.

#### Use Cases

Homebrew installation is ideal for:
- **macOS users**: Standard installation method on macOS
- **Development environments**: Local testing without Docker
- **WSL users**: Linux package management on Windows
- **Version management**: Easy upgrades and rollbacks via Homebrew
- **Team standardization**: Consistent installation across development teams

For CI/CD pipelines, the Docker image remains the recommended distribution method due to its containerized isolation.

### Releases

Docker images and pre-built binaries are automatically built and pushed when a new version tag is created. See [spec.md](spec.md) for details on the CI/CD process and versioning strategy.

## Resource-Specific Templates

Complex Terraform resources like firewall rule collections can have misleading diffs when using simple attribute-based comparison. When items shift indices in arrays, the default diff shows changes to every attribute after the insertion point.

Resource-specific templates solve this by:
- Comparing collection items semantically by key (e.g., rule name)
- Showing which items were added, removed, modified, or unchanged
- Providing clear, table-based output for complex nested structures

When rendering the full report, the default renderer applies resource-specific templates automatically for any resources that have a matching template; if none exists, the global default template is used. Every resource-specific template composes onto `DefaultResourceRenderer` (`ADR-013`), so any non-sensitive plan attributes not consumed by a specialized section—such as unconsumed top-level fields, updated collection headers, uncolumned child/rule properties, tags, static analysis findings, and `Large values`—are still rendered cleanly alongside the template.

### Supported Resources

| Provider | Resource Type | Template |
|----------|--------------|----------|
| azapi | `azapi_resource` | Flattened body representation with dot notation; dedicated Output Values section |
| azapi | `azapi_update_resource` | Intelligent attribute grouping and array rendering for partial updates; dedicated Output Values section |
| azurerm | `azurerm_firewall_application_rule_collection` | Application firewall rule diffing with FQDN targets |
| azurerm | `azurerm_firewall_network_rule_collection` | Network firewall rule diffing with IP/port targets |
| azurerm | `azurerm_firewall_policy_rule_collection_group` | One section per rule collection with merged source/destination columns (Feature 158) |
| azurerm | `azurerm_network_security_group` | Security rule diffing with `diff_array` and full address/port lists |
| azurerm | `azurerm_role_assignment` | Role assignment summary, scope/principal formatting, and ABAC condition table |
| azuredevops | `azuredevops_build_definition` | Pipeline configuration tables with secret variable protection |
| azuredevops | `azuredevops_variable_group` | Variable changes with secret value protection |

#### azapi_resource

The `azapi_resource` resource type from the AzAPI Terraform provider manages Azure resources via the Azure Resource Manager REST API. Most configuration resides in a JSON `body` attribute, making changes difficult to review without parsing dense JSON. The custom template transforms this JSON into scannable markdown tables using dot notation for property paths.

**Key Features:**
- **Flattened body representation**: JSON properties displayed in tables with dot notation (e.g., `properties.sku.name`)
- **Complete top-level attribute coverage**: Unconsumed top-level attributes (such as `response_export_values`, `schema_validation_enabled`) and changed top-level `tags`, `location`, or `parent_id` attributes render via the fallback attribute table and `Large values` section alongside `Body`
- **Before/after comparison**: Update and replace operations (when both before and after bodies are present) show changed properties with before/after values; `--show-unchanged-values` includes unchanged properties in `Body` and `Output Values`
- **Smart array filtering**: For update operations, only changed array items are displayed in nested array structures (e.g., if `allOf[4]` changes, only that item is shown, not all items in the `allOf` array)
- **Auto-generated documentation links**: Best-effort links to Azure REST API documentation on Microsoft Learn
- **Per-property sensitive masking**: Respects Terraform's sensitivity markers at the property level (not just entire body)
- **Large value handling**: Properties over 200 characters moved to collapsible sections
- **All operations supported**: Create, update, delete, and replace actions handled appropriately
- **Output Values section**: The Azure API response (`output` attribute) is rendered in a dedicated section below body attributes, clearly distinguishing inputs (body) from outputs (API response)

**Example output for create operation:**

```markdown
**Type:** `Microsoft.Automation/automationAccounts@2021-06-22`

📚 [View API Documentation](https://learn.microsoft.com/rest/api/automation/automation-accounts/)

| Attribute | Value |
|-----------|-------|
| name | `completeAccount` |
| parent_id | Resource Group `rg-complete-azapi` |
| location | 🌍 `westeurope` |

**Tags:**
 `environment: production` `cost-center: engineering`

#### Body — `azapi_resource.automation`

| Property | Value |
|----------|-------|
| properties.sku.name | `Basic` |
| properties.disableLocalAuth | ✅ `true` |
| properties.publicNetworkAccess | ✅ `true` |
```

**Example output for update operation:**

```markdown
**Type:** `Microsoft.Automation/automationAccounts@2021-06-22`

📚 [View API Documentation](https://learn.microsoft.com/rest/api/automation/automation-accounts/)

| Attribute | Value |
|-----------|-------|
| name | `updateAccount` |
| parent_id | Resource Group `rg-update-azapi` |
| location | 🌍 `westeurope` |

#### Body Changes — `azapi_resource.automation`

| Property | Before | After |
|----------|--------|-------|
| properties.sku.name | `Basic` | `Standard` |
| properties.disableLocalAuth | ❌ `false` | ✅ `true` |
```

**Documentation Links:**

Documentation links are generated from curated mappings of Azure resource types to their official Microsoft Learn REST API documentation URLs. The mappings currently cover 92 Azure resource types across 37 services including Compute, Storage, Networking, Key Vault, SQL, Cosmos DB, and more.

When a mapping exists, the resource displays a reliable documentation link. When no mapping exists for a resource type, the link is omitted rather than showing a potentially broken URL. This ensures users only see links that work correctly. See [Azure API Documentation Mapping](#azure-api-documentation-mapping) for more details.

**Sensitive Value Handling:**

The template respects Terraform's per-property sensitivity markers. If Terraform marks specific properties as sensitive (e.g., `properties.administratorLoginPassword`), only those properties are masked unless the `--show-sensitive` flag is used. This provides better visibility than masking the entire body.

**Large Properties:**

Properties with values exceeding 200 characters are automatically moved to a collapsible "Large body properties" section below the main table. This keeps the main view scannable while preserving access to detailed configuration values.

**Output Values:**

For `azapi_resource` and `azapi_update_resource`, the `output` attribute (the Azure REST API response) is rendered in a dedicated **Output Values** section below the body attributes. This clearly distinguishes the values a user configures (body/inputs) from the values the Azure API returns (outputs such as computed URLs, provisioning state, and generated identifiers).

- When the output is unknown at plan time (e.g. during a create), a notice is shown: *Output values are not known until after apply.*
- When output values are present, they are rendered as a grouped table (using the same attribute grouping as body attributes) with sub-section headings of the form `` ###### `prefix` `` when grouping fires.
- Sensitivity masking, large-value handling, and all change actions (create, update, delete, replace) are fully supported.
- The Output Values section is omitted entirely when `output` is absent in both before and after states.

**Example: Create action (output unknown at plan time)**

```markdown
#### Output Values

*Output values are not known until after apply.*
```

**Example: Update action (output has before and after values)**

```markdown
#### Output Values

| Property | Before | After |
|----------|--------|-------|
| state | `Ok` | `Updating` |
| automationHybridServiceUrl | `https://eus-jobruntimedata.azure-automation.net` | `https://eus-jobruntimedata.azure-automation.net` |
```

**Example: Update action with attribute grouping**

```markdown
#### Output Values

| Property | Before | After |
|----------|--------|-------|
| state | `Ok` | `Updating` |

###### `sku` — `azapi_resource.automation`

| Property | Before | After |
|----------|--------|-------|
| name | `Basic` | `Standard` |
```

#### azapi_update_resource

The `azapi_update_resource` resource type from the AzAPI Terraform provider manages partial updates to existing Azure resources via the Azure Resource Manager REST API. Like `azapi_resource`, most configuration resides in a JSON `body` attribute. The custom template applies the same intelligent attribute grouping and array rendering from Feature 034 to make partial updates easy to review.

**Key Features:**
- **Intelligent attribute grouping**: Body attributes with common prefixes (≥3 attributes required) are automatically grouped for improved readability
- **Improved array rendering**: Array-indexed attributes are rendered with clean structure using the hybrid rendering strategy
- **Nested object grouping**: Attributes in nested objects are grouped appropriately (e.g., `cors.allowedOrigins[0]`, `cors.supportCredentials`)
- **Clean property names**: Grouped attributes show clean property names without repetitive prefixes
- **Azure API documentation links**: Automatic links to Microsoft Learn REST API documentation based on the resource type
- **Consistent with azapi_resource**: Update resources render with the same grouping behavior as create resources
- **All operations supported**: Update and delete actions handled appropriately
- **Output Values section**: The Azure API response (`output` attribute) is rendered in a dedicated section below body attributes (see [azapi_resource Output Values](#azapi_resource) for full details)

**Example output for update operation with grouping:**

```markdown
**Type:** `Microsoft.Web/sites@2022-03-01`

📚 [View API Documentation](https://learn.microsoft.com/rest/api/appservice/web-apps/)

| Attribute | Value |
|-----------|-------|
| resource_id | `/subscriptions/.../Microsoft.Web/sites/myapp` |

###### Body Changes - `siteConfig` — `azapi_update_resource.web_app`

| Property | Before | After |
|----------|--------|-------|
| netFrameworkVersion | `v4.8` | `v6.0` |
| alwaysOn | ❌ `false` | ✅ `true` |

###### `connectionStrings` Array (new) — `azapi_update_resource.web_app`

**Item [0]**

| Property | Value |
|----------|-------|
| name | `Database` |
| connectionString | `Server=tcp:...` |
| type | `SQLAzure` |

**Item [1]**

| Property | Value |
|----------|-------|
| name | `Redis` |
| connectionString | `myredis...` |
| type | `RedisCache` |
```

**Grouping Behavior:**

The template uses the same grouping logic as `azapi_resource`:
- Attributes with ≥3 common prefix components are automatically grouped
- Array-indexed attributes are rendered with improved structure (matrix tables for ≤8 properties/item, per-item tables for >8)
- Nested object attributes are grouped appropriately
- Long, repetitive property paths are collapsed into logical groups

**Documentation Links:**

Documentation links are generated using the same curated mappings as `azapi_resource`, covering 92 Azure resource types across 37 services. When a mapping exists, the resource displays a reliable documentation link. When no mapping exists, the link is omitted.

#### Firewall Rule Collections

Azure Firewall supports both network rules (IP/port-based filtering) and application rules (FQDN-based filtering). tfplan2md provides specialized templates for both resource types.

##### Network Rule Collections

For `azurerm_firewall_network_rule_collection`, network rules are rendered in a single table showing IP-based filtering rules. Each rule displays: Name, Protocols, Source Addresses, Destination Addresses, Destination Ports, and Description.

- **Added rules**: Shown with ➕ icon and the new values.
- **Removed rules**: Shown with ❌ icon and the old values.
- **Modified rules**: Shown with 🔄 icon. Changed attributes display both before and after values in the same cell, prefixed with `-` and `+` respectively, separated by `<br>` for visual clarity. Unchanged attributes show the single value without any prefix.
- **Unchanged rules**: Hidden on update and replace. With `--show-unchanged-values` they are shown with ⏺️. When no rule is left to show, the "Rule Changes" heading and table are omitted.

Example of a modified network rule with changed source addresses:
```markdown
| 🔄 | allow-http | TCP | - 10.0.1.0/24<br>+ 10.0.1.0/24, 10.0.3.0/24 | * | 80 | - Allow HTTP traffic<br>+ Allow HTTP traffic from web and API tiers |
```

##### Application Rule Collections

For `azurerm_firewall_application_rule_collection`, application rules are rendered in a single table showing FQDN-based filtering rules. Each rule displays: Name, Protocols (HTTP/HTTPS/MSSQL with ports), Source Addresses, Target FQDNs, and Description.

Application rules use protocol+port format (e.g., `Https:443`, `Http:80,8080`) instead of separate protocol and port columns. Long FQDN lists (>5 items) are truncated to the first 3 items with "... +N more" to maintain table readability.

- **Change indicators**: Same as network rules (➕, 🔄, ❌, and ⏺️ only with `--show-unchanged-values`)
- **Optional properties**: Source IP Groups and FQDN Tags are shown when present
- **Inline diffs**: Modified properties show before/after values with `-` and `+` prefixes

Example of a modified application rule with changed FQDNs:
```markdown
| 🔄 | allow-microsoft | Https:443 | 10.0.1.0/24 | - *.microsoft.com<br>+ *.microsoft.com, *.azure.com | Microsoft services |
```

Both templates make it easy to inspect per-rule changes without index-shift noise from array diffs, clearly showing which rules were added, modified, or removed.

#### Network Security Groups

For `azurerm_network_security_group`, security rules are rendered in a single table with columns for Name, Priority, Direction, Access, Protocol, Source Addresses, Source Ports, Destination Addresses, Destination Ports, and Description. Rules are matched by name, categorized (➕, 🔄, ❌, ⏺️), and sorted by ascending priority. Resource-level attributes (`name`, `location`, `resource_group_name`, `tags`, and extra attributes) remain visible, full address and port lists (`source_address_prefixes`, `destination_address_prefixes`, `source_port_ranges`, `destination_port_ranges`) render every item with `🌐`/`✳️`/`🔌` icons without item-count truncation, and uncolumned rule attributes (such as `source_application_security_group_ids`) are appended to the Description cell.

- **Added rules**: ➕ with the new values.
- **Removed rules**: ❌ with the old values.
- **Modified rules**: 🔄 with before/after values in the same cell using `-` and `+` prefixes separated by `<br>`.
- **Unchanged rules**: Hidden on update and replace by default (`⏺️` only with `--show-unchanged-values`). When all security rules of an updated or replaced NSG are unchanged, `#### Security Rules` renders `_N security rule(s) unchanged._`.

Example of a modified NSG rule with a port change and description update:

```markdown
| 🔄 | allow-http | 110 | Inbound | Allow | Tcp | - *<br>+ 10.0.1.0/24, 10.0.2.0/24 | * | * | - 80<br>+ 8080 | - Allow HTTP<br>+ Allow alternate HTTP |
```

#### Azure DevOps Build Definitions

For `azuredevops_build_definition`, pipeline configuration is displayed as structured tables for variables, triggers, repository settings, schedules, and jobs. This solves the common problem where Terraform marks all build definition nested blocks as sensitive, making it impossible to review pipeline configuration changes.

**Features:**
- **Variables table**: Shows all pipeline variables with Name, Value, Secret, and Allow Override columns
- **Secret protection**: Secret variables (`is_secret: true`) display as `(sensitive / hidden)` while showing all metadata (name, secret flag, allow override). Cells marked sensitive per element show `(sensitive)` (see [Sensitive Values](#sensitive-values))
- **Semantic diffing**: Variables matched by name across before/after states, showing Added (➕), Modified (🔄), Removed (❌), or Unchanged (⏺️). Several variables with the same name are paired one by one: equal ones first, then those with the same case, then the rest
- **Summary by variable name**: On update, the `<summary>` line names changed variables the same way (``❌ variable <code>foo</code>``), also when Terraform marks the whole `variable` list sensitive, which turns off the generic name matching. Before [#716](https://github.com/oocx/tfplan2md/issues/716), removing a variable from the middle of the list showed index-shifted `variable[n]` paths. Variable groups do the same, with `secret_variable` entries for secret variables. Each variable list is handled on its own: entries of other name-matched lists on the same resource (`jobs`, `key_vault`) and of a variable list that is not sensitive keep their generic form
- **Trigger tables**: CI triggers, pull request triggers, and schedules displayed as separate tables when present
- **Repository table**: Source repository configuration showing type, repo ID, branch, YAML path, and build status reporting
- **Jobs table**: Job definitions displayed when present (name, condition, timeout)
- **Conditional rendering**: Tables only appear when the corresponding blocks contain data—no empty tables shown

**Table columns (Variables):**
- **Change**: Icon indicating the type of change (update operations only)
- **Name**: Variable name (formatted as inline code with 🆔 icon)
- **Value**: Variable value or `(sensitive / hidden)` for secret variables
- **Secret**: Boolean flag indicating if the variable is a secret (`✅ true` / `❌ false`)
- **Allow Override**: Boolean flag indicating if the variable can be overridden at queue time (`✅ true` / `❌ false`)

**Example output for create operation:**

```markdown
**Build Definition:** `example-pipeline`

**Path:** `\\Pipelines`

**Agent Pool:** `Default`

#### Variables — `azuredevops_build_definition.example`

| Name | Value | Secret | Allow Override |
| ---- | ----- | ------ | -------------- |
| `🆔 BUILD_CONFIGURATION` | `Release` | `❌ false` | `✅ true` |
| `🆔 API_KEY` | `(sensitive / hidden)` | `✅ true` | `❌ false` |
```

**Example output for update operation:**

```markdown
**Build Definition:** `example-pipeline`

**Path:** `\\Pipelines`

#### Variables — `azuredevops_build_definition.example`

| Change | Name | Value | Secret | Allow Override |
| ------ | ---- | ----- | ------ | -------------- |
| ➕ | `🆔 NEW_VAR` | `new-value` | `❌ false` | `❌ false` |
| 🔄 | `🆔 BUILD_CONFIG` | `- debug`<br>`+ release` | `❌ false` | `- true`<br>`+ false` |
| ❌ | `🆔 OLD_VAR` | `old-value` | `❌ false` | `❌ false` |

#### CI Triggers — `azuredevops_build_definition.example`

| Use YAML | Override Branch Filters |
| -------- | ----------------------- |
| `✅ true` | `main` |

#### Repository

| Type | Repo ID | Branch | YAML Path | Report Status | Service Connection |
| ---- | ------- | ------ | --------- | ------------- | ------------------ |
| `TfsGit` | `🗃️ 87654321-...` | `⎇ refs/heads/main` | `pipelines/ci.yml` | `✅ true` | - |
```

Note how the `API_KEY` variable shows its metadata (name, secret flag, allow_override) but displays `(sensitive / hidden)` instead of the actual secret value. Modified attributes show before/after values with `-` and `+` prefixes; unchanged attributes show a single value without prefix.

This template makes it possible to review build definition changes in CI/CD pipelines without exposing secret values, while providing full visibility into pipeline variables, triggers, and repository configuration.

#### Azure DevOps Variable Groups

For `azuredevops_variable_group`, variables from both the `variable` and `secret_variable` arrays are displayed in a unified table showing all metadata. This solves the common problem where Terraform marks all variable group content as sensitive, making it impossible to review changes.

**Features:**
- **Unified display**: Shows all variables (regular and secret) in a single table
- **Secret protection**: Values of secret variables (`secret_variable`, or `is_secret: true`) display as `(sensitive / hidden)` while showing all metadata (name, enabled, content_type, expires); `secret_value` is never shown. Cells marked sensitive per element show `(sensitive)` (see [Sensitive Values](#sensitive-values))
- **Semantic diffing**: Variables matched by name across before/after states, showing Added (➕), Modified (🔄), Removed (❌), or Unchanged (⏺️). Several variables with the same name are paired one by one: equal ones first, then those with the same case, then the rest
- **Large value handling**: Connection strings and multi-line values moved to collapsible section
- **Key Vault integration**: Displays Key Vault connection metadata in separate table when present

**Table columns:**
- **Change**: Icon indicating the type of change (update operations only)
- **Name**: Variable name (formatted as inline code)
- **Value**: Variable value or `(sensitive / hidden)` for secrets
- **Enabled**: Whether the variable is enabled (true/false/-)
- **Content Type**: Content type metadata if specified
- **Expires**: Expiration date if specified

**Example output for update operation:**

```markdown
**Variable Group:** `example-variables`

**Description:** `Variable group for example pipeline`

#### Variables — `azuredevops_variable_group.example`

| Change | Name | Value | Enabled | Content Type | Expires |
| ------ | ---- | ----- | ------- | ------------ | ------- |
| ➕ | `ENV` | `Production` | - | - | - |
| 🔄 | `APP_VERSION` | - `1.0.0`<br>+ `2.0.0` | `false` | - | - |
| 🔄 | `SECRET_KEY` | `(sensitive / hidden)` | - `true`<br>+ `false` | - | - |
| ❌ | `ENVIRONMENT` | `development` | `false` | - | - |
```

Note how the `SECRET_KEY` variable shows its metadata (name, enabled status) but displays `(sensitive / hidden)` instead of the actual secret value. Modified attributes show before/after values with `-` and `+` prefixes; unchanged attributes show a single value without prefix.

**Key Vault integration example:**

When a variable group is linked to Azure Key Vault, the connection metadata is displayed:

```markdown
#### Key Vault Integration

| Name | Service Endpoint ID | Search Depth |
| ---- | ------------------- | ------------ |
| `my-keyvault` | `a1b2c3d4-e5f6-7890-abcd-ef1234567890` | `1` |
```

This template makes it possible to review variable group changes in CI/CD pipelines without exposing secret values.

See [resource-specific-templates.md](features/resource-specific-templates.md) for full specification.

## Markdown Rendering Quality

tfplan2md ensures high-quality markdown output that renders correctly in all markdown viewers:

- **Heading spacing**: All headings are automatically preceded by a blank line, preventing content from running into headings
- **Table formatting**: Blank lines before table rows are collapsed to prevent table breakage
- **Consistent structure**: Proper document hierarchy with module sections (H3) and resource entries (H4)

These improvements are applied automatically during rendering and require no configuration.

## Template Rendering Simplification

**Status:** ✅ Implemented

Rendering was simplified progressively across multiple features, culminating in the full removal of Scriban (Feature 113). All rendering logic is now implemented in pure C# with static typing and compile-time safety.

**Key Changes:**

- **Direct rendering**: Renderers generate output directly in a single pass. The old render-then-replace mechanism with HTML anchor comments has been eliminated.
- **Logic in C#**: Value transformation and formatting logic is implemented in C# (model properties and helper methods). Rendering classes focus on layout and structure.
- **Clear patterns**: Formatting features are added in a single C# renderer class rather than scattered across template files.

**Benefits:**

- **Faster development**: New formatting features can be added in a single file
- **Compile-time safety**: All rendering logic is statically typed and validated by the compiler
- **Better testing**: Rendering errors are detectable at compile time rather than runtime
- **AI-friendly**: Simpler architecture enables AI agents to implement features without trial-and-error

**Metrics Achieved:**
- Zero `.sbn` template files (all rendering in C#)
- Zero third-party NuGet runtime dependencies for rendering
- Single-file changes for formatting features

See [docs/features/026-template-rendering-simplification/](features/026-template-rendering-simplification/) and [docs/features/113-remove-scriban/](features/113-remove-scriban/) for technical details.

## Provider Code Separation

**Status:** ✅ Implemented

The codebase is now organized with clear separation between Terraform provider-specific code (azapi, azurerm, azuredevops) and output platform-specific code (GitHub vs Azure DevOps rendering). This architectural improvement benefits developers working on tfplan2md without affecting end users.

**Key Changes:**

- **Provider modules**: All provider-specific code (templates, helpers, view models) is now isolated in dedicated `Providers/` folders with matching namespaces
- **Explicit registration**: Each provider implements the narrow `IProvider` contract and any optional capability interfaces it needs, then registers explicitly via `ProviderRegistry` (no reflection, maintains AOT compatibility)
- **Render target abstraction**: Platform-specific rendering logic (GitHub vs Azure DevOps) moved to `RenderTargets/` with `IDiffFormatter` interface
- **CLI update**: The `--render-target` flag replaces `--large-value-format` for clearer intent

**Folder Structure:**

```
src/Oocx.TfPlan2Md/
├── Providers/
│   ├── AzApi/           # AzApi provider (azapi_resource, azapi_update_resource)
│   ├── AzureRM/         # AzureRM provider (azurerm_*)
│   └── AzureDevOps/     # AzureDevOps provider (azuredevops_*)
├── RenderTargets/
│   ├── GitHub/          # GitHub PR rendering
│   └── AzureDevOps/     # Azure DevOps PR rendering
└── Platforms/
    └── Azure/           # Shared Azure utilities (principal mapping, role names)
```

**Benefits for Contributors:**

- **Easy navigation**: All code for a specific provider is in one place
- **Clear boundaries**: The base `IProvider` contract handles factory registration, while optional capability interfaces cover value formatters, icons, parent-child relationships, post-merge callbacks, attribute filters, and custom resource renderers
- **Maintainability**: Adding support for new providers follows a clear pattern
- **Discoverability**: Folder structure makes it obvious which providers are supported

**CLI Changes:**

The `--render-target` flag now explicitly controls platform-specific rendering:

```bash
# For GitHub PR comments (simple diff format)
tfplan2md plan.json --render-target github

# For Azure DevOps PR comments (inline diff format)
tfplan2md plan.json --render-target azuredevops
```

**Migration note:** The deprecated `--large-value-format` flag now throws a helpful error directing users to `--render-target`.

See [docs/features/047-provider-code-separation/](features/047-provider-code-separation/) for technical details and the [Provider Development Guide](../src/Oocx.TfPlan2Md/Providers/README.md) for adding new providers.

## Static Code Analysis Integration

**Status:** ✅ Implemented

Integrate security and quality findings from static analysis tools (Checkov, Trivy, TFLint, Semgrep) directly into Terraform plan reports. Findings are displayed inline with affected resources, creating a unified view for PR reviews.

### Features

- **SARIF 2.1.0 format support**: Accept code analysis results in standard SARIF format
- **Multiple file support**: Load findings from multiple SARIF files with bare filenames (`scan.sarif`), bare globs (`*.sarif`), relative paths, or directory patterns (resolved against the current working directory when no directory segment is present, preserving case-distinct filenames on case-sensitive filesystems)
- **Resource mapping**: Findings are automatically mapped to Terraform resources and attributes (preferring live instances over `create_before_destroy` deposed predecessors when both share an address)
- **Severity levels**: Critical, High, Medium, Low, and Informational with visual indicators; resolves `driver.rules[].defaultConfiguration.level` (via `ruleIndex` or `ruleId`) when `result.level` is omitted for `fail` results (or omitted `result.kind`), defaults non-`fail` kinds without an explicit level to `none` (Informational) per SARIF 2.1.0 §3.27.10, and honors explicit `result.level` overrides
- **Tool identification**: Each finding displays the source tool name (Checkov, Trivy, tflint, Semgrep, etc.) in a dedicated column
- **Remediation links**: Clickable links to fix guides and best practices
- **Summary metrics**: Count of findings by severity and list of tools used
- **Unmatched findings**: Findings that can't be mapped to resources appear in a separate section
- **Severity filtering**: Display only findings at or above specified severity level
- **CI/CD integration**: Exit with error code when critical/high findings are detected
- **Provider support**: Works with specialized templates (Azure AD, API Management, etc.)
- **Error handling**: Missing explicit files, glob patterns under nonexistent directories, malformed JSON, and structurally invalid SARIF documents (missing `runs` array or malformed run/driver objects) produce warnings and fail `--fail-on-static-code-analysis-errors` with exit code `10`; valid empty scans (`runs: []`) and zero-match globs inside existing directories succeed with exit `0`

### Usage

```bash
# Basic usage
tfplan2md plan.json --code-analysis-results checkov-results.sarif

# Multiple files with wildcards
tfplan2md plan.json \
  --code-analysis-results "*.sarif" \
  --code-analysis-results "security/*.sarif"

# Filter by severity
tfplan2md plan.json \
  --code-analysis-results "*.sarif" \
  --code-analysis-minimum-level high

# Fail on critical/high findings (for CI/CD)
tfplan2md plan.json \
  --code-analysis-results "*.sarif" \
  --fail-on-static-code-analysis-errors high
```

### CLI Flags

| Flag | Description |
|------|-------------|
| `--code-analysis-results <pattern>` | SARIF file pattern (can be specified multiple times) |
| `--code-analysis-minimum-level <level>` | Minimum severity to display (critical, high, medium, low, informational) |
| `--fail-on-static-code-analysis-errors <level>` | Exit with code 10 when findings at or above this level exist |

### Report Output

**Code Analysis Summary** (at top of report):
```markdown
## Code Analysis Summary

**Status:** ⚠️ 5 critical findings require attention

| Severity | Count |
|----------|-------|
| 🚨 Critical | 5 |
| ⚠️ High | 12 |
| ⚠️ Medium | 23 |
| ℹ️ Low | 8 |
| ℹ️ Informational | 15 |

**Tools Used:** Checkov, Trivy, TFLint
```

**Per-Resource Findings**:
```markdown
### aws_security_group.allow_tls (update)

**Security & Quality:** 🚨 2 critical, ⚠️ 1 high

| Severity | Tool | Attribute | Finding | Remediation |
|----------|------|-----------|---------|-------------|
| 🚨 Critical | Checkov | ingress.0.cidr_blocks | Public ingress rule detected | [Fix Guide](link) |
| ℹ️ Low | tflint | description | Missing security group description | [Best Practices](link) |
```

**Unmatched Findings** (at end of report):
```markdown
## Other Findings

### Module: network-module
| Severity | Tool | Finding | Remediation |
|----------|------|---------|-------------|
| ⚠️ High | Trivy | Module uses deprecated provider version | [Upgrade Guide](link) |
```

### Tool Compatibility

Tested with current versions of:
- Checkov (IaC security scanner)
- Trivy (vulnerability scanner)
- TFLint (linting)
- Semgrep (pattern-based analysis)

Any tool that outputs SARIF 2.1.0 format is supported.

### Example

See [examples/code-analysis/](../examples/code-analysis/) for a complete example with sample SARIF file and generated report.

See [docs/features/056-static-analysis-integration/](features/056-static-analysis-integration/) for specification, architecture, and implementation details.

## Tool Column in Findings Tables

**Status:** ✅ Implemented

Findings tables now include a "Tool" column that displays the name of the security or quality tool that generated each finding. This enhancement improves clarity when reviewing findings from multiple analysis tools in a single report.

### Overview

When using multiple static analysis tools (Checkov, Trivy, tflint, Semgrep, etc.), it's essential to know which tool produced each finding to assess its relevance and credibility. The Tool column makes this information immediately visible in all findings tables.

### Column Structure

**Security & Quality Findings Table** (per-resource):
- Column order: `Severity | Tool | Attribute | Finding | Remediation`
- The Tool column appears between Severity and Attribute columns

**Other Findings Tables** (module-level and unmatched):
- Column order: `Severity | Tool | Finding | Remediation`
- The Tool column appears between Severity and Finding columns

### Tool Name Display

- **Tool names**: Displayed exactly as provided in SARIF files (e.g., "Checkov", "Trivy", "tflint", "Semgrep")
- **Missing tool names**: Displayed as "-" when tool information is not available in the SARIF file
- **Name only**: Only the tool name is shown (not version), keeping tables compact and readable

### Example

```markdown
#### 🔒 Security & Quality Findings

| Severity | Tool | Attribute | Finding | Remediation |
| -------- | ---- | --------- | ------- | ----------- |
| ⚠️ High | Checkov | - | Ensure storage account uses secure transfer<br/>Rule: `CKV_AZURE_3` | [Details](link) |
| ⚠️ Medium | Trivy | `public_network_access_enabled` | Key Vault should have public network access disabled<br/>Rule: `AVD-AZU-0013` | - |
| ℹ️ Low | tflint | - | Virtual Network should have custom DNS servers configured<br/>Rule: `AVD-AZU-0047` | - |
```

### Benefits

- **Multi-tool clarity**: Immediately identify which scanner found each issue
- **Tool credibility**: Assess findings based on the tool's focus area (e.g., Checkov for cloud security, tflint for Terraform-specific checks)
- **Better triage**: Prioritize findings based on tool specialization and your trust in each tool
- **Professional appearance**: Follows common security report patterns

See [docs/features/059-tool-column-findings-tables/](features/059-tool-column-findings-tables/) for architecture and implementation details.

## Resource Details Display Mode Control

**Status:** ✅ Implemented

The `--details` CLI option gives you control over whether resource details blocks are initially expanded or collapsed in the generated markdown report. This feature is particularly useful for large plans or when focusing attention on resources with code analysis findings.

### Features

- **Three display modes**: Choose how resource details blocks are initially rendered
  - `auto` (default): Automatically expand resources with code analysis findings, collapse others
  - `open`: Expand all resource details blocks
  - `closed`: Collapse all resource details blocks
- **Smart auto mode**: Integrates with Static Code Analysis Integration (Feature 056) to automatically expand resources that need attention
- **Merged child handling**: In auto mode, parent resources are expanded if any merged child resource has code analysis findings
- **Manual override**: Users can always manually expand/collapse details blocks by clicking the summary line
- **Consistent debug behavior**: Debug information blocks (enabled with `--debug`) remain collapsed regardless of `--details` setting
- **Backward compatible**: Default behavior is `auto`, which preserves current behavior

### Usage

```bash
# Collapse all resources by default (clean, scannable view)
tfplan2md --details closed plan.json

# Expand all resources by default
tfplan2md --details open plan.json

# Auto mode: expand only resources with code analysis findings (default)
tfplan2md --details auto \
  --code-analysis-results checkov-results.sarif \
  plan.json

# Auto mode is the default when --details is not specified
tfplan2md --code-analysis-results checkov-results.sarif plan.json
```

### CLI Flag

| Flag | Description |
|------|-------------|
| `--details <auto\|open\|closed>` | Control resource details display: `auto` (expand resources with findings, default), `open` (expand all), `closed` (collapse all) |

### Display Modes

#### Auto Mode (Default)

Automatically expand resources that have code analysis findings attached, collapse others. This mode helps focus attention on security and quality issues while keeping the report clean and scannable.

**Behavior:**
- Resources **with** code analysis findings: Rendered as `<details open>` (expanded)
- Resources **without** findings: Rendered as `<details>` (collapsed)
- Parent resources with merged children: Expanded if any child has findings
- Debug block: Always collapsed (not affected by this setting)

**Use cases:**
- Security-focused reviews where you want to immediately see resources with findings
- Large plans where most resources are clean and only a few need attention
- Default behavior that works well for most scenarios

**Example output:**
```html
<!-- Resource with findings: expanded -->
<details open>
<summary>🔄 azurerm_storage_account <b><code>data</code></b> — <code>stdata</code></summary>
<br>

**Security & Quality:** 🚨 1 critical, ⚠️ 2 high

| Severity | Tool | Attribute | Finding | Remediation |
|----------|------|-----------|---------|-------------|
| 🚨 Critical | Checkov | ... | ... | ... |
</details>

<!-- Resource without findings: collapsed -->
<details>
<summary>➕ azurerm_virtual_network <b><code>hub</code></b> — <code>vnet-hub</code></summary>
<br>
{content}
</details>
```

#### Open Mode

Expand all resource details blocks by default. All resources are immediately visible without requiring manual expansion.

**Behavior:**
- All resources: Rendered as `<details open>` (expanded)
- Debug block: Always collapsed (exception)

**Use cases:**
- Small plans where reviewing all details is manageable
- Detailed reviews where you want to see everything
- Teams that prefer maximum visibility by default

#### Closed Mode

Collapse all resource details blocks by default. Provides a clean, scannable overview where you can selectively expand resources of interest.

**Behavior:**
- All resources: Rendered as `<details>` (collapsed)
- Debug block: Always collapsed

**Use cases:**
- Large plans with dozens or hundreds of resources
- High-level reviews where you want to scan summaries first
- Clean PR comments that don't dominate the review interface

### Integration with Code Analysis

The `auto` mode is designed to work seamlessly with the Static Code Analysis Integration feature (Feature 056). When you provide SARIF files via `--code-analysis-results`, resources with findings are automatically expanded:

```bash
# Resources with Checkov findings will be expanded automatically
tfplan2md --details auto \
  --code-analysis-results checkov-results.sarif \
  --code-analysis-results trivy-results.sarif \
  plan.json
```

This creates a powerful workflow where security and quality issues are immediately visible, while clean resources remain collapsed to reduce noise.

### Technical Details

- **HTML implementation**: Controls the `open` attribute on `<details>` elements
- **Rendering integration**: The `details_open_attr` helper determines whether to render the `open` attribute during C# rendering
- **Performance**: No impact on rendering performance; decision is made once per resource during rendering
- **Validation**: Invalid mode values are rejected with a clear error message

See [docs/features/094-details-display-mode/](features/094-details-display-mode/) for specification, architecture, and implementation details.

## Terraform Outputs Support

Terraform plan output changes (`output_changes`) are now rendered in the markdown report, giving reviewers visibility into which output values are being created, updated, or deleted.

### Output Table

Outputs render as a 5-column table showing the change type, name, description, sensitivity flag, and value:

| Change | Name | Description | Sensitive | Value |
| ------ | ---- | ----------- | --------- | ----- |
| ➕ | `new_repository_id` | ID of the new repository | No | `abc-123` |
| 🔄 | `endpoint_url` | Service endpoint URL | No | `https://example.com` |
| ❌ | `old_output` | Output being removed | No | `old-value` |
|   | `stable_output` | Unchanged output | No | `stable-value` |
| ➕ | `deploy_token` | Deployment token | 🔒 Yes | (sensitive value) |

### Positioning

- **Module outputs** appear at the end of their module section under `#### 📤 Outputs`
- **Global (root) outputs** appear after all resource sections under `## 📤 Outputs`

### Sensitive Value Protection

Sensitive output values are masked as `(sensitive value)` by default to prevent accidental exposure of secrets in PR reports. Use `--show-sensitive` to reveal them when needed.

This masking is unconditional: a sensitive output value always shows `(sensitive value)` in the table cell and is **never** emitted in the below-table block, even if the value is large enough to normally be rendered there. Large sensitive outputs are therefore never leaked verbatim in reports.

Computed outputs (not yet known) display `(known after apply)`.

### Large Output Value Formatting

Output values that are too long to display inline in the table (compact JSON exceeding 80 characters, or values with line breaks) are moved to a below-table block for readability. JSON objects and arrays in these below-table blocks are **pretty-printed** with indentation and line breaks for easy review.

### Display Name Mappings

Output values automatically benefit from existing display name mappings — for example, an output referencing an Azure resource ID or Azure DevOps repository GUID will show the human-readable name.

### Technical Details

- **Data source**: Reads `output_changes` from the Terraform plan JSON
- **Metadata**: Description and sensitivity flags correlated from `configuration.root_module.outputs`
- **Sensitivity precedence**: `after_sensitive` > `before_sensitive` > configuration `sensitive` flag
- **Value formatting**: Reuses the existing `ValueFormatterRegistry` pipeline

See [docs/features/100-terraform-outputs/](features/100-terraform-outputs/) for specification, architecture, and implementation details.

## Case-Insensitive Azure Resource ID Filter

**Status:** ✅ Implemented (Feature 113)

The Azure Resource Manager (ARM) API occasionally returns resource IDs with inconsistent capitalisation on successive reads — for example, `/subscriptions/ABC123/resourceGroups/my-rg` versus `/subscriptions/abc123/resourceGroups/my-rg`. Terraform detects these as changes, and tfplan2md faithfully reports them. These casing-only differences have no real infrastructure impact but can create noise for reviewers.

The `--ignore-azure-id-case-changes` flag suppresses attribute change rows where both the before and after values are **Azure resource IDs** (subscription, resource group, full resource, or management group scope) that differ only in letter casing. The filter is enabled by default. Pass `--ignore-azure-id-case-changes` to make the behaviour explicit (same as default).

### Usage

```bash
# Suppress Azure resource ID casing-only changes
tfplan2md plan.json --ignore-azure-id-case-changes > plan.md
```

### Example

Given a Terraform plan with these changes on an `azurerm_role_assignment`:

| Attribute | Before | After |
|-----------|--------|-------|
| `scope` | `/subscriptions/ABC123/resourceGroups/my-rg` | `/subscriptions/abc123/resourceGroups/my-rg` |
| `role_definition_id` | `/subscriptions/ABC123/providers/Microsoft.Authorization/roleDefinitions/…` | `/subscriptions/abc123/providers/…` |
| `display_name` | `My App` | `My Application` |

With `--ignore-azure-id-case-changes`, only the `display_name` row is shown — the two Azure resource ID casing rows are suppressed.

### Scope and Limitations

- Only **Azure resource ID** attribute values are subject to the filter. Plain display names, numeric values, boolean values, and null values are never suppressed.
- The filter applies to `azurerm` resources and to body properties of `azapi` resources (`azapi_resource`, `azapi_update_resource`). Resources from other providers (e.g., `aws`) are unaffected.
- On `azurerm` resources, a compact primitive collection of Azure resource IDs (see [Compact Collection Diffs](#compact-collection-diffs-feature-148)) is hidden when its only change is letter case. If the collection also gains or loses an element, or its order changes, the collection is shown. A masked entry never counts as a case-only difference.
- Rows suppressed by `--ignore-azure-id-case-changes` remain hidden **even when `--show-unchanged-values` is also active** — casing-only Azure ID changes take precedence without causing unchanged rows to flip change counts or cards back on.
- A casing-only resource whose card stays visible solely because of attached SARIF findings still counts as filtered for actionability (`tfplan2md_haschanges`).
- An unfiltered `update` resource whose before and after states contain no attribute changes stays visible (`_No attribute changes._`) and is not hidden under or counted in the Azure resource ID casing notice.
- Plan summary counts (resources to add, change, destroy) are not affected.

See [docs/features/107-azure-id-case-insensitive-filter/](features/107-azure-id-case-insensitive-filter/) for specification, architecture, and implementation details.

## azapi Output Values (Feature 127)

**Status:** ✅ Implemented

`azapi_resource` and `azapi_update_resource` resources now render a dedicated **Output Values** section in the report, showing the Azure REST API response (`output` attribute) separately from the body (input) attributes.

The `output` attribute captures the JSON payload returned by Azure after creating or updating a resource. This can include computed properties such as provisioning state, service URLs, and generated identifiers — values the user does not configure but may need to review.

### What Is Shown

- **Dedicated section heading**: The Output Values section appears below the body section, with heading **"Output Values"** (or sub-sections of the form `` `prefix` `` when attribute grouping fires)
- **All change actions**: Create, update, delete, and replace operations are all handled
- **Known-after-apply notice**: When the output is not yet known (e.g. during a create), the section shows: *Output values are not known until after apply.*
- **Omitted when absent**: If `output` is absent in both before and after states, the section is not rendered at all

### Consistent Quality

Output values benefit from the same rendering quality as body attributes:
- Attribute grouping with sub-section headings (Feature 034)
- Sensitivity masking (`before_sensitive.output` / `after_sensitive.output` respected)
- Large-value collapsible handling
- Before/after comparison tables for update/replace actions

See [docs/features/111-azapi-output-values/](features/111-azapi-output-values/) for specification, architecture, and implementation details.

## Remove Scriban and Use Pure C# Rendering (Feature 113)

**Status:** ✅ Implemented

tfplan2md no longer uses Scriban templates. Markdown rendering now runs through a pure C# pipeline built around `ReportRenderer`, `MarkdownWriter`, and provider-specific `IResourceRenderer` implementations.

### What Changed

- Removed the `Scriban` NuGet dependency from the main project.
- Removed all embedded `.sbn` template files and legacy template loader/resolver infrastructure.
- Removed `AotScriptObjectMapper` and all ScriptObject-based mapper glue.
- Provider modules now register typed C# resource renderers instead of Scriban helper registration.

### User Impact

- CLI behavior is unchanged.
- Built-in template selection remains `default` and `summary`.
- Report output remains equivalent while rendering is now compile-time checked.

### Architecture Impact

- Rendering logic is statically typed and validated by the compiler.
- NativeAOT trimming no longer requires Scriban preservation entries.
- The project no longer carries third-party templating runtime overhead.

See [docs/features/113-remove-scriban/](features/113-remove-scriban/) for full specification, architecture, tasks, and test plan.

## Azure DevOps Pipeline Variable: `tfplan2md_haschanges` (Feature 124)

**Status:** ✅ Implemented

When using the Azure DevOps render target (the default) and writing output to a file with `--output`, tfplan2md emits an Azure DevOps logging command that sets a pipeline variable named `tfplan2md_haschanges` to `true` or `false`. This lets downstream pipeline steps conditionally run only when there are actual Terraform changes to apply.

### What the Variable Indicates

- **`true`** — the plan contains at least one resource change after all active filters (such as `--ignore-azure-id-case-changes`) have been applied.
- **`false`** — the plan has no changes, or every detected change was suppressed by a filter.

### Logging Command Format

The logging command written to standard output follows the standard Azure DevOps format:

```
##vso[task.setvariable variable=tfplan2md_haschanges]true
```

or

```
##vso[task.setvariable variable=tfplan2md_haschanges]false
```

Azure DevOps picks this up automatically and makes `tfplan2md_haschanges` available to all subsequent steps in the same job.

### Requirements

- The logging command is **only emitted when `--output` (or `-o`) is specified**. When tfplan2md writes the report to standard output, no logging command is produced.
- The render target must be `azuredevops` (the default). If you have explicitly set `--render-target` to a different value the logging command will not be emitted.
- No extra CLI flag is required; the Azure DevOps render target is the default.

### Usage Example

```yaml
# azure-pipelines.yml
steps:
  - script: |
      tfplan2md plan.json --output plan.md
    displayName: Generate Terraform plan report

  # The tfplan2md_haschanges variable is now set by the logging command above.
  # Use it to gate the apply step.
  - script: |
      terraform apply -auto-approve plan.tfplan
    displayName: Apply Terraform plan
    condition: eq(variables['tfplan2md_haschanges'], 'true')
```

### Technical Details

- The variable is set **before** the step completes, so it is available to all subsequent steps in the same job.
- The value reflects pre-grouping infrastructure changes and explicit attribute filter suppressions — independent of card visibility, `--show-unchanged-values`, SARIF annotations, or parent-child merging (so a casing-only update remains `false` even when `--show-unchanged-values` or SARIF findings keep attributes or cards visible, and an unfiltered empty update stays `true`).
- Plan summary counts (resources to add, change, destroy) displayed in the report are **not** affected by this variable.

See [docs/features/116-azdo-has-changes-variable/](features/116-azdo-has-changes-variable/) for specification, architecture, and implementation details.

## Code Simplification (Feature 127)

**Status:** ✅ Implemented

Internal refactoring to eliminate duplicate code, dead code, and unused parameters across the codebase. This is a maintenance feature with **no user-visible output or behaviour changes**.

### Changes Made

- Removed duplicate mapper logic by introducing a shared `AzdoEntityMapper` base class
- Consolidated repeated formatter patterns into a shared `AzdoFormatterHelper` static helper
- Introduced `ApplyViewModelContext` record to reduce parameter list duplication in view-model factory methods
- Removed vestigial no-op factory classes (`VariableGroupFactory`, `BuildDefinitionFactory`) that were never invoked through the factory interface
- Removed `BuildDefinitionRenderer` subclass by making `AzureDevOpsDelegatingRenderer` concrete
- Eliminated a redundant `BuildReferenceIndex` call by threading the pre-built index through `IResourceChangeStage.Build`
- Removed an unused `principalMapper` parameter from `CompositionRoot.CreateMarkdownRenderer`

### Impact

No changes to CLI options, output format, report content, or behaviour. All existing tests continue to pass without modification.

See [docs/features/119-code-simplification/](features/119-code-simplification/) for specification, architecture, and implementation details.

## Azure DevOps User Entitlement Summary Fields (Feature 123)

**Status:** ✅ Implemented

`azuredevops_user_entitlement` resources now display `principal_name`, `account_license_type`, and `licensing_source` in their summary line when those values are non-empty.

**Example summary line (all fields populated):**

```
➕ azuredevops_user_entitlement module.team.azuredevops_user_entitlement.alice — alice@example.com | express | msdn
```

**Behaviour:**
- Fields are shown only when non-empty — absent or null values are silently omitted, keeping the summary clean.
- When all three fields are empty the summary falls back to the resource address only (no regression from the previous provider-level fallback).

See [docs/features/123-azuredevops-user-entitlement-summary/specification.md](features/123-azuredevops-user-entitlement-summary/specification.md) for the full specification.

## Azure AD App Role Assignment Enhancement (Feature 124)

**Status:** ✅ Implemented

Adds enhanced rendering for three Azure AD resource types:

- **`azuread_app_role_assignment`** — Microsoft Graph API permission assignments
- **`azuread_directory_role_assignment`** — Azure AD directory role assignments
- **`azuread_service_principal_delegated_permission_grant`** — OAuth2 delegated permission grants

### Key Capabilities

- **GUID Resolution**: `app_role_id` GUIDs are resolved to human-readable Microsoft Graph permission names (e.g., `df021288-bdef-4463-88db-98f22de89214` → `User.Read.All`, `fb221be6-99f2-473f-bd32-01c6a0e9ca3b` → `Policy.ReadWrite.Authorization`) in both the resource summary line and the attribute table, with the GUID in the resource's identifier legend. The embedded mapping covers all 673 well-known Microsoft Graph **application** permission GUIDs published in the [Microsoft Graph permissions reference](https://learn.microsoft.com/graph/permissions-reference).
- **Scope of the mapping**: Microsoft Graph **application** permissions only. Delegated `oauth2PermissionScopes` GUIDs and non-Graph APIs (SharePoint, Exchange, Office 365, Intune, Azure Service Management, etc.) are intentionally out of scope and will continue to render as raw GUIDs.
- **Maintainable**: Maintainers can refresh the embedded mapping by running `python3 scripts/update-msgraph-app-roles.py`, which regenerates the JSON from the upstream Microsoft Graph permissions reference markdown source. See [docs/development.md](development.md#maintaining-microsoft-graph-app-role-mappings) for details.
- **Principal/Resource Resolution**: `principal_object_id` and `resource_object_id` are resolved to display names via `IPrincipalMapper`
- **Computed Attribute Fallbacks**: Falls back to `principal_display_name` and `resource_display_name` from Terraform state when mapper has no entry
- **Icon Mappings**: Resources use contextual icons — 🛡️ (app role), 👤/👥/💻 (principal, by kind; 👤 when the kind is unknown), 🎯 (resource), 🛡️ (directory role), 📋 (delegated permission)

### Example Summary Lines

```
➕ azuread_app_role_assignment example — 💻 My Service Principal → 🛡️ User.Read.All → 🎯 Microsoft Graph
➕ azuread_directory_role_assignment example — 💻 My Service Principal → 🛡️ Groups Administrator
➕ azuread_service_principal_delegated_permission_grant example — 💻 My App → 📋 User.Read, openid → 🎯 Microsoft Graph
```

The examples use a principal mapping. A name that comes only from the Terraform state is followed by its ID, for example `👤 My Service Principal (bbbbbbbb-…)`.

See [docs/features/124-azuread-app-role-assignment/specification.md](features/124-azuread-app-role-assignment/specification.md) for the full specification.

## Terraform 1.14 / 1.15 Plan-JSON Support (Feature 130)

**Status:** ✅ Implemented

tfplan2md now renders every new field introduced by Terraform 1.14 and 1.15 in the `terraform show -json` plan format. All new sections are **always-on** — no CLI flag or opt-in is needed. Plans produced by Terraform 1.13 and all earlier supported versions continue to render identically (backwards-compatible, additive).

### Action Invocations (Terraform 1.14)

Provider-shipped Actions (e.g., `aws_lambda_invoke`, `aws_cloudfront_create_invalidation`) and lifecycle action triggers (`lifecycle { action_trigger { … } }`) are now surfaced in reports.

#### Features

- **Inline rendering** — lifecycle-triggered actions are rendered as a `🎬 Actions` H4 block inside the `<details>` section of the resource that triggers them, using the same parent-child registry pattern as existing inline children (NSG rules, Azure AD group members, etc.).
- **`🎬 Other Actions` section** — invoke-mode actions and orphan lifecycle actions (whose triggering resource has no section in the plan) are collected in a dedicated H2 section placed between Resource Changes and the plan-context cluster. Sub-groups separate *Invoke actions* from *Other lifecycle actions*.
- **Deferred actions** — entries from `deferred_action_invocations[]` render in the same inline location under their triggering resource, with a `⏳` prefix and a deferred callout block.
- **Generic renderer** — a single `ActionInvocationSectionRenderer` handles every action type from any provider; no provider-specific renderer is required.
- **Sensitivity masking** — `config_values` are masked via the existing `SensitivityHelper` using `config_sensitive` / `config_unknown` metadata.

#### Inline Actions Block Example

```markdown
#### 🎬 Actions — `aws_lambda_function.example`

| Action | Type | Provider | Trigger |
|--------|------|----------|---------|
| `aws_lambda_invoke.invoke_function` | `invoke` | `registry.terraform.io/hashicorp/aws` | `after_create` |
```

### Plan-Context Awareness (Terraform 1.14)

New top-level plan-JSON fields (`applyable`, `complete`, `errored`, `resource_drift[]`, `relevant_attributes[]`) are now rendered to give reviewers full context on the state of the plan.

#### Plan Status Banner

A status banner is emitted immediately after the report title when any of the following is true:

| Condition | Banner |
|-----------|--------|
| `errored: true` | 🛑 **This plan errored.** Terraform encountered errors and the plan may be incomplete. |
| `applyable: false` and (`errored: true` or the plan is actionable) | ⛔ **This plan is not applyable.** |
| `complete: false` | ⚠️ **This plan is incomplete.** Some changes may be deferred or pending. |

No banner is emitted for ordinary, applyable, complete plans, or for effectively no-change/no-drift baselines where `applyable: false` would otherwise be a misleading warning.

#### 🌀 Drift Detected Section

When `resource_drift[]` is non-empty, a `🌀 Drift Detected` H2 section is rendered between Resource Changes and Refactoring Operations. Drift entries are passed through the same display-filtering stage used for normal resource changes, so no-op or fully suppressed entries are hidden. Remaining scalar entries are grouped by resource type, changed attribute path, and their normalized before-and-after values. Each collapsed group shows its count and transition, with all affected resource addresses available as a bullet list. Changed primitive collections are the exception: each drifted resource gets one collection entry that lists all of its changed collection paths (see [Compact Collection Diffs](#compact-collection-diffs-feature-148)). Values, paths, and addresses are safely escaped for the collapsed markup; line breaks are preserved as visible breaks within inline code.

Use `--drift` to control which displayable drift entries appear:

| Option | Behaviour |
|--------|-----------|
| `--drift all` (default) | Show all displayable drift entries, including drift on resources without a planned change. |
| `--drift relevant` | Show drift only for resources that also have a displayable planned change. Terraform no-op and fully suppressed planned changes do not make drift relevant. |
| `--drift none` | Omit the drift section, including its heading. |

Omitting `--drift` is equivalent to `--drift all`. The option accepts `all`, `relevant`, and `none` case-insensitively. For example:

```bash
tfplan2md --drift relevant plan.json
```

For two resources with the same `repository[0].branch_name` transition, the grouped output is rendered as:

```markdown
## 🌀 Drift Detected

<details><summary>🌀 2 azuredevops_build_definition resources — <code>repository[0].branch_name</code>: <code>refs/heads/main</code> → <code>main</code></summary>

- <code>azuredevops_build_definition.api</code>
- <code>azuredevops_build_definition.worker</code>

</details>
```

Entries with different value transitions remain in separate groups. See the [Configurable, Aggregated Drift Rendering specification](features/145-drift-rendering/specification.md) for the complete behaviour and acceptance criteria.

#### Drift Noise Reduction (Feature 166)

Three refinements keep the drift section focused on the drift that needs a reviewer. Plans without drift on a listed parent collection, without read-back drift and without ignore rules render exactly as described above.

**Drift section order.** Within `## 🌀 Drift Detected`, entries appear in this order, and no headings are added inside the section:

1. 🚩 parent entries with collection elements that need attention
2. 🌀 scalar groups and collection entries, as described above
3. 🔁 groups of parent-collection elements that managed child resources account for
4. 📖 likely provider read-back groups
5. 🔕 the note listing drift removed by ignore rules

**Parent collections checked against managed children.** Some providers keep a collection inline on a parent resource and also offer a separate child resource for each element, for example `azurerm_route_table.route` and `azurerm_route`. When a child resource creates an element, the next refresh shows that element as drift on the parent. tfplan2md checks drift on these collections against the child resources in the plan's refreshed `prior_state`, including children in child modules:

| Parent collection | Child resource | Matched by |
|---|---|---|
| `azurerm_network_security_group.security_rule` | `azurerm_network_security_rule` | element name |
| `azurerm_route_table.route` | `azurerm_route` | element name |
| `azurerm_virtual_network.subnet` | `azurerm_subnet` | element name |
| `azuread_group.members` | `azuread_group_member` | `member_object_id` |
| `azuredevops_group.members` | `azuredevops_group_membership` | `members` |
| `azuredevops_team.members` | `azuredevops_team_members` | `members` |
| `azuredevops_team.administrators` | `azuredevops_team_administrators` | `administrators` |

Each added, removed or changed element gets one of three classes:

- **Matches a managed child (🔁).** A child of this parent manages the element. For an added object element, every attribute that both have holds the same value; attributes that only the parent's copy has, such as a subnet's `security_group`, are ignored. For a changed element, every changed attribute has the element's new value on the child. A removed element matches when the parent has child resources of this kind and none of them manages it any more, which is what a destroyed child leaves behind. Matched elements are grouped across parents by parent type and collection, one collapsed entry per group, and each line names the managing child.
- **Not managed in this state (🚩).** No child of this parent manages an added or changed element, or a removed element belongs to a parent without any child resources of this kind. The wording says only that no child in this state manages the element, because the child may live in another root module; it never asserts a cause.
- **Differs from the managed child (🚩).** A child with the same name exists but holds a different value, lacks a changed attribute, or still manages a removed element. The line names the child's address and shows the managed value, or says that the managed resource has no such attribute or no value.

```markdown
<details><summary>🚩 azurerm_route_table <code>azurerm_route_table.shared</code> — <code>rt-shared</code> — 3 <code>route</code> elements need review: <code>route-c</code>, <code>route-x</code>, <code>route-y</code></summary>

- 🔄 <code>route["route-c"]</code> — differs from managed <code>azurerm_route.route_c</code>
  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code> → <code>10.0.0.5</code> (managed resource has <code>10.0.0.4</code>)
- ❌ <code>route["route-x"]</code> — removed, but still managed by <code>azurerm_route.route_x</code>
- ➕ <code>route["route-y"]</code> — not managed by any <code>azurerm_route</code> in this state

</details>
<details><summary>🔁 2 azurerm_route_table resources — <code>route</code> drift matches managed <code>azurerm_route</code> resources</summary>

- <code>azurerm_route_table.hub</code>: ➕ <code>route-b</code> (<code>module.network.azurerm_route.route_b</code>)
- <code>azurerm_route_table.spoke</code>: ❌ <code>route-old</code> (no <code>azurerm_route</code> manages it any more)

</details>
```

The summary shows the parent's display name, here `rt-shared`, after its address, and member IDs show their names (see [Identity Resolution](#drift)).

Classified elements replace the parent's scalar groups and collection entry for that collection. Drift on the parent's other attributes, such as `tags`, and the child resources' own drift and planned changes render as before. An object collection whose elements cannot be matched by name, for example because names are missing or duplicated, and a member collection that is masked or contains values known only after apply, are not classified and render as before. Without `prior_state`, no child resources are known, so changed elements are reported as not managed in this state.

**Likely provider read-back (📖).** A scalar attribute whose before value is `null` and whose after value is a known string, number or boolean is usually a value the provider read back after creating the resource, such as a storage container's `url`. These entries are grouped by resource type and attribute path, whatever their values, and each line shows the resource address with its value. Sensitive values stay masked. A new map key, an attribute of an added collection element, and a whole collection going from `null` to a value are never treated as read-back.

```markdown
<details><summary>📖 3 azurerm_storage_container resources — <code>url</code>: no value → set, likely provider read-back</summary>

- <code>azurerm_storage_container.backup</code>: <code>https://stdata.blob.core.windows.net/backup</code>
- <code>azurerm_storage_container.data</code>: <code>https://stdata.blob.core.windows.net/data</code>
- <code>azurerm_storage_container.logs</code>: <code>https://stdata.blob.core.windows.net/logs</code>

</details>
```

**Ignore rules (🔕).** Drift a team has accepted can be removed with `--drift-ignore <rule>` and `--drift-ignore-file <file>`. Both can be given any number of times.

- A rule has the form `<resource type>.<attribute path>`. The resource type is an exact Terraform type (letters, digits, `_` and `-`) or `*` for every type. The path is written the way drift entries show it, for example `size`, `repository[0].branch_name`, `route["route-b"].address_prefix` or `tags.owner`.
- `[*]` matches any index or element key at that position, for example `repository[*].branch_name`.
- A rule matches its path and everything below it: `azurerm_storage_account.tags` ignores every tag key. Matching is case-sensitive and selects by resource type, never by address.
- Ignored drift is removed before classification and read-back grouping. A resource whose drift is all ignored gets no entry, and a rule on a classified collection, such as `azuread_group.members`, removes that collection's classification. Planned changes are never filtered.
- When at least one rule matched, the section ends with a collapsed 🔕 note: one line per matching rule with the number of resources and their addresses. When all drift is ignored, the section shows only its heading and this note. Rules that match nothing produce no output.

```text
tfplan2md --drift-ignore azuredevops_git_repository.size plan.json
tfplan2md --drift-ignore 'azuredevops_build_definition.repository[*].branch_name' --drift-ignore '*.etag' plan.json
tfplan2md --drift-ignore-file drift-ignore.json --drift-ignore '*.etag' plan.json
```

A rules file is a JSON object with one property, `rules`. Each entry has a required `rule` and an optional `reason` that records why the drift is accepted. The reason and the rule's source are never rendered. An empty `rules` array is valid, and the file may start with a UTF-8 byte-order mark.

```json
{
  "rules": [
    {
      "rule": "azuredevops_git_repository.size",
      "reason": "Repository size changes on every refresh."
    },
    {
      "rule": "azuredevops_build_definition.repository[*].branch_name",
      "reason": "azuredevops provider 1.16 trims the refs/heads/ prefix."
    },
    { "rule": "*.etag" }
  ]
}
```

The rules in effect are the command-line rules in the order given, then each file's rules in file order; a repeated rule counts once, at its first position. The 🔕 note lists rules in this order. An invalid rule (for example an empty type, a space or quote in the type, or an unbalanced bracket or quote), a missing or unreadable file, invalid JSON (reported with line and position), a wrong shape or an unknown property, such as a mistyped `"rul"`, stops tfplan2md with a non-zero exit code and an error that names the file and the first invalid entry; no report is written.

```markdown
<details><summary>🔕 5 resources with ignored drift</summary>

- <code>*.etag</code> — 1 resource: <code>azurerm_storage_account.main</code>
- <code>azuredevops_git_repository.size</code> — 3 resources: <code>azuredevops_git_repository.api</code>, <code>azuredevops_git_repository.infra</code>, <code>azuredevops_git_repository.web</code>
- <code>azuredevops_build_definition.repository[*].branch_name</code> — 1 resource: <code>azuredevops_build_definition.ci</code>

</details>
```

See the [Drift Noise Reduction specification](features/166-drift-noise-reduction/specification.md) for the complete behaviour and acceptance criteria.

#### Relevant Attributes Annotations

When `relevant_attributes[]` is present, tfplan2md now renders that plan context inline where it matters most:

- **Forced replacement callout** — replaced or destroyed resources show a `⚠️ Forced replacement` blockquote when a `replace_paths` entry traces back to an upstream relevant attribute by exact attribute traversal (ignoring unrelated sibling attributes on the same upstream resource and suppressing companion bare resource references when a specific attribute traversal is present on the same expression).
- **Dependency context** — replaced or destroyed resources show a `🔗 Depends on:` (or `🔗 Also depends on:`) line listing correlated upstream inputs.
- **Changing-upstream indicator** — upstream entries that are themselves being replaced or destroyed in the same plan are called out as **changing in this plan**.
- **Fallback details block** — any relevant attributes that cannot be tied unambiguously to a specific replaced or destroyed resource (including unreferenced sibling attributes or ambiguous standalone whole-resource references with multiple candidates) are preserved in a collapsible `🔗 Other plan inputs` section near the end of the report.
- **Whole-object references** — an entry that references a whole resource (`"attribute": []`) is shown as the bare resource address, without a trailing dot, in all three places.

In-place update resources and drift-only resources do not receive inline relevant-attribute annotations.

### Deprecation Warnings (Terraform 1.15)

Variables and outputs marked `deprecated` in `configuration.root_module` now produce warnings in the `### Warnings` section of the report (formerly `### Code Analysis Warnings`).

#### Features

- **Only referenced deprecations** — a warning is emitted only if the deprecated variable or output is actually referenced by the plan. Unreferenced declarations do not produce noise.
- **Warning format** — each entry shows the subject kind (*variable* or *output*), its name, and the deprecation message from Terraform.
- **Unified warnings section** — the H3 heading is renamed from "Code Analysis Warnings" to "Warnings" to accommodate entries from multiple sources (SARIF findings and plan deprecations) in one place.

#### Example

```markdown
### Warnings

> ⚠️ **Warning:** Variable `legacy_api_key` is deprecated: Use `api_key` instead.
> ⚠️ **Warning:** Output `old_endpoint` is deprecated: Replaced by `service_endpoint`.
```

### Backwards Compatibility

Plans from Terraform 1.13 and all earlier supported versions that lack any of the new fields render identically to previous versions of tfplan2md. All new fields are optional in the parsed model; missing fields are treated as absent and produce no output.

See [docs/features/130-terraform-1-15-support/](features/130-terraform-1-15-support/) for the full specification, ADRs, and implementation details.

## Terraform 1.16 / 1.17 Plan-JSON Support (2.0 pre-release)

**Status:** ✅ Implemented for 2.0

Both formats show the following whenever the plan contains it. There is no option for it.

### Replacement that keeps the old object

With `destroy = false` (Terraform 1.16), Terraform creates a replacement but leaves the old object in place, unmanaged. The
report shows this as its own kind of change, not as an ordinary replacement:

- The summary has the row `⏏️ Replace, keep old`. It counts once in the total, and not as replaced or destroyed.
- The resource line says *Old object is kept*, and a note in the details explains it.
- HTML also counts it in "Review before applying" and has a filter for it.

### Checks

When at least one check failed or could not be evaluated, a `🧪 Checks` section follows the summary, in the `summary` template
too. It covers `check` blocks, preconditions, postconditions, and conditions of variables and outputs, in all modules:

```markdown
## 🧪 Checks

❌ 2 failed · ⚠️ 1 not evaluated · ⏳ 1 known after apply · ✅ 12 passed

| Check | Result | Message |
| ----- | ------ | ------- |
| `check.certificate` | ❌ Failed | The certificate expires in 5 days. |
| `module.web.azurerm_linux_web_app.app["blue"]` | ❌ Failed | The app must use at least TLS 1.2. |
| `check.health` | ⚠️ Not evaluated | No message. The pipeline log may explain it. |
```

- Checks that passed or are only known after apply are counted, not listed. If nothing failed, there is no section.
- Terraform leaves the message out when it refers to a sensitive or ephemeral value. It never writes why a condition could
  not be evaluated. In both cases the report points to the pipeline log.
- In HTML, "Review before applying" links to the section, and addresses link to resources that the report contains.

### Reasons for replacements and deletions

The details of a replaced or destroyed resource say why Terraform changes it, for example:

- `♻️ Replacement forced by` with all attributes from `replace_paths`
- `♻️ Replaced because the resource is tainted`, on request (`-replace`), or because of `replace_triggered_by`
- `❌ Destroyed because` the resource or its module is no longer in the configuration, its index or key is gone, the resource
  now uses, or no longer uses, `count` or `for_each`, or it was moved to an address that is not in the configuration
- `❌ Destroyed because it is left over from a replacement that failed partway` for a deposed object

An object with `destroy = false` that leaves the configuration has the same reasons, but starts with "No longer managed
because". Reasons that tfplan2md does not know are left out. Child resources that markdown shows as rows of their parent's
table have no details, so their reasons are only in the HTML report.

### Action details

- **If it fails:** shown when an action does not stop the run: "Stop and mark the resource as tainted" (`taint`) or "Show a
  warning and continue" (`continue`). The default (`halt`) is not shown.
- **Called for:** the resource that an action started with `-invoke` was called for, if the plan names it.

See the [specification](features/171-html-output/specification-terraform-1-17.md) for the full rules.

## Generic Resource Review Clarity (Feature 146)

Generic resources such as `msgraph_resource`, `msgraph_update_resource`, and
`azapi_resource` can represent different objects while sharing one Terraform type.
Feature 146 makes their summaries easier to distinguish and reduces secondary report
noise while keeping review-relevant values available.

### Generic resource identities

For resources without a resource-specific summary mapping, the report tries these
paths in order: `name`, `display_name`, `displayName`, `body.displayName`,
`body.properties.displayName`, and `body.name`. A candidate must resolve to a usable
scalar; missing, null, empty, object, collection, masked-sensitive, and unknown values
are skipped. Nested paths are traversed as attributes. For create/update/replace, the
planned value is preferred; for delete, prior state is preferred. If a preferred
candidate is unknown, a known value at the same path on the other side can still be
used. Numeric zero and `false` are valid identities. Existing mapped summaries retain
their identifying choices.

`msgraph_resource` and `msgraph_update_resource` keep their resource-specific mapping,
but their summary line shows the resolved `body.displayName` after the address (for
example `— <code>Block legacy authentication</code>`), with the same sensitive and
unknown value rules. `url` is never shown as their name; a resource without a usable
`body.displayName` shows no name.

`--summary-name-attributes <path1,path2,...>` replaces the generic fallback order for
that run. Paths are tried in order, and nested paths such as `body.title` are supported.
The option rejects missing values and empty list entries. It does not change existing
resource-specific mappings, including the msgraph mapping above. Resource summaries preserve the full Terraform instance
suffix, including quoted `for_each` keys and numeric `count` indexes. Refactoring
Summary import and move labels include the full resource address and append an
available generic identity as context.

### Review context and secondary details

Computed values whose reference is only `each.key`, `each.value`, `count.index`, or
`self` (including module-qualified forms) show the plain `(known after apply)` marker.
Useful references, including specific `each.value.<attribute>` paths, remain visible.

An imported resource whose prior attributes contain no meaningful state shows a note
that the values are its full desired state. Empty values and import housekeeping
attributes do not make prior state meaningful. The note is omitted when substantive
prior state exists.

For `msgraph_resource` and `msgraph_update_resource`, unchanged `api_version`, `url`,
and `ignore_missing_property` values remain accessible in a collapsed **Provider
settings** area. Creates and imports with empty prior state show desired settings
there. If meaningful prior state shows one of these settings changing, the setting
stays in the normal diff and contributes to the changed-attribute count. The setting
remains collapsed even with `--show-unchanged-values`.

### Unchanged outputs

`--hide-unchanged-outputs` is an opt-in filter for no-op outputs at both root and module
scope. Changed, created, and deleted outputs retain their normal values, markers, and
sensitivity handling. Empty output sections and output-only module headings are
omitted after filtering. Without the option, output selection is unchanged.

```bash
tfplan2md --summary-name-attributes body.title,body.properties.title \
  --hide-unchanged-outputs plan.json
```

## Compact Collection Diffs (Feature 148)

Primitive collections are reviewed as one logical attribute instead of one row per index. A collection is primitive when all of its known elements that are not masked as sensitive are strings, numbers, booleans or `null`. Lists, tuples and sets all qualify. Collections that contain objects or nested collections keep their indexed rows, with numeric indices sorted by value. The feature changes generic attribute tables and collection drift. Provider-specific tables keep their existing layouts. See the [Compact, Semantically Accurate Collection Diffs specification](features/148-compact-collection-diffs/specification.md) for the acceptance criteria.

### Compact rows

A primitive collection is one row for create, update, replace and delete. It counts as one changed attribute however many elements it has, so the resource summary and the attribute table agree.

On an update, each side lists its elements in order, separated by `<br>`. An occurrence that exists only before is prefixed with ➖, and an occurrence that exists only after is prefixed with ➕. Kept occurrences have no prefix.

```markdown
| Attribute | Before | After |
| ----------- | -------- | ------- |
| address_space | `🌐 10.0.0.0/16` | `🌐 10.0.0.0/16`<br>➕ `🌐 10.1.0.0/16` |
```

Duplicates keep their multiplicity. Removing one of two equal values marks exactly one occurrence with ➖, for example `a`<br>➖ `a`<br>`b` before and `a`<br>`b` after. A create shows the elements without markers, for example `alpha`<br>`beta`<br>`gamma`.

Values keep their Terraform type. An empty or whitespace-only string is always quoted (`""`, `" "`) so it stays visible. When the known elements on either side mix JSON kinds, for example strings with numbers, a string that looks like a number, boolean or `null` is quoted too, so `"1"` and `1` are visibly different. A collection whose elements are all strings shows them unquoted, so an all-string port list reads the same as before.

### Order and set semantics

- Every primitive collection is treated as ordered, because plan JSON writes lists, tuples and sets the same way. A reorder of the same occurrences shows `🔀 order changed` at the end of the after cell instead of removed and added values:

```markdown
| Attribute | Before | After |
| ----------- | -------- | ------- |
| dns_servers | `🌐 10.0.0.4`<br>`🌐 10.0.0.5` | `🌐 10.0.0.5`<br>`🌐 10.0.0.4`<br>🔀 order changed |
```

- Terraform writes set elements in sorted order, so a set does not report an order change. Adding or removing set members shows only the membership change.
- Equality uses the raw Terraform value. With [identity resolution](#identity-resolution), an element that resolves shows its icon and name, and the identifier legend holds the full ID. Names never change whether two elements are equal and never merge two distinct members.

### Null, empty, unknown and sensitive values

- An absent collection shows `-`, a JSON `null` shows `null`, and an empty collection shows `[]`. Terraform writes every unset nested block as `[]`, so absent, `null` and `[]` count as equal for change detection. A collection that has no elements on either side is therefore hidden, and so is an unchanged collection, unless `--show-unchanged-values` is used. The resource summary counts only the rows that are shown.
- A transition from one of these states to a collection with elements stays visible, for example `[]` against ➕ `a`, or ➖ `x` against `[]`.
- An unknown element shows `(known after apply)` in its position and is not reported as an added or removed value. A wholly unknown collection shows `(known after apply)` in its After cell.
- A collection that Terraform marks sensitive as a whole is masked as one row, with `(sensitive)` and no element count, position or marker on each side that is marked.
- Otherwise only the entries that Terraform marks sensitive are masked, each at its own position on the side where it is marked. An entry that is visible before the change and has the same value as an entry that is sensitive after it is masked too. Entries that are not marked are shown normally, with their added, removed and order information. A masked entry shows `(sensitive)` in place of its value.
- A masked entry is compared only with masked entries. It is never shown as equal to a visible entry, so changing a sensitive value to or from a visible value shows a removal and an addition. A masked entry on one side is equal to a masked entry on the other side, and shows no marker, only when both hold the same value. Each masked occurrence is its own placeholder, so two masked entries on one side are never reported as duplicates. Masked values never produce a display name or a legend row. The report reveals nothing else about a masked value, so changing a secret shows only through these markers.
- A masked entry can carry a removed, added or unchanged marker, and it takes part in an order change like any other entry. `--show-sensitive` reveals the values and renders the collection as if nothing were sensitive.
- The element-less rule applies to masked collections too. A sensitive collection that is absent, `null` or `[]` on both sides, such as an unset sensitive block list on a create or delete, produces no row and no collection drift entry. A transition from a masked `[]` to masked elements stays visible as `(sensitive)`.

### Large collections

When element text is long, the collection moves to the large-value section. Its body lists one element per line in a `text` block, with the same ➖ and ➕ markers and a `🔀 order changed` line when the order changed.

- **Update:** each side is its own `text` block, labelled `Before:` and `After:`. A side with no elements uses the table placeholder: `-` when absent, `null`, or `[]` when empty. A side that is unknown as a whole shows `(known after apply)`, and a masked entry shows `(sensitive)` with its marker.
- **Create and delete:** the collection is one `text` block, labelled only by the attribute name, with no markers.
- **Summary:** the `Large values:` summary counts each added, removed or unknown element as one change, and a changed order as one more. A side that is unknown as a whole counts as one change, so such a collection never reads `0 changes`. For example, a list that gains one element, or a reordered list, reads `items (2 lines, 1 change)`.

### Natural index order

Numeric indices in visible attribute paths sort by their numeric value, so `rules[2]` comes before `rules[10]`. Nested indices sort segment by segment. Other path segments keep their ordinary text order.

### Collection drift

When a resource has drift in primitive collections, the drift section gets one entry for that resource. The entry lists every changed collection path, and each path shows its own added (➕) and removed (➖) occurrences and any order change:

```markdown
<details><summary>🌀 azuread_group <code>azuread_group.admins</code> — <code>👥 Platform Admins</code> — 2 changed collections: <code>members</code>, <code>owners</code></summary>

- <code>members</code>
  - ➕ <code>00000002-aaaa-4bbb-8ccc-000000000002</code>
- <code>owners</code>
  - 🔀 order changed: <code>00000007-aaaa-4bbb-8ccc-000000000007</code>, <code>00000008-aaaa-4bbb-8ccc-000000000008</code> → <code>00000008-aaaa-4bbb-8ccc-000000000008</code>, <code>00000007-aaaa-4bbb-8ccc-000000000007</code>

</details>
```

- Entries are never combined across resources, even when the same path changes the same way, because each resource's element changes depend on its own membership and order.
- A collection with unknown values is described as `unresolved: some values are known after apply`. A masked entry is listed at its position with the same ➖ or ➕ marker as in the attribute row, shown as `(sensitive)`. A collection that Terraform marks sensitive as a whole shows only `(sensitive)`.
- The heading shows the resource's display name after its address and counts changed collection paths, not members or indices. Elements that resolve show their names, and the entry gets its own identifier legend (see [Identity Resolution](#identity-resolution)).
- The `--drift all`, `--drift relevant` and `--drift none` options select collection entries in the same way as scalar entries.
- Scalar drift still groups across resources as described in the Drift Detected Section above.

## Name-Matched Object Lists (Feature 158)

Lists of nested objects are matched by their `name` attribute instead of by index, so inserting or removing an element no longer shows every later element as changed. See the [Name-Matched Object Lists specification](features/158-name-matched-object-lists/specification.md) for the acceptance criteria.

### Which lists are matched

A list is matched by name when every element on both sides is an object with a `name` that is known, not null, not empty, not sensitive on either side and unique within its side. Any other list keeps its indexed rows, for example a list with duplicate names or an unknown name. Each list is evaluated on its own, at any depth. Names are compared case-sensitively, so a renamed element (including a case-only rename) is one removal and one addition.

### Element groups in generic tables

Each shown element is a group inside the normal attribute table. A header row names the list and the element, with a change marker, and the element's rows follow, indented with `&emsp;&emsp;` per nesting level and named relative to the element. The `name` attribute is not repeated.

```markdown
| Attribute | Before | After |
| ----------- | -------- | ------- |
| 🔄 **http_listener** `app-argocd-http` |  |  |
| &emsp;&emsp;firewall_policy_id | - | WAF policy `🆔 wafpol-argocd` in … |
| ➕ **http_listener** `app-private-http` |  |  |
| &emsp;&emsp;host_name | - | `argocd.internal.example.com` |
| &emsp;&emsp;protocol | - | `Http` |
```

- **Added (➕) and removed (❌) elements** show every attribute that a created or deleted resource would show.
- **Changed elements (🔄)** show only their changed attributes. A parent whose only changes are in a nested list shows 🔄 and only the nested groups.
- **Unchanged elements** are hidden. With `--show-unchanged-values` they are shown with ⏺️ and all attributes, and changed elements also show their unchanged attributes.
- **Create and delete** group elements in the two-column table without change markers.
- **Order-only changes**: when a matched list keeps the same elements with identical content in a different order, the list shows one row with the element names and the `🔀 order changed` line. Order is not reported when any element was also added, removed or changed, because sets may re-sort after a content change.
- **Value rules are unchanged inside elements**: value formatting and icons, compact primitive collections, sensitive masking, known-after-apply placeholders, the case-only Azure ID filter, natural index order and the large-value section. A nested list that does not qualify keeps indexed rows inside its parent's group.

### Paths, summaries and drift

Outside the table, a matched element is identified in Terraform's key form, for example `http_listener["app-private-http"].host_name` in the large-value section and in drift entries. Quotes, backslashes and template sequences in names are escaped, and Markdown characters inside the key are neutralised.

The resource summary counts and names elements instead of indexed attributes, for example `2 🔧 🔄 http_listener <code>app-argocd-http</code>, ➕ http_listener <code>app-private-http</code>`. An added, removed or changed element counts once; a parent with only nested changes and the nested elements of an added or removed element are not counted separately. Attributes outside matched lists count as before. Drift matches elements by name, so adding or removing an element produces entries only for that element. The `--drift` options and the grouping of scalar drift work as before.

Resource-specific templates and parent-child child tables keep their own layouts; their summaries and drift paths follow name matching.

### Firewall policy rule collection groups

`azurerm_firewall_policy_rule_collection_group` uses a resource-specific template automatically. Group attributes (`name`, `priority`, `firewall_policy_id`) use the normal attribute table. Each shown rule collection then gets its own section:

```markdown
#### 🔄 Network rule collection `C-to-D` — priority `160`, `✅ Allow`

| Change | Rule | Protocols | Source | Destination | Ports | Description |
| --- | --- | --- | --- | --- | --- | --- |
| ➕ | `🆔 app-to-dns` | `📨 UDP` | `🆔 ipg-app` | `🌐 10.0.0.4` | `🔌 53` | - |
| 🔄 | `🆔 app-to-sql` | `🔗 TCP` | `🆔 ipg-app` | - `🆔 ipg-old-a`<br>+ `(known after apply: azurerm_ip_group.new_a)` | `🔌 1433` | - |

#### 🔄 Network rule collection `E-to-F` — priority `170` → `175`, `✅ Allow`

No rule changes.
```

- Collections are matched by name within their type and rules by name within their collection. Collections are ordered NAT, network, application (Azure Firewall processing order), then by ascending priority, then by name; rules are ordered by name.
- Columns: network rules show Protocols, Source, Destination, Ports and Description; application rules show Protocols (`type:port`), Source, Destination, TLS inspection and Description; NAT rules show Protocols, Source, Destination (address and ports), Translated and Description.
- Source merges addresses and IP groups. Destination merges every destination attribute of the rule type. Value kinds are marked: 🌐 address, 🆔 IP group (by resource name), plain FQDN, 📄 URL, 🏷️ FQDN tag, 📚 web category.
- A changed rule shows every column; changed cells list each before item with `-` and each after item with `+`. A changed attribute without its own column (for example `http_headers`) is appended to the Description cell.
- A value known only after apply shows the referenced resource where the configuration names it, for example `(known after apply: azurerm_ip_group.new_a)`, otherwise `(known after apply)`.
- Unchanged rules and collections are hidden unless `--show-unchanged-values` is set. Create and delete show all collections and rules without a Change column.
- If a collection or rule list cannot be matched by name (for example duplicate or unknown names), the resource falls back to the generic table.

### Unchanged items in resource-specific tables

On update and replace, the rule tables of `azurerm_firewall_network_rule_collection` and `azurerm_firewall_application_rule_collection`, NSG security rules, `azuredevops_variable_group` and `azuredevops_build_definition` variables, and inline or separate child rows in parent-child tables hide unchanged items by default and show them with `⏺️` only with `--show-unchanged-values`. For standalone rule and variable tables (`azurerm_firewall_*_rule_collection`, `azuredevops_variable_group`, `azuredevops_build_definition`), an empty table is omitted together with its heading. For parent-child tables (such as VNet subnets, route table routes, NSG security rules, DNS records, Azure AD group members, and Azure DevOps group/team members and administrators), when every child row is hidden on an updated or replaced parent, the child heading (`#### ...`) stays and renders `_{count} <item|items> unchanged._` (for example `_1 route unchanged._` or `_5 routes unchanged._`). Create and delete output is unchanged, and unchanged parents with only unchanged children remain omitted from resource changes. Azure AD group member counts in the summary still include hidden unchanged members.

## Future Considerations

The following features may be added in future versions:

- Additional resource-specific renderers based on user feedback
- `--list-renderers` CLI option to list built-in resource-specific renderers
