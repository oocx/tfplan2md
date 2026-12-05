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
#   scripts/code-review.sh --self-test [--reviewer ...]       one tiny prompt through the real invocation
#   scripts/code-review.sh --print-command [--reviewer ...]   print the reviewer argv, one per line (no network)
#
# Exit codes:
#   0  APPROVED (--self-test: the reviewer CLI answered with a parseable verdict)
#   1  REWORK (including a failed or unparseable review — never approval)
#   2  reviewer CLI unavailable or failed twice; caller should fall back to an isolated Code Reviewer subagent
#   3  reviewer CLI rejected its arguments — this script is misconfigured. Fix it; do not
#      fall back silently, or every later review degrades to the same family unnoticed.
set -euo pipefail
# shellcheck source=scripts/workflow-lib.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/workflow-lib.sh"

require_jq

REVIEWER=""
ORCHESTRATOR="${WORKFLOW_HARNESS:-claude}"
WORK_ITEM_ARG=""
MODE="review"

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
        --self-test)
            MODE="self-test"
            shift ;;
        --print-command)
            MODE="print-command"
            shift ;;
        -h|--help)
            sed -n '2,20p' "$0"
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

if [ "$MODE" = "review" ]; then
    DIR="${WORK_ITEM_ARG:-$(work_item_dir)}"
    [ -d "$DIR" ] || DIR="$REPO_ROOT/$DIR"
    [ -d "$DIR" ] || die "work item directory not found: ${WORK_ITEM_ARG:-}"
    DIR="$(cd "$DIR" && pwd -P)"
    # Read and advance the state of the work item under review, not whatever
    # the current branch resolves to.
    export WORK_ITEM_OVERRIDE="$DIR"

    if [ "$REVIEWER" = "codex" ]; then
        exec "$REPO_ROOT/scripts/codex-review.sh" "$DIR"
    fi
fi

case "$REVIEWER" in
    claude|gemini) ;;
    *) die "unsupported reviewer '$REVIEWER' (expected claude, gemini, or codex)" ;;
esac

ROLE_FILE="$ROLES_DIR/code-reviewer.md"
SCHEMA="$REPO_ROOT/.agents/codex-review-schema.json"
REPORT="${DIR:-.}/code-review.md"

BASE="origin/main"
git -C "$REPO_ROOT" rev-parse --verify --quiet "$BASE" >/dev/null || BASE="main"

# Outside a work item (self-test, print-command) there is no state.json to
# read escalation from, so use the role's declared effort or its tier default.
if [ "$MODE" = "review" ]; then
    EFFORT="$(resolve_effort code-reviewer "$REVIEWER")"
else
    EFFORT="$(role_effort code-reviewer)"
    [ -n "$EFFORT" ] || EFFORT="$(jq -r --arg t "$(role_tier code-reviewer)" --arg h "$REVIEWER" \
        '.tiers[$t].effort[$h] // empty' "$TIERS_JSON")"
fi

FALLBACK_NOTE="Record 'reviewer: same-family-fallback' in work-protocol.md AND as an open question
(scripts/wp-append.sh --question ...), or workflow-gate.sh work-protocol fails."

# GEMINI_REVIEW_BIN / the PATH decide which Gemini CLI runs; tests point it at a stub.
if [ "$REVIEWER" = "claude" ]; then
    MODEL="${CLAUDE_REVIEW_MODEL:-$(jq -r '.tiers.deep.claude' "$TIERS_JSON")}"
    REVIEWER_BIN="claude"
else
    MODEL="${GEMINI_REVIEW_MODEL:-$(jq -r '.tiers.deep.gemini' "$TIERS_JSON")}"
    REVIEWER_BIN="${GEMINI_REVIEW_BIN:-}"
    if [ -z "$REVIEWER_BIN" ]; then
        if command -v gemini >/dev/null 2>&1; then REVIEWER_BIN="gemini"; else REVIEWER_BIN="agy"; fi
    fi
fi

SCHEMA_COMPACT="$(jq -c . "$SCHEMA")"

# Fill REVIEW_CMD with the exact argv used for every call, so --print-command,
# --self-test and the real review cannot drift apart.
#
# agy: `--print`/`-p` take the prompt as their VALUE. Followed by another flag,
# agy swallows that flag as the prompt and exits with a usage error, which is
# how 159's review silently fell back to the same family. The prompt goes on
# stdin and agy runs non-interactively without --print. `--mode plan` denies
# writes and shell commands; the permissions allow-list re-admits read-only
# commands so the reviewer can still read the diff.
build_review_cmd() {
    case "$REVIEWER_BIN" in
        claude)
            REVIEW_CMD=(claude -p
                --model "$MODEL"
                --permission-mode plan
                --tools "Read,Glob,Grep,Bash"
                --disallowed-tools "Edit,Write,NotebookEdit"
                --no-session-persistence
                --output-format json
                --json-schema "$SCHEMA_COMPACT") ;;
        gemini)
            # Unverified: no gemini CLI on the machine this was last checked on.
            REVIEW_CMD=(gemini --model "$MODEL" --output-format json) ;;
        *)
            REVIEW_CMD=("$REVIEWER_BIN"
                --model "$MODEL"
                --mode plan
                --sandbox
                --settings '{"permissions":{"allow":["command(git diff)","command(git log)","command(git show)","command(git status)","command(git grep)","command(git ls-files)","command(git rev-parse)","command(ls)","command(cat)","command(head)","command(tail)","command(wc)"]}}'
                --print-timeout "${REVIEW_TIMEOUT:-1800s}"
                --output-format json
                --json-schema "$SCHEMA") ;;
    esac
    if [ -n "$EFFORT" ] && [ "$REVIEWER_BIN" != "gemini" ]; then
        REVIEW_CMD+=(--effort "$EFFORT")
    fi
}
build_review_cmd

if [ "$MODE" = "print-command" ]; then
    printf '%s\n' "${REVIEW_CMD[@]}"
    exit 0
fi

if ! command -v "$REVIEWER_BIN" >/dev/null 2>&1; then
    echo "$REVIEWER reviewer CLI ($REVIEWER_BIN) is not installed — fall back to an isolated Code Reviewer subagent." >&2
    echo "$FALLBACK_NOTE" >&2
    exit 2
fi

RAW_RESULT="$(mktemp)"
RESULT="$(mktemp)"
ERR_LOG="$(mktemp)"
trap 'rm -f "$RAW_RESULT" "$RESULT" "$ERR_LOG"' EXIT

build_prompt() {
    if [ "$MODE" = "self-test" ]; then
        echo 'This is a connectivity self-test. Do not read any files or run any commands.'
        echo 'Reply ONLY with this JSON object: {"verdict":"APPROVED","summary":"self-test","verification":"n/a","spec_compliance":"n/a","probed":"n/a","findings":[]}'
        return
    fi
    cat "$ROLE_FILE"
    cat <<EOF

---

Review the changes on this branch (git diff $BASE...HEAD). The full diff is
included at the end of this prompt.

The work item is at ${DIR#"$REPO_ROOT"/}. Read its specification (or analysis)
and design.md (for features) before reading the diff, and review against intent.

You are running in a read-only review pass: do not modify files or edit src/.
Read files with your file-reading tools. Shell access is limited to single,
read-only commands (git diff/log/show/status/grep/ls-files, ls, cat, head,
tail, wc). Pipes, '&&', 'cd' and any other command are denied, and a denied
command can end the review without a verdict.
Verify by reading the code, and by checking the evidence the Developer recorded
in work-protocol.md. If that evidence is missing, that is itself a finding.
No pull request or CI run exists yet: CI belongs to the Release Manager, so
never report missing CI as a finding.

Respond ONLY with a valid JSON object matching the required review schema.

## Diff under review

EOF
    # Embedded so the review does not depend on the reviewer being allowed to
    # run git: in agy print mode a denied shell command ends the turn without a
    # verdict (seen on the first real run after the --print fix).
    git -C "$REPO_ROOT" diff --stat "$BASE...HEAD"
    echo
    git -C "$REPO_ROOT" diff "$BASE...HEAD"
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

# Run from the repository root: the reviewer CLI treats its cwd as the workspace.
run_reviewer() {
    : > "$RAW_RESULT"
    : > "$RESULT"
    : > "$ERR_LOG"
    build_prompt | (cd "$REPO_ROOT" && "${REVIEW_CMD[@]}") > "$RAW_RESULT" 2> "$ERR_LOG"
}

# A usage error is deterministic: retrying repeats it, and exiting 2 would make
# the caller fall back to the same family as if the CLI were merely absent.
is_usage_error() {
    grep -qiE 'flag needs an argument|unknown (flag|setting|option|shorthand)|took "[^"]*" as its prompt|invalid (value|argument) .*for .*--|^Error: --|^Usage of ' "$ERR_LOG"
}

fail_misconfigured() {
    echo "$REVIEWER_BIN rejected its arguments — scripts/code-review.sh is misconfigured:" >&2
    head -20 "$ERR_LOG" | sed 's/^/    /' >&2
    echo "Fix the invocation (see --print-command); do not fall back silently." >&2
    exit 3
}

if [ "$MODE" = "self-test" ]; then
    echo "Self-test: $REVIEWER via $REVIEWER_BIN ($MODEL${EFFORT:+, effort: $EFFORT})..."
else
    echo "Reviewing ${DIR#"$REPO_ROOT"/} against $BASE using $REVIEWER via $REVIEWER_BIN ($MODEL${EFFORT:+, effort: $EFFORT})..."
fi

if ! run_reviewer; then
    is_usage_error && fail_misconfigured
    echo "$REVIEWER review failed; retrying once..." >&2
    head -10 "$ERR_LOG" | sed 's/^/    /' >&2
    if ! run_reviewer; then
        is_usage_error && fail_misconfigured
        echo "$REVIEWER review failed twice — fall back to an isolated Code Reviewer subagent." >&2
        head -10 "$ERR_LOG" | sed 's/^/    /' >&2
        echo "$FALLBACK_NOTE" >&2
        exit 2
    fi
fi

if [ "$MODE" = "self-test" ]; then
    if extract_review_json "$RAW_RESULT" "$RESULT"; then
        echo "ok: $REVIEWER_BIN answered with a parseable verdict."
        exit 0
    fi
    echo "FAIL: $REVIEWER_BIN ran but returned no parseable verdict:" >&2
    head -20 "$RAW_RESULT" >&2
    exit 1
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

# Cost as the reviewer CLI reported it (agy: usage.total_tokens, duration_seconds;
# claude: usage.*_tokens, duration_ms). Absent fields leave the cost unrecorded.
REVIEW_TOKENS="$(jq -r '
    if (.usage.total_tokens? // null) != null then .usage.total_tokens
    elif (.usage.input_tokens? // null) != null then
        ([.usage.input_tokens, .usage.output_tokens, .usage.cache_read_input_tokens, .usage.cache_creation_input_tokens] | map(. // 0) | add)
    else empty end' "$RAW_RESULT" 2>/dev/null || true)"
REVIEW_DURATION="$(jq -r '
    if (.duration_seconds? // null) != null then "\(.duration_seconds | floor)s"
    elif (.duration_ms? // null) != null then "\(.duration_ms / 1000 | floor)s"
    else empty end' "$RAW_RESULT" 2>/dev/null || true)"
COST_ARGS=()
[ -n "$REVIEW_TOKENS" ] && COST_ARGS+=(--tokens "$REVIEW_TOKENS")
[ -n "$REVIEW_DURATION" ] && COST_ARGS+=(--duration "$REVIEW_DURATION")
echo "Cost: ${REVIEW_TOKENS:-unknown} tokens, ${REVIEW_DURATION:-unknown duration}"

if [ "$(state_get '.stage')" = "code-reviewer" ]; then
    "$REPO_ROOT/scripts/wp-append.sh" \
        --role "Code Reviewer" \
        --summary "Reviewed against $BASE in $REVIEWER via $REVIEWER_BIN ($MODEL). Verdict: $VERDICT. $SEVERITIES" \
        --artifacts "${REPORT#"$REPO_ROOT"/}" \
        --problems "None" "${COST_ARGS[@]}" >/dev/null

    if [ "$VERDICT" = "REWORK" ]; then
        "$REPO_ROOT/scripts/wp-append.sh" --rework code-reviewer \
            --reason "code review returned REWORK" >/dev/null
    fi
else
    echo "note: stage is '$(state_get '.stage')', not code-reviewer — state not advanced." >&2
fi

[ "$VERDICT" = "APPROVED" ] && exit 0 || exit 1
