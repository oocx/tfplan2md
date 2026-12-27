#!/usr/bin/env bash
# Run the TUnit suite without the markdown-specific tests, for local 2.x work
# on feature/171-html-output (docs/features/171-html-output/workflow.md §1.2).
#
# While HTML output is built, markdown tests go red for reasons that do not
# block the next HTML change. They still run in CI on the draft PR on every
# push, and must be green before a pre-release. Run the full suite locally
# (--all) after a step that moves shared model code.
#
# Skipped: the MarkdownGeneration namespaces (rendering, snapshots, markdownlint,
# invariants), RenderTargets, markdown end-to-end and Docker tests, the CLI demo
# snapshot, and the provider classes that render markdown. Everything else runs:
# Architecture, CLI, Parsing, Platforms, CodeAnalysis, Diagnostics, Workflows,
# provider model tests, and every Reporting and HTML test as they are added.
#
# A markdown test that is missing from the lists below just runs, which is the
# harmless direction. The HtmlRenderer/ScreenshotGenerator test folders under
# src/tests/ have no project in src/tfplan2md.slnx, so there is nothing to skip.
#
# Usage:
#   scripts/test-2x.sh [--all] [--print-filter] [--timeout-seconds <n>] [dotnet-test-args...]
#
#   --all            run the whole TUnit project, markdown tests included
#   --print-filter   print the --treenode-filter expression and exit
#   --timeout-seconds <n>   passed to test-with-timeout.sh (default 1350)
#
# Extra arguments go to `dotnet test`, e.g. --no-build or --configuration Release.
# Exit codes are those of scripts/test-with-timeout.sh.
set -euo pipefail
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

# Namespaces skipped as a whole (TreeNodeFilter wildcards).
SKIP_NAMESPACES=(
    'Oocx.TfPlan2Md.Tests.MarkdownGeneration*'
    'Oocx.TfPlan2Md.TUnit.MarkdownGeneration*'
    'Oocx.TfPlan2Md.Tests.RenderTargets*'
    'Oocx.TfPlan2Md.TUnit.EndToEnd*'
    'Oocx.TfPlan2Md.TUnit.Docker*'
)

# Classes outside those namespaces whose assertions are all on markdown output.
# A class that mixes model and markdown tests is not listed and runs whole (the
# filter cannot skip single methods per class): FirewallPolicyRuleCollectionGroupTemplateTests
# (BuildIpGroupItem_*, ResolveLabels_*) and NsgMergedSecurityRuleRenderingTests (Build_*).
SKIP_CLASSES=(
    # CLI: the comprehensive-demo markdown snapshot
    CliComprehensiveDemoSnapshotTests
    # Providers: markdown rendering through MarkdownRenderer
    ExistingTablesUnchangedItemsTests
    MsGraphProviderDefaultSectionsTests
    MsGraphProviderSettingsRenderingTests
    AzApiBodyRendererCasingTests
    AzApiBodyRendererTests
    AzApiResourceRendererTests
    AzApiRoleAssignmentConditionRenderingTests
    AzApiUpdateResourceRendererTests
    AzureDevOpsBuildDefinitionTests
    AzureDevOpsVariableGroupTests
    AzureDevOpsVariableSensitivityTests
    MarkdownRendererFirewallTemplateTests
    RoleAssignmentConditionRenderingTests
)

# (!a)&(!b)&... for one TreeNodeFilter path segment.
none_of() {
    local out="" item
    for item in "$@"; do out+="${out:+&}(!$item)"; done
    printf '%s' "$out"
}

FILTER="/*/$(none_of "${SKIP_NAMESPACES[@]}")/$(none_of "${SKIP_CLASSES[@]}")/*"

ALL=0
TIMEOUT=1350
ARGS=()
while [ $# -gt 0 ]; do
    case "$1" in
        --all) ALL=1; shift ;;
        --print-filter) printf '%s\n' "$FILTER"; exit 0 ;;
        --timeout-seconds)
            [ $# -ge 2 ] || { echo "error: --timeout-seconds needs a value" >&2; exit 125; }
            TIMEOUT="$2"; shift 2 ;;
        -h|--help) sed -n '2,29p' "$0"; exit 0 ;;
        *) ARGS+=("$1"); shift ;;
    esac
done

CMD=(dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/)
if [ "$ALL" -eq 0 ]; then
    echo "INFO: 2.x run — markdown-specific tests skipped (scripts/test-2x.sh --print-filter; --all runs them)." >&2
    CMD+=(--treenode-filter "$FILTER")
fi

exec "$REPO_ROOT/scripts/test-with-timeout.sh" --timeout-seconds "$TIMEOUT" -- \
    "${CMD[@]}" ${ARGS[@]+"${ARGS[@]}"}
