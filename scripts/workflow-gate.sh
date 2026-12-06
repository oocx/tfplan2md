#!/usr/bin/env bash
# Evaluate workflow gates and completeness checks.
#
# These are the deterministic guarantees of the workflow: they hold whether or
# not a harness hook fired, and whether or not a role remembered to check.
#
# Usage:
#   scripts/workflow-gate.sh work-protocol   required roles have logged entries
#   scripts/workflow-gate.sh gates           every required gate is decided
#   scripts/workflow-gate.sh uat             does the diff warrant UAT?
#   scripts/workflow-gate.sh preflight       workflow/agent checks & artifact freshness
#   scripts/workflow-gate.sh release-notes   the work item has release-notes.md
#   scripts/workflow-gate.sh status          all gates and open questions
#   scripts/workflow-gate.sh all             every check (used before release)
set -euo pipefail
# shellcheck source=scripts/workflow-lib.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/workflow-lib.sh"

require_jq

CHECK="${1:-all}"
TYPE="$(workflow_type_from_branch)"
DIR="$(work_item_dir)"
REL_DIR="${DIR#"$REPO_ROOT"/}"
WP="$DIR/work-protocol.md"

fail=0

# Work items created on or after this date must have a Cost line on every
# work-protocol entry (see check_work_protocol).
COST_REQUIRED_SINCE="2026-12-06"

check_work_protocol() {
    echo "Work protocol: $REL_DIR/work-protocol.md"
    if [ ! -f "$WP" ]; then
        echo "  FAIL: file does not exist"
        fail=1
        return
    fi

    local stages missing=()
    stages="$(jq -r --arg t "$TYPE" '.types[$t].gate_blocking_stages[]' "$WORKFLOW_JSON")"

    while IFS= read -r stage; do
        [ -n "$stage" ] || continue
        local name
        name="$(role_name "$stage")"
        # Match a heading for the role, tolerating a parenthesised suffix such
        # as "### Workflow Engineer (phase 2)".
        if grep -qiE "^#{2,4}[[:space:]]+${name}([[:space:]]*\(.*\))?[[:space:]]*$" "$WP"; then
            printf '  ok    %s\n' "$name"
        else
            printf '  MISS  %s\n' "$name"
            missing+=("$name")
        fi
    done <<< "$stages"

    if [ ${#missing[@]} -gt 0 ]; then
        echo
        echo "  FAIL: ${#missing[@]} required role(s) have no work-protocol entry."
        echo "  A release cannot proceed until every required role has logged its work."
        fail=1
    fi

    # Every entry carries a cost line, measured or "unavailable (reason)". On
    # feature 163 five roles had none, so the retrospective could not state the
    # total. Enforced for work items created on or after COST_REQUIRED_SINCE, so
    # items already in flight when this check landed are not blocked.
    local created
    created="$(sed -n 's/^\*\*Created:\*\*[[:space:]]*\([0-9-]*\).*/\1/p' "$WP" | head -1)"
    if [ -n "$created" ] && [[ ! "$created" < "$COST_REQUIRED_SINCE" ]]; then
        local uncosted
        uncosted="$(awk '
            /^### / { if (name != "" && !cost) print name; name = substr($0, 5); cost = 0; next }
            /^- \*\*Cost:\*\*/ { cost = 1 }
            END { if (name != "" && !cost) print name }' "$WP")"
        if [ -n "$uncosted" ]; then
            echo
            echo "  FAIL: work-protocol entries without a Cost line:"
            printf '    %s\n' "$uncosted"
            echo "  The driver records it right after each stage returns:"
            echo "    scripts/wp-append.sh --tokens <n> --duration <d>"
            echo "    scripts/wp-append.sh --cost-unavailable \"<why>\""
            fail=1
        else
            printf '  ok    every entry has a Cost line\n'
        fi
    fi

    # A same-family review is allowed, but never silently: feature 159 ran both
    # reviews in the implementer's family because of a script defect, and only a
    # retrospective noticed. Requiring an open question surfaces it at the next gate
    # and in the PR description.
    # Match the marker the driver records on the Problems line (run-workflow:
    # --problems "reviewer: same-family-fallback"), not prose that mentions it.
    if grep -qiE '^- \*\*Problems Encountered:\*\*.*reviewer:[[:space:]]*same-family-fallback' "$WP"; then
        if [ "$(state_get '[.open_questions[]? | select((.q + " " + .assumed) | test("same-family|cross-family"; "i"))] | length')" -gt 0 ]; then
            printf '  ok    same-family review fallback is recorded as an open question\n'
        else
            echo
            echo "  FAIL: work-protocol.md records a same-family-fallback review, but state.json has"
            echo "  no open question about it. Record why the cross-family reviewer did not run:"
            echo "    scripts/wp-append.sh --question \"Code review ran same-family: <why>\" --assumed \"...\""
            fail=1
        fi
    fi
}

check_uat() {
    echo "UAT trigger:"

    # Whether a type has a UAT gate is declared, not inferred. Inferring it from
    # "does this type schedule uat-tester" exempted website work — the one type
    # whose whole purpose is user-visible change — while correctly exempting
    # internal tooling that only incidentally touches a user-visible path.
    local gate_after
    gate_after="$(jq -r --arg t "$TYPE" '.types[$t].uat_gate_after // "null"' "$WORKFLOW_JSON")"
    if [ "$gate_after" = "null" ]; then
        echo "  not applicable — the '$TYPE' workflow has no UAT gate"
        return 1
    fi

    if uat_required; then
        echo "  REQUIRED — the diff touches user-visible output:"
        local pattern base
        pattern="$(jq -r '.uat_trigger_paths' "$WORKFLOW_JSON")"
        base="origin/main"
        git -C "$REPO_ROOT" rev-parse --verify --quiet "$base" >/dev/null || base="main"
        git -C "$REPO_ROOT" diff --name-only "$base...HEAD" | grep -E "$pattern" | sed 's/^/    /'
        return 0
    fi
    echo "  not required — no user-visible output changed"
    return 1
}

check_gates() {
    echo "Gates:"
    local unresolved=0
    while IFS=$'\t' read -r name value; do
        case "$value" in
            pending|rework|required)
                printf '  BLOCK %-6s %s\n' "$name" "$value"
                unresolved=$((unresolved + 1)) ;;
            *)
                printf '  ok    %-6s %s\n' "$name" "$value" ;;
        esac
    done < <(state_get '.gates | to_entries[] | "\(.key)\t\(.value)"')

    if [ "$unresolved" -gt 0 ]; then
        echo
        echo "  FAIL: $unresolved gate(s) still awaiting a decision."
        fail=1
    fi
}

check_status() {
    echo "State: $REL_DIR/state.json"
    printf '  stage : %s\n' "$(state_get '.stage')"
    printf '  status: %s\n' "$(state_get '.status')"
    echo "  gates :"
    state_get '.gates | to_entries[] | "    \(.key): \(.value)"'
    local n
    n="$(state_get '.open_questions | length')"
    if [ "$n" -gt 0 ]; then
        echo "  open questions ($n):"
        state_get '.open_questions[] | "    - \(if .visible == true then "[visible] " else "" end)\(.q)\n      assumed: \(.assumed)"'
    else
        echo "  open questions: none"
    fi
    n="$(state_get '.accepted_findings // [] | length')"
    if [ "$n" -gt 0 ]; then
        echo "  accepted review findings ($n):"
        state_get '.accepted_findings[] | "    - \(.finding)\n      follow-up: \(.follow_up)"'
    fi
    local a
    a="$(state_get '.attempts | length')"
    if [ "$a" -gt 0 ]; then
        echo "  rework:"
        state_get '.attempts | to_entries[] | "    \(.key): \(.value) rework(s)"'
    fi
}

# PR Validation requires release-notes.md in every changed work item folder,
# workflow items included. Checked here so a missing file stops the release
# before the PR, not one CI round later (160).
check_release_notes() {
    echo "Release notes:"
    if [ -f "$DIR/release-notes.md" ]; then
        echo "  ok    $REL_DIR/release-notes.md"
    else
        echo "  FAIL  $REL_DIR/release-notes.md is missing (PR Validation requires it)" >&2
        fail=1
    fi
}

check_preflight() {
    echo "Pre-flight:"
    local base changed wf_pattern
    base="origin/main"
    git -C "$REPO_ROOT" rev-parse --verify --quiet "$base" >/dev/null || base="main"
    changed="$({
        git -C "$REPO_ROOT" diff --name-only "$base...HEAD" 2>/dev/null || true
        git -C "$REPO_ROOT" diff --name-only 2>/dev/null || true
        git -C "$REPO_ROOT" diff --cached --name-only 2>/dev/null || true
        git -C "$REPO_ROOT" ls-files --others --exclude-standard 2>/dev/null || true
    } | sort -u)"

    wf_pattern="$(jq -r '.workflow_tooling_paths' "$WORKFLOW_JSON")"
    if printf '%s\n' "$changed" | grep -qE "$wf_pattern"; then
        echo "  workflow/agent changes detected — running validation checks:"
        if [ -x "$REPO_ROOT/scripts/render-workflow-diagram.py" ]; then
            (cd "$REPO_ROOT" && scripts/render-workflow-diagram.py --check) || fail=1
        fi
        if [ -x "$REPO_ROOT/scripts/validate-agents.py" ]; then
            (cd "$REPO_ROOT" && scripts/validate-agents.py) || fail=1
        fi
        if [ -x "$REPO_ROOT/scripts/sync-agent-config.sh" ]; then
            (cd "$REPO_ROOT" && scripts/sync-agent-config.sh --check) || fail=1
        fi
        if [ "${WORKFLOW_GATE_SKIP_DRIVER_TEST:-0}" != "1" ] && [ -x "$REPO_ROOT/scripts/test-workflow-driver.sh" ]; then
            (cd "$REPO_ROOT" && scripts/test-workflow-driver.sh) || fail=1
        fi
        if [ "${WORKFLOW_GATE_SKIP_DRIVER_TEST:-0}" != "1" ] && [ -x "$REPO_ROOT/scripts/test-review-tooling.sh" ]; then
            (cd "$REPO_ROOT" && scripts/test-review-tooling.sh) || fail=1
        fi
    else
        echo "  ok    no workflow/agent file changes"
    fi

    if uat_required && printf '%s\n' "$changed" | grep -qE '^(src/|examples/)'; then
        echo "  UAT trigger paths changed — checking artifacts/*.md freshness:"
        if [ -f "$REPO_ROOT/scripts/uat-helpers.sh" ] && [ -f "$REPO_ROOT/scripts/generate-demo-artifacts.sh" ]; then
            if ! (
                cd "$REPO_ROOT"
                log_info() { printf '  ok    %s\n' "$*"; }
                log_warn() { printf '  warn  %s\n' "$*"; }
                log_error() { printf '  FAIL  %s\n' "$*" >&2; }
                # shellcheck source=scripts/uat-helpers.sh
                . "$REPO_ROOT/scripts/uat-helpers.sh"
                rc=0
                while IFS= read -r artifact; do
                    [ -n "$artifact" ] || continue
                    if [ -f "$artifact" ]; then
                        check_artifact_freshness "$artifact" || rc=1
                    fi
                done < <(grep -oE 'artifacts/[A-Za-z0-9_.-]+\.md' "$REPO_ROOT/scripts/generate-demo-artifacts.sh" | sort -u)
                if [ -f "$REL_DIR/uat-plan.md" ]; then
                    check_artifact_freshness "$REL_DIR/uat-plan.md" || rc=1
                fi
                exit "$rc"
            ); then
                fail=1
            fi
        fi
    else
        echo "  ok    no UAT trigger paths changed"
    fi
}

case "$CHECK" in
    work-protocol) check_work_protocol ;;
    uat)           check_uat; exit $? ;;
    preflight)     check_preflight ;;
    release-notes) check_release_notes ;;
    status)        check_status ;;
    gates)         check_gates ;;
    all)           check_status; echo; check_gates; echo; check_work_protocol; echo; check_uat || true; echo; check_release_notes; echo; check_preflight ;;
    *)             die "unknown check: $CHECK (expected work-protocol, gates, uat, preflight, release-notes, status or all)" ;;
esac

exit "$fail"
