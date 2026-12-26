#!/usr/bin/env bash
# Turn a reviewer's structured result into code-review.md, print the verdict, and
# record the Code Reviewer's work-protocol entry on the role's behalf.
#
# The shared ending of scripts/code-review.sh and scripts/codex-review.sh, so the
# report format and the state handling cannot drift between reviewer CLIs.
#
# Usage:
#   scripts/review-report.sh --result <review.json> --report <code-review.md> \
#       --reviewer "<label shown in the report>" --base <ref> --via "<summary text>" \
#       [--raw <reviewer CLI output>] [--title <work item name>] [--report-only]
#
# --raw is the reviewer CLI's own JSON envelope; its token and duration figures
# are printed and recorded as the review's cost.
# --title names the work item in the report heading (default: the report's folder).
#
# Reads and advances the work item that WORK_ITEM_OVERRIDE (or the branch) names,
# unless --report-only: then state.json and work-protocol.md are never read or
# changed, and a REWORK is reported but not routed.
#
# Exit codes:
#   0  APPROVED
#   1  REWORK (an APPROVED verdict with a Blocker finding counts as REWORK)
#   4  invalid arguments, or the report could not be written
set -euo pipefail
# shellcheck source=scripts/workflow-lib.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/workflow-lib.sh"

require_jq

RESULT="" REPORT="" REVIEWER="" BASE="" VIA="" RAW="" TITLE="" REPORT_ONLY=0
while [ $# -gt 0 ]; do
    case "$1" in
        --result)   RESULT="$2"; shift 2 ;;
        --report)   REPORT="$2"; shift 2 ;;
        --reviewer) REVIEWER="$2"; shift 2 ;;
        --base)     BASE="$2"; shift 2 ;;
        --via)      VIA="$2"; shift 2 ;;
        --raw)      RAW="$2"; shift 2 ;;
        --title)    TITLE="$2"; shift 2 ;;
        --report-only) REPORT_ONLY=1; shift ;;
        -h|--help)  sed -n '2,20p' "$0"; exit 0 ;;
        *) usage_die "unknown argument: $1" ;;
    esac
done
[ -f "$RESULT" ] && [ -n "$REPORT" ] && [ -n "$REVIEWER" ] && [ -n "$BASE" ] \
    || usage_die "--result, --report, --reviewer and --base are required"

VERDICT="$(jq -r '.verdict' "$RESULT")"
BLOCKERS="$(jq '[(.findings // [])[] | select(.severity == "Blocker")] | length' "$RESULT")"

# A verdict of APPROVED alongside a Blocker is self-contradictory. Trust the
# finding, not the label.
if [ "$VERDICT" = "APPROVED" ] && [ "$BLOCKERS" -gt 0 ]; then
    echo "warning: verdict was APPROVED with $BLOCKERS blocker(s); overriding to REWORK." >&2
    VERDICT="REWORK"
fi

# Reviewer prose regularly contains tokens like <slug> or <T>, which
# markdownlint reads as inline HTML (MD033) and rejects. Only `<` can open a tag,
# so only `<` is escaped, as `\<`, and only outside code spans: an entity such as
# `&gt;` shows literally in the raw file and inside code (162's report showed
# `a &amp; b` and `Count &gt; 0`). A lone `>` or `&` renders as itself.
ESC_AWK='
    function esc(line,    n, parts, i, out, code) {
        n = split(line, parts, "`")
        out = ""
        for (i = 1; i <= n; i++) {
            # Odd parts are outside code spans; an unmatched final backtick
            # leaves the last part as plain text too.
            code = (i % 2 == 0) && (i < n || n % 2 == 1)
            if (!code) gsub(/</, "\\<", parts[i])
            out = out (i > 1 ? "`" : "") parts[i]
        }
        return out
    }'
md_escape() { awk "$ESC_AWK"' { print esc($0) }'; }

# Reviewer prose is free-form markdown. Make it lint-clean before it lands under
# docs/: blank lines around lists, headings and code fences (MD022/31/32), one
# list marker style (MD004), one space after a marker (MD030), headings demoted
# below the report's own (MD025), no trailing spaces (MD009) or blank-line runs
# (MD012). Code fences pass through untouched.
md_normalize() {
    awk "$ESC_AWK"'
        # Blank line needed between a line of kind a and the next line of kind b.
        function sep(a, b, line) {
            if (a == "heading" || b == "heading" || a == "fence-end") return 1
            if (a == "text" && b == "list") return 1
            if (a == "list" && b == "text" && line !~ /^[ \t]/) return 1
            return 0
        }
        function emit(line, kind) {
            if (prev != "" && sep(prevkind, kind, line)) print ""
            print line; prev = line; prevkind = kind
        }
        {
            sub(/[ \t\r]+$/, "")
            if (infence) {
                print; prev = $0
                if ($0 ~ /^[ \t]*(```|~~~)/) { infence = 0; prevkind = "fence-end" }
                next
            }
            if ($0 == "") {
                if (prev != "") print ""
                prev = ""; next
            }
            if ($0 ~ /^[ \t]*(```|~~~)/) {
                if (prev != "") print ""
                print; prev = $0; infence = 1
                next
            }
            if ($0 ~ /^#+[ \t]/) { sub(/^#+[ \t]+/, "#### "); emit(esc($0), "heading"); next }
            if ($0 ~ /^[ \t]*[-*+][ \t]+/) {
                match($0, /^[ \t]*/); ind = substr($0, 1, RLENGTH)
                rest = substr($0, RLENGTH + 1); sub(/^[-*+][ \t]+/, "", rest)
                emit(ind "- " esc(rest), "list"); next
            }
            if ($0 ~ /^[ \t]*[0-9]+[.)][ \t]+/) {
                match($0, /^[ \t]*[0-9]+[.)]/); head = substr($0, 1, RLENGTH)
                rest = substr($0, RLENGTH + 1); sub(/^[ \t]+/, "", rest)
                emit(head " " esc(rest), "list"); next
            }
            emit(esc($0), "text")
        }
        END { if (infence) print "```" }
    '
}

# Indent every non-empty line, so multi-line finding details stay inside their
# list item instead of ending the list.
indent() { sed -e 's/^\(.\)/  \1/'; }

render() {
    echo "# Code Review: ${TITLE:-$(basename "$(dirname "$REPORT")")}"
    echo
    echo "**Reviewer:** $REVIEWER · **Base:** \`$BASE\` · **Date:** $(date +%Y-%m-%d)"
    echo
    echo "## Summary"
    echo
    jq -r '.summary // ""' "$RESULT" | md_normalize
    local section value sev count i
    for section in verification spec_compliance probed; do
        value="$(jq -r --arg s "$section" '.[$s] // empty' "$RESULT")"
        [ -n "$value" ] || continue
        case "$section" in
            verification)     echo; echo "## Verification Results" ;;
            spec_compliance)  echo; echo "## Specification Compliance" ;;
            probed)           echo; echo "## What I Tried To Break" ;;
        esac
        echo
        printf '%s\n' "$value" | md_normalize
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
            for ((i = 0; i < count; i++)); do
                jq -r --arg s "$sev" --argjson i "$i" '
                    [(.findings // [])[] | select(.severity == $s)][$i]
                    | "- **\(.title | gsub("[\r\n]+"; " "))**"
                      + (if .file then " — `\(.file)\(if .line then ":\(.line)" else "" end)`" else "" end)
                ' "$RESULT" | md_escape
                jq -r --arg s "$sev" --argjson i "$i" \
                    '[(.findings // [])[] | select(.severity == $s)][$i].detail // ""' "$RESULT" \
                    | md_normalize | indent
            done
        done
    fi
    echo
    echo "## Decision"
    echo
    echo "\`VERDICT: $VERDICT\`"
}

# A blank line inside a list item (from a multi-paragraph detail) followed by
# the next item is still a valid list; collapse any run the pieces produced.
# A write failure must not exit 1, which callers read as REWORK.
if ! { mkdir -p "$(dirname "$REPORT")" && render | cat -s > "$REPORT"; }; then
    usage_die "could not write the report to $REPORT"
fi

echo "Wrote ${REPORT#"$REPO_ROOT"/}"
SEVERITIES="$(jq -r '"Findings: " + ([(.findings // [])[] | .severity] | group_by(.) | map("\(length) \(.[0])") | join(", ") // "none")' "$RESULT")"
echo "$SEVERITIES"
echo "VERDICT: $VERDICT"

# Cost as the reviewer CLI reported it (agy: usage.total_tokens, duration_seconds;
# claude: usage.*_tokens, duration_ms). Absent fields are recorded as unavailable.
COST_ARGS=()
if [ -n "$RAW" ]; then
    REVIEW_TOKENS="$(jq -r '
        if (.usage.total_tokens? // null) != null then .usage.total_tokens
        elif (.usage.input_tokens? // null) != null then
            ([.usage.input_tokens, .usage.output_tokens, .usage.cache_read_input_tokens, .usage.cache_creation_input_tokens] | map(. // 0) | add)
        else empty end' "$RAW" 2>/dev/null || true)"
    REVIEW_DURATION="$(jq -r '
        if (.duration_seconds? // null) != null then "\(.duration_seconds | floor)s"
        elif (.duration_ms? // null) != null then "\(.duration_ms / 1000 | floor)s"
        else empty end' "$RAW" 2>/dev/null || true)"
    [ -n "$REVIEW_TOKENS" ] && COST_ARGS+=(--tokens "$REVIEW_TOKENS")
    [ -n "$REVIEW_DURATION" ] && COST_ARGS+=(--duration "$REVIEW_DURATION")
    echo "Cost: ${REVIEW_TOKENS:-unknown} tokens, ${REVIEW_DURATION:-unknown duration}"
fi
# Every entry needs a Cost line (workflow-gate.sh work-protocol), so say when
# the reviewer CLI reported none rather than leaving it out.
[ ${#COST_ARGS[@]} -gt 0 ] || COST_ARGS=(--cost-unavailable "reviewer CLI reported no usage")

if [ "$REPORT_ONLY" -eq 1 ]; then
    [ "$VERDICT" = "APPROVED" ] || echo "note: --report-only — REWORK not routed; fix the findings as ordinary commits." >&2
    [ "$VERDICT" = "APPROVED" ]
    exit
fi

# The reviewer is a subprocess and cannot append its own work-protocol entry,
# but completion still has exactly one owner, so this does it on the role's
# behalf. Without it an APPROVED review would leave .stage at code-reviewer.
if [ "$(state_get '.stage')" = "code-reviewer" ]; then
    "$REPO_ROOT/scripts/wp-append.sh" \
        --role "Code Reviewer" \
        --summary "Reviewed against $BASE in $VIA. Verdict: $VERDICT. $SEVERITIES" \
        --artifacts "${REPORT#"$REPO_ROOT"/}" \
        --problems "None" ${COST_ARGS[@]+"${COST_ARGS[@]}"} >/dev/null

    if [ "$VERDICT" = "REWORK" ]; then
        # The entry advanced the stage; route it back to the Developer.
        "$REPO_ROOT/scripts/wp-append.sh" --rework code-reviewer \
            --reason "code review returned REWORK" >/dev/null
    fi
else
    echo "note: stage is '$(state_get '.stage')', not code-reviewer — state not advanced." >&2
fi

[ "$VERDICT" = "APPROVED" ]
