#!/usr/bin/env bash
# Run the Code Reviewer role in Codex, in a different model family from the
# author, and turn its structured result into code-review.md plus a verdict.
#
# This is the only place Codex CLI flags live. A CLI change is a one-file fix.
#
# Usage:
#   scripts/codex-review.sh [--base <ref>] [--model <id>] [--report-only] [--report <file>] [work-item-dir]
#
#   --base <ref>     review <ref>...HEAD instead of origin/main...HEAD
#   --model <id>     codex model, instead of .agents/tiers.json → tiers.deep.codex
#   --report-only    write the report and print the verdict; never read or change
#                    state.json or work-protocol.md, never route REWORK (2.x branch)
#   --report <file>  where to write the report (default: <work-item-dir>/code-review.md)
#
# Exit codes:
#   0  APPROVED
#   1  REWORK, already routed back to the Developer (only after a real verdict);
#      with --report-only: REWORK, nothing routed
#   4  invalid arguments (unknown flag, missing value, --base not an ancestor of
#      HEAD, unwritable report path); no review ran
#   2  codex unavailable, or failed / returned no parseable verdict twice;
#      caller should fall back to a Claude reviewer
set -euo pipefail
_script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/env-paths.sh
. "$_script_dir/env-paths.sh"
# shellcheck source=scripts/workflow-lib.sh
. "$_script_dir/workflow-lib.sh"

require_jq

ROLE_FILE="$ROLES_DIR/code-reviewer.md"
SCHEMA="$REPO_ROOT/.agents/codex-review-schema.json"

BASE="" MODEL="" REPORT="" REPORT_ONLY=0 WORK_ITEM_ARG=""
while [ $# -gt 0 ]; do
    case "$1" in
        --base)
            require_option_value --base $# "${2:-}"
            BASE="$2"; shift 2 ;;
        --model)
            require_option_value --model $# "${2:-}"
            MODEL="$2"; shift 2 ;;
        --report)
            require_option_value --report $# "${2:-}"
            REPORT="$2"; shift 2 ;;
        --report-only)
            REPORT_ONLY=1; shift ;;
        -h|--help)
            sed -n '2,26p' "$0"; exit 0 ;;
        -*)
            usage_die "unknown argument: $1" ;;
        *)
            [ -z "$WORK_ITEM_ARG" ] || usage_die "unexpected extra argument: $1"
            WORK_ITEM_ARG="$1"; shift ;;
    esac
done

DIR="${WORK_ITEM_ARG:-$(work_item_dir)}" || usage_die "no work item for this branch; pass its directory"
[ -d "$DIR" ] || DIR="$REPO_ROOT/$DIR"
[ -d "$DIR" ] || usage_die "work item directory not found: ${WORK_ITEM_ARG:-}"
DIR="$(cd "$DIR" && pwd -P)"
REPORT="${REPORT:-$DIR/code-review.md}"
check_report_writable "$REPORT"

if [ -n "$BASE" ]; then
    check_review_base "$BASE"
else
    BASE="origin/main"
    git -C "$REPO_ROOT" rev-parse --verify --quiet "$BASE" >/dev/null || BASE="main"
fi

# Always pass -m: without it codex falls back to the local default model
# (~/.codex/config.toml), which may be the quota-heavy one.
MODEL="${MODEL:-$(jq -r '.tiers.deep.codex' "$TIERS_JSON")}"

if ! command -v codex >/dev/null 2>&1; then
    echo "codex is not installed — falling back to a Claude reviewer." >&2
    echo "Record 'reviewer: claude-fallback' in work-protocol.md." >&2
    exit 2
fi

RESULT="$(mktemp)"
trap 'rm -f "$RESULT"' EXIT

# `codex exec review` refuses a custom prompt alongside --base, so the role file
# could not be used with it. Plain `codex exec` takes both the instructions and
# the diff range, and accepts --sandbox: read-only means the reviewer physically
# cannot modify the code it is reviewing, which turns the role's "never edit
# src/" boundary from an instruction into a guarantee.
#
# The role file is piped in rather than passed as an argument, so it is not
# subject to argv length limits. Codex reads AGENTS.md from the repository
# itself, so project conventions need not be repeated here.
# The staged workflow's evidence rules (work-protocol.md, design.md, no CI yet)
# do not hold for a --report-only review of the long-lived 2.x branch.
review_context() {
    if [ "$REPORT_ONLY" -eq 1 ]; then
        cat <<EOF
The work item is at ${DIR#"$REPO_ROOT"/}. It does not use the staged workflow:
there is no state.json, design.md or per-stage work-protocol evidence, so never
report their absence. Read its specification.md and architecture.md (and
decisions.md for recent decisions) before reading the diff, and review against
intent. Review only the commits in the range above, not the whole branch.

You are running in a read-only sandbox: you cannot modify files, and you cannot
run the test suite. Verify by reading the code. CI runs on the draft pull request
and is not part of this review, so never report missing CI as a finding.
EOF
    else
        cat <<EOF
The work item is at ${DIR#"$REPO_ROOT"/}. Read its specification (or analysis)
and design.md (for features) before reading the diff, and review against intent.

You are running in a read-only sandbox: you cannot modify files, and you cannot
run the test suite. Verify by reading the code, and by checking the evidence the
Developer recorded in work-protocol.md. If that evidence is missing, that is itself
a finding. No pull request or CI run exists yet: CI belongs to the Release Manager,
so never report missing CI as a finding.
EOF
    fi
}

run_codex() {
    {
        cat "$ROLE_FILE"
        cat <<EOF

---

Review the changes on this branch. The diff under review is:

    git diff $BASE...HEAD

EOF
        review_context
        cat <<EOF

Respond only with the JSON object described by the output schema.
EOF
    } | codex exec \
            -C "$REPO_ROOT" \
            -m "$MODEL" \
            --sandbox read-only \
            --output-schema "$SCHEMA" \
            --output-last-message "$RESULT" \
            - >/dev/null
}

echo "Reviewing ${DIR#"$REPO_ROOT"/} against $BASE using codex ($MODEL)..."

# An unparseable answer is retried like a failed run and never reported as
# REWORK: exit 1 tells the caller the item was already routed to the Developer.
codex_verdict() { run_codex && jq -e '.verdict' "$RESULT" >/dev/null 2>&1; }

if ! codex_verdict; then
    echo "codex review produced no verdict; retrying once..." >&2
    if ! codex_verdict; then
        echo "codex review produced no verdict twice — fall back to a Claude reviewer." >&2
        head -20 "$RESULT" 2>/dev/null | sed 's/^/    /' >&2
        echo "Record 'reviewer: claude-fallback' in work-protocol.md." >&2
        exit 2
    fi
fi

REPORT_ARGS=()
[ "$REPORT_ONLY" -eq 0 ] || REPORT_ARGS+=(--report-only)
"$REPO_ROOT/scripts/review-report.sh" --result "$RESULT" --report "$REPORT" \
    --reviewer "codex ($MODEL)" --base "$BASE" --via "codex ($MODEL)" --title "$(basename "$DIR")" ${REPORT_ARGS[@]+"${REPORT_ARGS[@]}"}
