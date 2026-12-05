#!/usr/bin/env bash
# Run the Code Reviewer role in Codex, in a different model family from the
# author, and turn its structured result into code-review.md plus a verdict.
#
# This is the only place Codex CLI flags live. A CLI change is a one-file fix.
#
# Usage:
#   scripts/codex-review.sh [work-item-dir]
#
# Exit codes:
#   0  APPROVED
#   1  REWORK, already routed back to the Developer (only after a real verdict)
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

DIR="${1:-$(work_item_dir)}"
[ -d "$DIR" ] || DIR="$REPO_ROOT/$DIR"
[ -d "$DIR" ] || die "work item directory not found: ${1:-}"
REPORT="$DIR/code-review.md"

BASE="origin/main"
git -C "$REPO_ROOT" rev-parse --verify --quiet "$BASE" >/dev/null || BASE="main"

MODEL="$(jq -r '.tiers.deep.codex' "$TIERS_JSON")"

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
run_codex() {
    {
        cat "$ROLE_FILE"
        cat <<EOF

---

Review the changes on this branch. The diff under review is:

    git diff $BASE...HEAD

The work item is at ${DIR#"$REPO_ROOT"/}. Read its specification (or analysis)
and design.md (for features) before reading the diff, and review against intent.

You are running in a read-only sandbox: you cannot modify files, and you cannot
run the test suite. Verify by reading the code, and by checking the evidence the
Developer recorded in work-protocol.md. If that evidence is missing, that is itself
a finding. No pull request or CI run exists yet: CI belongs to the Release Manager,
so never report missing CI as a finding.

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

"$REPO_ROOT/scripts/review-report.sh" --result "$RESULT" --report "$REPORT" \
    --reviewer "codex ($MODEL)" --base "$BASE" --via "codex ($MODEL)"
