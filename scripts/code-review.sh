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
#   scripts/code-review.sh [--reviewer claude|gemini|codex] [--orchestrator claude|gemini]
#                          [--base <ref>] [--model <id>] [--report-only] [--report <file>] [work-item-dir]
#   scripts/code-review.sh --self-test [--reviewer ...]       one tiny prompt through the real invocation
#   scripts/code-review.sh --print-command [--reviewer ...]   print the reviewer argv, one per line (no network)
#
#   --base <ref>     review <ref>...HEAD instead of origin/main...HEAD
#   --model <id>     reviewer model (claude --model / agy --model / codex -m), instead of
#                    .agents/tiers.json → tiers.deep.<reviewer> or *_REVIEW_MODEL
#   --report-only    write the report and print the verdict; never read or change
#                    state.json or work-protocol.md, never route REWORK (2.x branch)
#   --report <file>  where to write the report (default: <work-item-dir>/code-review.md)
#
# Exit codes:
#   0  APPROVED (--self-test: the reviewer CLI answered with a parseable verdict)
#   1  REWORK, already routed back to the Developer (only after a real verdict);
#      with --report-only: REWORK, nothing routed
#   4  invalid arguments (unknown flag, missing value, --base not an ancestor of
#      HEAD, unwritable report path); no review ran
#   2  reviewer CLI unavailable, or failed / returned no parseable verdict twice;
#      caller should fall back to an isolated Code Reviewer subagent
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
BASE=""
MODEL_ARG=""
REPORT_ARG=""
REPORT_ONLY=0

while [ $# -gt 0 ]; do
    case "$1" in
        --reviewer)
            require_option_value --reviewer $# "${2:-}"
            REVIEWER="$2"
            shift 2 ;;
        --orchestrator)
            require_option_value --orchestrator $# "${2:-}"
            ORCHESTRATOR="$2"
            shift 2 ;;
        --base)
            require_option_value --base $# "${2:-}"
            BASE="$2"
            shift 2 ;;
        --model)
            require_option_value --model $# "${2:-}"
            MODEL_ARG="$2"
            shift 2 ;;
        --report)
            require_option_value --report $# "${2:-}"
            REPORT_ARG="$2"
            shift 2 ;;
        --report-only)
            REPORT_ONLY=1
            shift ;;
        --self-test)
            MODE="self-test"
            shift ;;
        --print-command)
            MODE="print-command"
            shift ;;
        -h|--help)
            sed -n '2,32p' "$0"
            exit 0 ;;
        -*)
            usage_die "unknown argument: $1" ;;
        *)
            [ -z "$WORK_ITEM_ARG" ] || usage_die "unexpected extra argument: $1"
            WORK_ITEM_ARG="$1"
            shift ;;
    esac
done

if [ -z "$REVIEWER" ]; then
    REVIEWER="$(resolve_reviewer_harness "$ORCHESTRATOR")"
fi

if [ "$MODE" = "review" ]; then
    DIR="${WORK_ITEM_ARG:-$(work_item_dir)}" || usage_die "no work item for this branch; pass its directory"
    [ -d "$DIR" ] || DIR="$REPO_ROOT/$DIR"
    [ -d "$DIR" ] || usage_die "work item directory not found: ${WORK_ITEM_ARG:-}"
    DIR="$(cd "$DIR" && pwd -P)"
    # Read and advance the state of the work item under review, not whatever
    # the current branch resolves to.
    export WORK_ITEM_OVERRIDE="$DIR"

    if [ "$REVIEWER" = "codex" ]; then
        CODEX_ARGS=()
        [ -z "$BASE" ] || CODEX_ARGS+=(--base "$BASE")
        [ -z "$MODEL_ARG" ] || CODEX_ARGS+=(--model "$MODEL_ARG")
        [ -z "$REPORT_ARG" ] || CODEX_ARGS+=(--report "$REPORT_ARG")
        [ "$REPORT_ONLY" -eq 0 ] || CODEX_ARGS+=(--report-only)
        exec "$REPO_ROOT/scripts/codex-review.sh" ${CODEX_ARGS[@]+"${CODEX_ARGS[@]}"} "$DIR"
    fi
fi

case "$REVIEWER" in
    claude|gemini) ;;
    *) usage_die "unsupported reviewer '$REVIEWER' (expected claude, gemini, or codex)" ;;
esac

ROLE_FILE="$ROLES_DIR/code-reviewer.md"
SCHEMA="$REPO_ROOT/.agents/codex-review-schema.json"
REPORT="${REPORT_ARG:-${DIR:-.}/code-review.md}"

[ "$MODE" != "review" ] || check_report_writable "$REPORT"

if [ -n "$BASE" ]; then
    check_review_base "$BASE"
else
    BASE="origin/main"
    git -C "$REPO_ROOT" rev-parse --verify --quiet "$BASE" >/dev/null || BASE="main"
fi

# Outside a work item (self-test, print-command) there is no state.json to
# read escalation from, so use the role's declared effort or its tier default.
# A --report-only review never reads state.json either.
if [ "$MODE" = "review" ] && [ "$REPORT_ONLY" -eq 0 ]; then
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
    MODEL="${MODEL_ARG:-${CLAUDE_REVIEW_MODEL:-$(jq -r '.tiers.deep.claude' "$TIERS_JSON")}}"
    REVIEWER_BIN="claude"
else
    MODEL="${MODEL_ARG:-${GEMINI_REVIEW_MODEL:-$(jq -r '.tiers.deep.gemini' "$TIERS_JSON")}}"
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
                --settings '{"permissions":{"allow":["command(git diff)","command(git log)","command(git show)","command(git status)","command(git grep)","command(git ls-files)","command(git rev-parse)","command(git blame)","command(ls)","command(cat)","command(head)","command(tail)","command(wc)","command(grep)"]}}'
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

Review the changes on this branch (git diff $BASE...HEAD). The diff is included
at the end of this prompt; a very large one is cut, and the files left out are
listed there.

EOF
    # The staged workflow's evidence rules do not hold for a --report-only review
    # of the long-lived 2.x branch: no state.json, design.md or CI-less stage.
    if [ "$REPORT_ONLY" -eq 1 ]; then
        cat <<EOF
The work item is at ${DIR#"$REPO_ROOT"/}. It does not use the staged workflow:
there is no state.json, design.md or per-stage work-protocol evidence, so never
report their absence. Read its specification.md and architecture.md (and
decisions.md for recent decisions) before reading the diff, and review against
intent. Review only the commits in the range above, not the whole branch.
CI runs on the draft pull request and is not part of this review, so never
report missing CI as a finding.

EOF
    else
        cat <<EOF
The work item is at ${DIR#"$REPO_ROOT"/}. Read its specification (or analysis)
and design.md (for features) before reading the diff, and review against intent.

EOF
    fi
    cat <<EOF
You are running in a read-only review pass: do not modify files or edit src/.
Read and search files with your built-in file-reading and search tools; you
should not need the shell. If you do use it, run single, read-only commands only
(git diff/log/show/status/grep/ls-files/rev-parse/blame, ls, cat, head, tail,
wc, grep). Pipes, redirects, '&&', ';', 'cd' and every other command are
denied, and a denied command ends the review without a verdict.
EOF
    if [ "$REPORT_ONLY" -eq 1 ]; then
        echo "Verify by reading the code."
    else
        cat <<EOF
Verify by reading the code, and by checking the evidence the Developer recorded
in work-protocol.md. If that evidence is missing, that is itself a finding.
No pull request or CI run exists yet: CI belongs to the Release Manager, so
never report missing CI as a finding.
EOF
    fi
    cat <<EOF

Respond ONLY with a valid JSON object matching the required review schema.

## Diff under review

EOF
    # Embedded so the review does not depend on the reviewer being allowed to
    # run git: in agy print mode a denied shell command ends the turn without a
    # verdict (seen on the first real run after the --print fix).
    "$REPO_ROOT/scripts/review-diff.sh" "$BASE"
}

extract_review_json() { "$REPO_ROOT/scripts/review-extract.sh" "$1" "$2"; }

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

# One attempt: 0 = parseable verdict in $RESULT, 1 = CLI failed, 2 = the CLI
# exited cleanly but returned no verdict. A usage error exits 3 at once.
attempt_review() {
    if ! run_reviewer; then
        is_usage_error && fail_misconfigured
        return 1
    fi
    extract_review_json "$RAW_RESULT" "$RESULT" && return 0
    return 2
}

# Why the last attempt failed, for the operator: the CLI's error output, or for
# an empty answer the tools agy denied (seen in 162: `"response":""` with
# `denied_actions: Bash` after a denied shell command ended the turn).
report_attempt() {
    if [ "$1" -eq 1 ]; then
        head -10 "$ERR_LOG" | sed 's/^/    /' >&2
        return
    fi
    local denied
    denied="$(jq -r '[(.denied_actions // [])[] | (.display_name // .action // "?") + (if .detail then ": \(.detail)" else "" end)] | join(", ")' "$RAW_RESULT" 2>/dev/null || true)"
    echo "    no parseable verdict in the reviewer's answer${denied:+; denied actions: $denied}" >&2
    head -c 600 "$RAW_RESULT" | sed 's/^/    /' >&2
    echo >&2
}

# An empty or unparseable answer is retried like a CLI failure, and never
# reported as REWORK: exit 1 promises the caller that --rework already routed the
# item back to the Developer, and no review happened.
rc=0
attempt_review || rc=$?
if [ "$rc" -ne 0 ]; then
    echo "$REVIEWER review produced no verdict (attempt 1); retrying once..." >&2
    report_attempt "$rc"
    rc=0
    attempt_review || rc=$?
    if [ "$rc" -ne 0 ]; then
        report_attempt "$rc"
        if [ "$MODE" = "self-test" ]; then
            echo "FAIL: $REVIEWER_BIN produced no parseable verdict twice." >&2
            exit 2
        fi
        echo "$REVIEWER review produced no verdict twice — fall back to an isolated Code Reviewer subagent." >&2
        echo "$FALLBACK_NOTE" >&2
        exit 2
    fi
fi

if [ "$MODE" = "self-test" ]; then
    echo "ok: $REVIEWER_BIN answered with a parseable verdict."
    exit 0
fi

REPORT_ARGS=()
[ "$REPORT_ONLY" -eq 0 ] || REPORT_ARGS+=(--report-only)
"$REPO_ROOT/scripts/review-report.sh" --result "$RESULT" --report "$REPORT" --raw "$RAW_RESULT" \
    --reviewer "$REVIEWER ($MODEL)" --base "$BASE" --via "$REVIEWER via $REVIEWER_BIN ($MODEL)" \
    --title "$(basename "$DIR")" ${REPORT_ARGS[@]+"${REPORT_ARGS[@]}"}
