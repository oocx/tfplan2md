#!/usr/bin/env bash
# Verify the agent toolchain required on developer machines.
#
# These tools are NEVER required in CI: they exist to make interactive agent
# sessions cheaper (ast-grep, rtk) and to run the Code Reviewer role in a
# different model family (claude, gemini/agy). No GitHub workflow invokes this script.
#
# Usage:
#   scripts/agent-doctor.sh                    presence checks only
#   scripts/agent-doctor.sh --reviewer-smoke [--harness claude|gemini]
#                                              also send one tiny prompt through the exact
#                                              review invocation paired with the harness
#                                              that orchestrates (default: $WORKFLOW_HARNESS
#                                              or claude, which pairs with the gemini reviewer)
#
# Exit 0 when everything required is present (and the smoke test passed), 1 otherwise.
set -euo pipefail

SMOKE=0
HARNESS="${WORKFLOW_HARNESS:-claude}"
while [ $# -gt 0 ]; do
    case "$1" in
        --reviewer-smoke) SMOKE=1; shift ;;
        --harness)
            case "${2:-}" in claude|gemini) HARNESS="$2" ;;
                *) echo "--harness needs claude or gemini" >&2; exit 1 ;; esac
            shift 2 ;;
        -h|--help) sed -n '2,16p' "$0"; exit 0 ;;
        *) echo "unknown argument: $1 (see --help)" >&2; exit 1 ;;
    esac
done

# User-local and Homebrew tool directories are often added in interactive or
# login shell profiles. Non-login shells — including the ones agents run commands
# in — often do not source them, so tools appear missing when installed.
# shellcheck source=scripts/env-paths.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/env-paths.sh"

missing=0
warned=0

# Report a required tool. $1=command $2=what it is for $3=install hint
require() {
    local cmd=$1 purpose=$2 hint=$3
    if command -v "$cmd" >/dev/null 2>&1; then
        printf '  \033[32mok\033[0m    %-10s %s\n' "$cmd" "$(version_of "$cmd")"
    else
        printf '  \033[31mMISS\033[0m  %-10s %s\n' "$cmd" "$purpose"
        printf '        install: %s\n' "$hint"
        missing=$((missing + 1))
    fi
}

# Report an optional tool.
optional() {
    local cmd=$1 purpose=$2
    if command -v "$cmd" >/dev/null 2>&1; then
        printf '  \033[32mok\033[0m    %-10s %s\n' "$cmd" "$(version_of "$cmd")"
    else
        printf '  \033[33mskip\033[0m  %-10s %s (optional)\n' "$cmd" "$purpose"
        warned=$((warned + 1))
    fi
}

# Report a requirement satisfied by any one of several commands.
# $1=space-separated commands $2=what it is for $3=install hint
require_any() {
    local cmds=$1 purpose=$2 hint=$3 cmd
    for cmd in $cmds; do
        if command -v "$cmd" >/dev/null 2>&1; then
            printf '  \033[32mok\033[0m    %-10s %s\n' "$cmd" "$(version_of "$cmd")"
            return
        fi
    done
    printf '  \033[31mMISS\033[0m  %-10s %s\n' "${cmds// //}" "$purpose"
    printf '        install: %s\n' "$hint"
    missing=$((missing + 1))
}

version_of() {
    "$1" --version 2>/dev/null | head -1 | cut -c1-60 || echo "(version unknown)"
}

echo "Agent toolchain"
echo

require ast-grep "structural C# search" "scripts/setup-agent-tools.sh"
require rtk      "compresses command output" "scripts/setup-agent-tools.sh"

echo
echo "Cross-family Code Reviewer (scripts/code-review.sh)"
require     claude     "reviews when Gemini orchestrates" "https://docs.claude.com/claude-code"
require_any "gemini agy" "reviews when Claude orchestrates" "install the Gemini CLI or Antigravity CLI (agy)"

echo
echo "Already expected in this repo"
require jq  "state.json manipulation" "apt install jq"
require rg  "text search"             "apt install ripgrep"

echo
echo "Optional"
optional code2prompt "token-counted context bundles"
optional codex       "legacy Code Reviewer (scripts/codex-review.sh)"

# `sg` is util-linux's setgid binary on most Linux distributions. If a script
# ever calls `sg` expecting ast-grep, it silently runs the wrong program.
if command -v sg >/dev/null 2>&1 && ! sg --version 2>&1 | grep -qi 'ast-grep'; then
    echo
    printf '  \033[33mnote\033[0m  `sg` on this machine is %s, not ast-grep.\n' \
        "$(command -v sg)"
    echo '        Always invoke ast-grep by its full name.'
fi

if [ "${#ADDED_PATHS[@]}" -gt 0 ]; then
    echo
    printf '  \033[33mnote\033[0m  These tool directories were not on PATH in this non-login shell\n'
    echo '        and were added by this script:'
    for _added in "${ADDED_PATHS[@]}"; do
        echo "            $_added"
    done
    unset _added
fi

# Presence is not enough: 159's review CLI was installed, but the script called
# it with arguments it rejected, so every review fell back to the same family.
if [ "$SMOKE" = 1 ]; then
    echo
    echo "Reviewer smoke test"
    # pipefail (set above) makes the pipeline fail when code-review.sh does.
    if ! "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/code-review.sh" --self-test --orchestrator "$HARNESS" 2>&1 | sed 's/^/  /'; then
        printf '  \033[31mFAIL\033[0m  the cross-family review invocation does not work (see above)\n'
        missing=$((missing + 1))
    fi
fi

echo
if [ "$missing" -gt 0 ]; then
    echo "FAIL: $missing required check(s) failed. Run scripts/setup-agent-tools.sh"
    exit 1
fi

echo "OK: agent toolchain complete${warned:+ ($warned optional tool(s) absent)}"
