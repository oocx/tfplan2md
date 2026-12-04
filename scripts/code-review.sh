#!/usr/bin/env bash
# Run the Code Reviewer role in a different model family from the orchestrator/implementer,
# and turn its structured result into code-review.md plus a verdict.
#
# Cross-family pairing (configured in .agents/tiers.json):
#   - When Gemini orchestrates/implements -> Claude Opus reviews via `claude` CLI
#   - When Claude orchestrates/implements -> Gemini Neon reviews via `gemini` or `agy` CLI
#   - Explicit `--reviewer codex` delegates to scripts/codex-review.sh
#
# Usage:
#   scripts/code-review.sh [--reviewer claude|gemini|codex] [--orchestrator claude|gemini] [work-item-dir]
#
# Exit codes:
#   0  APPROVED
#   1  REWORK (including a failed or unparseable review — never approval)
#   2  reviewer CLI unavailable or failed twice; caller should fall back to an isolated Code Reviewer subagent
set -euo pipefail
# shellcheck source=scripts/workflow-lib.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/workflow-lib.sh"

require_jq

REVIEWER=""
ORCHESTRATOR="${WORKFLOW_HARNESS:-claude}"
WORK_ITEM_ARG=""

while [ $# -gt 0 ]; do
    case "$1" in
        --reviewer)
            [ $# -ge 2 ] || die "--reviewer needs claude, gemini, or codex"
            REVIEWER="$2"
            shift 2 ;;
        --orchestrator)
            [ $# -ge 2 ] || die "--orchestrator needs claude or gemini"
            ORCHESTRATOR="$2"
            shift 2 ;;
        -h|--help)
            sed -n '2,16p' "$0"
            exit 0 ;;
        -*)
            die "unknown argument: $1" ;;
        *)
            [ -z "$WORK_ITEM_ARG" ] || die "unexpected extra argument: $1"
            WORK_ITEM_ARG="$1"
            shift ;;
    esac
done

if [ -z "$REVIEWER" ]; then
    REVIEWER="$(resolve_reviewer_harness "$ORCHESTRATOR")"
fi

DIR="${WORK_ITEM_ARG:-$(work_item_dir)}"
[ -d "$DIR" ] || DIR="$REPO_ROOT/$DIR"
[ -d "$DIR" ] || die "work item directory not found: ${WORK_ITEM_ARG:-}"

if [ "$REVIEWER" = "codex" ]; then
    exec "$REPO_ROOT/scripts/codex-review.sh" "$DIR"
fi

case "$REVIEWER" in
    claude|gemini) ;;
    *) die "unsupported reviewer '$REVIEWER' (expected claude, gemini, or codex)" ;;
esac

ROLE_FILE="$ROLES_DIR/code-reviewer.md"
SCHEMA="$REPO_ROOT/.agents/codex-review-schema.json"
REPORT="$DIR/code-review.md"

BASE="origin/main"
git -C "$REPO_ROOT" rev-parse --verify --quiet "$BASE" >/dev/null || BASE="main"

EFFORT="$(resolve_effort code-reviewer "$REVIEWER")"
if [ "$REVIEWER" = "claude" ]; then
    MODEL="${CLAUDE_REVIEW_MODEL:-$(jq -r '.tiers.deep.claude' "$TIERS_JSON")}"
    if ! command -v claude >/dev/null 2>&1; then
        echo "claude CLI is not installed — falling back to an isolated Code Reviewer subagent." >&2
        echo "Record 'reviewer: same-family-fallback' in work-protocol.md." >&2
        exit 2
    fi
else
    MODEL="${GEMINI_REVIEW_MODEL:-$(jq -r '.tiers.deep.gemini' "$TIERS_JSON")}"
    GEMINI_BIN=""
    if command -v gemini >/dev/null 2>&1; then
        GEMINI_BIN="gemini"
    elif command -v agy >/dev/null 2>&1; then
        GEMINI_BIN="agy"
    else
        echo "neither gemini nor agy CLI is installed — falling back to an isolated Code Reviewer subagent." >&2
        echo "Record 'reviewer: same-family-fallback' in work-protocol.md." >&2
        exit 2
    fi
fi

RAW_RESULT="$(mktemp)"
RESULT="$(mktemp)"
trap 'rm -f "$RAW_RESULT" "$RESULT"' EXIT

build_prompt() {
    cat "$ROLE_FILE"
    cat <<EOF

---

Review the changes on this branch. The diff under review is:

    git diff $BASE...HEAD

The work item is at ${DIR#"$REPO_ROOT"/}. Read its specification (or analysis)
and design.md (for features) before reading the diff, and review against intent.

You are running in a read-only review pass: do not modify files or edit src/.
Verify by reading the code, and by checking the evidence the Developer recorded
in work-protocol.md. If that evidence is missing, that is itself a finding.
No pull request or CI run exists yet: CI belongs to the Release Manager, so
never report missing CI as a finding.

Respond ONLY with a valid JSON object matching the required review schema.
EOF
}

extract_review_json() {
    local src="$1" dest="$2"
    if [ ! -s "$src" ]; then
        return 1
    fi

    # Extract structured output across CLI envelope formats (.structured_output,
    # root object, .result JSON string, or .response JSON string).
    if jq -e '
        if type == "object" and (.structured_output | type == "object") and (.structured_output.verdict? != null) then
            .structured_output
        elif type == "object" and (.verdict? != null) then
            .
        elif type == "object" and (.result? | type == "string") then
            (.result | fromjson? // empty)
        elif type == "object" and (.response? | type == "string") then
            (.response | fromjson? // empty)
        else
            empty
        end
        | select(type == "object" and (.verdict? != null))
    ' "$src" > "$dest" 2>/dev/null && [ -s "$dest" ]; then
        return 0
    fi

    return 1
}

run_reviewer() {
    local schema_compact
    schema_compact="$(jq -c . "$SCHEMA")"
    : > "$RAW_RESULT"
    : > "$RESULT"

    if [ "$REVIEWER" = "claude" ]; then
        local claude_args=(
            -p
            --model "$MODEL"
            --permission-mode plan
            --tools "Read,Glob,Grep,Bash"
            --disallowed-tools "Edit,Write,NotebookEdit"
            --no-session-persistence
            --output-format json
            --json-schema "$schema_compact"
        )
        [ -n "$EFFORT" ] && claude_args+=(--effort "$EFFORT")
        build_prompt | claude "${claude_args[@]}" > "$RAW_RESULT"
    elif [ "$GEMINI_BIN" = "gemini" ]; then
        build_prompt | gemini \
            --model "$MODEL" \
            --output-format json \
            > "$RAW_RESULT"
    else
        local agy_args=(
            --print
            --model "$MODEL"
            --mode plan
            --sandbox
            --output-format json
            --json-schema "$SCHEMA"
        )
        [ -n "$EFFORT" ] && agy_args+=(--effort "$EFFORT")
        build_prompt | agy "${agy_args[@]}" > "$RAW_RESULT"
    fi
}

echo "Reviewing ${DIR#"$REPO_ROOT"/} against $BASE using $REVIEWER ($MODEL${EFFORT:+, effort: $EFFORT})..."

if ! run_reviewer; then
    echo "$REVIEWER review failed; retrying once..." >&2
    if ! run_reviewer; then
        echo "$REVIEWER review failed twice — fall back to an isolated Code Reviewer subagent." >&2
        echo "Record 'reviewer: same-family-fallback' in work-protocol.md." >&2
        exit 2
    fi
fi

if ! extract_review_json "$RAW_RESULT" "$RESULT"; then
    echo "$REVIEWER returned no parseable verdict — treating as REWORK." >&2
    echo "Raw output:" >&2
    head -40 "$RAW_RESULT" >&2
    exit 1
fi

VERDICT="$(jq -r '.verdict' "$RESULT")"
BLOCKERS="$(jq '[(.findings // [])[] | select(.severity == "Blocker")] | length' "$RESULT")"

if [ "$VERDICT" = "APPROVED" ] && [ "$BLOCKERS" -gt 0 ]; then
    echo "warning: verdict was APPROVED with $BLOCKERS blocker(s); overriding to REWORK." >&2
    VERDICT="REWORK"
fi

# Reviewer prose regularly contains tokens like <slug> or <T>, which
# markdownlint reads as inline HTML and rejects.
md_escape() { sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g'; }

{
    echo "# Code Review: $(basename "$DIR")"
    echo
    echo "**Reviewer:** $REVIEWER ($MODEL) · **Base:** \`$BASE\` · **Date:** $(date +%Y-%m-%d)"
    echo
    echo "## Summary"
    echo
    jq -r '.summary // ""' "$RESULT" | md_escape
    for section in verification spec_compliance probed; do
        value="$(jq -r --arg s "$section" '.[$s] // empty' "$RESULT")"
        [ -n "$value" ] || continue
        case "$section" in
            verification)     echo; echo "## Verification Results" ;;
            spec_compliance)  echo; echo "## Specification Compliance" ;;
            probed)           echo; echo "## What I Tried To Break" ;;
        esac
        echo
        echo "$value" | md_escape
    done
    echo
    echo "## Issues Found"
    if [ "$(jq '(.findings // []) | length' "$RESULT")" -eq 0 ]; then
        echo
        echo "None."
    else
        for sev in Blocker Major Minor Suggestion; do
            count="$(jq --arg s "$sev" '[(.findings // [])[] | select(.severity == $s)] | length' "$RESULT")"
            [ "$count" -gt 0 ] || continue
            echo
            echo "### ${sev}s"
            echo
            jq -r --arg s "$sev" '
                (.findings // [])[] | select(.severity == $s)
                | "- **\(.title)**"
                  + (if .file then " — `\(.file)\(if .line then ":\(.line)" else "" end)`" else "" end)
                  + "\n  \(.detail)"
            ' "$RESULT" | md_escape
        done
    fi
    echo
    echo "## Decision"
    echo
    echo "\`VERDICT: $VERDICT\`"
} > "$REPORT"

echo "Wrote ${REPORT#"$REPO_ROOT"/}"
SEVERITIES="$(jq -r '"Findings: " + ([(.findings // [])[] | .severity] | group_by(.) | map("\(length) \(.[0])") | join(", ") // "none")' "$RESULT")"
echo "$SEVERITIES"
echo "VERDICT: $VERDICT"

if [ "$(state_get '.stage')" = "code-reviewer" ]; then
    "$REPO_ROOT/scripts/wp-append.sh" \
        --role "Code Reviewer" \
        --summary "Reviewed against $BASE in $REVIEWER ($MODEL). Verdict: $VERDICT. $SEVERITIES" \
        --artifacts "${REPORT#"$REPO_ROOT"/}" \
        --problems "None" >/dev/null

    if [ "$VERDICT" = "REWORK" ]; then
        "$REPO_ROOT/scripts/wp-append.sh" --rework code-reviewer \
            --reason "code review returned REWORK" >/dev/null
    fi
else
    echo "note: stage is '$(state_get '.stage')', not code-reviewer — state not advanced." >&2
fi

[ "$VERDICT" = "APPROVED" ] && exit 0 || exit 1
