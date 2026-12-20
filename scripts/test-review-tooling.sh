#!/usr/bin/env bash
# Exercise the cross-family review and UAT precondition tooling without a network.
#
# Feature 159's cross-family review never ran: scripts/code-review.sh called agy
# with `--print --model ...`, agy took `--model` as the prompt and exited with a
# usage error, the script retried the identical call and then told the caller to
# fall back to the implementer's model family. Nothing noticed until the
# retrospective. These cases pin the invocation shape and the failure handling
# with stub CLIs, so the defect class fails here instead of in a real review.
#
# Usage: scripts/test-review-tooling.sh
set -uo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SANDBOX="$(mktemp -d)"
trap 'rm -rf "$SANDBOX"' EXIT

pass=0
fail=0
ok()  { printf '  \033[32mPASS\033[0m %s\n' "$1"; pass=$((pass + 1)); }
bad() { printf '  \033[31mFAIL\033[0m %s\n     %s\n' "$1" "${2:-}"; fail=$((fail + 1)); }
assert_eq() { if [ "$2" = "$3" ]; then ok "$1"; else bad "$1" "expected '$2', got '$3'"; fi; }

# make_stub <name> <behaviour>: an executable that counts its calls in <name>.calls.
#   usage    - print agy's real usage error for a flag followed by a flag, exit 2
#   flaky    - fail with a transient error, exit 1
#   ok       - answer with a valid agy JSON envelope
#   empty    - exit 0 with an empty response and a denied shell command (162)
#   prose    - a verdict after a prose line, repeated (agy, seen in 164's probes)
make_stub() {
    local stub="$SANDBOX/$1"
    case "$2" in
        usage) body='echo "Error: --print took \"--model\" as its prompt, so the intended prompt was left as an argument and ignored." >&2; exit 2' ;;
        flaky) body='echo "AGY_ERROR: {\"status\":\"UNAVAILABLE\",\"retryable\":true}" >&2; exit 1' ;;
        ok)    body='cat >/dev/null; echo "{\"status\":\"SUCCESS\",\"response\":\"{\\\"verdict\\\":\\\"APPROVED\\\",\\\"summary\\\":\\\"s\\\",\\\"verification\\\":\\\"v\\\",\\\"spec_compliance\\\":\\\"c\\\",\\\"probed\\\":\\\"p\\\",\\\"findings\\\":[]}\",\"duration_seconds\":3.2,\"usage\":{\"total_tokens\":1234}}"' ;;
        empty) body='cat >/dev/null; echo "{\"status\":\"SUCCESS\",\"response\":\"\",\"duration_seconds\":46.3,\"denied_actions\":[{\"action\":\"command\",\"display_name\":\"Bash\"}]}"' ;;
        prose) body='cat >/dev/null; echo "{\"status\":\"SUCCESS\",\"response\":\"Running grep first.\\n{\\\"verdict\\\":\\\"APPROVED\\\",\\\"findings\\\":[]}\\n{\\\"findings\\\":[],\\\"verdict\\\":\\\"APPROVED\\\"}\\n\"}"' ;;
    esac
    printf '#!/usr/bin/env bash\necho x >> "%s.calls"\n%s\n' "$stub" "$body" > "$stub"
    chmod +x "$stub"
    echo "$stub"
}
calls_of() { [ -f "$1.calls" ] && wc -l < "$1.calls" | tr -d ' ' || echo 0; }

echo "Review tooling"
echo

# --- the agy invocation shape -----------------------------------------------
# agy's --print/-p/--prompt take the prompt as their value. Bare, they swallow
# the next flag. The prompt is piped on stdin, so none of them may appear bare.
mapfile -t argv < <(GEMINI_REVIEW_BIN=agy "$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer gemini)
bare_print=0
for a in "${argv[@]}"; do
    case "$a" in --print|-p|--prompt) bare_print=1 ;; esac
done
assert_eq "agy argv has no bare --print/-p/--prompt" "0" "$bare_print"

# Every agy flag that takes a value must be followed by a value, not by a flag.
flag_as_value=""
for i in "${!argv[@]}"; do
    case "${argv[$i]}" in
        --model|--mode|--settings|--print-timeout|--output-format|--json-schema|--effort)
            case "${argv[$((i + 1))]:-}" in -*|"") flag_as_value="${argv[$i]}" ;; esac ;;
    esac
done
assert_eq "every agy value flag is followed by a value" "" "$flag_as_value"

mapfile -t cargv < <("$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer claude)
case " ${cargv[*]} " in *" --permission-mode plan "*"--disallowed-tools Edit,Write,NotebookEdit "*) ok "claude review runs in plan mode without edit tools" ;;
    *) bad "claude review runs in plan mode without edit tools" "argv: ${cargv[*]}" ;; esac

case " ${argv[*]} " in *" --mode plan "*) ok "agy review runs in plan mode (writes denied)" ;;
    *) bad "agy review runs in plan mode (writes denied)" "argv: ${argv[*]}" ;; esac

# --- failure handling ---------------------------------------------------------
stub="$(make_stub agy-usage usage)"
GEMINI_REVIEW_BIN="$stub" "$REPO_ROOT/scripts/code-review.sh" --self-test --reviewer gemini >/dev/null 2>&1
assert_eq "a CLI usage error exits 3 (misconfigured), not 2 (fall back)" "3" "$?"
assert_eq "a CLI usage error is not retried" "1" "$(calls_of "$stub")"

stub="$(make_stub agy-flaky flaky)"
GEMINI_REVIEW_BIN="$stub" "$REPO_ROOT/scripts/code-review.sh" --self-test --reviewer gemini >/dev/null 2>&1
assert_eq "a transient failure exits 2 after one retry" "2" "$?"
assert_eq "a transient failure is retried once" "2" "$(calls_of "$stub")"

stub="$(make_stub agy-ok ok)"
GEMINI_REVIEW_BIN="$stub" "$REPO_ROOT/scripts/code-review.sh" --self-test --reviewer gemini >/dev/null 2>&1
assert_eq "self-test passes when the CLI returns a parseable verdict" "0" "$?"

estub="$(make_stub agy-empty-selftest empty)"
GEMINI_REVIEW_BIN="$estub" "$REPO_ROOT/scripts/code-review.sh" --self-test --reviewer gemini >/dev/null 2>&1
assert_eq "self-test: an empty answer exits 2 after one retry" "2" "$?"
assert_eq "self-test: an empty answer is retried once" "2" "$(calls_of "$estub")"

pstub="$(make_stub agy-prose prose)"
GEMINI_REVIEW_BIN="$pstub" "$REPO_ROOT/scripts/code-review.sh" --self-test --reviewer gemini >/dev/null 2>&1
assert_eq "a verdict after prose, or repeated, is still parsed" "0" "$?"

GEMINI_REVIEW_BIN="$SANDBOX/does-not-exist" "$REPO_ROOT/scripts/code-review.sh" --self-test --reviewer gemini >/dev/null 2>&1
assert_eq "an absent reviewer CLI exits 2 (fall back)" "2" "$?"

# A full review runs in a throwaway repository: review mode reads and advances
# the work item's state, which must never be this repository's live state.
W="$SANDBOX/review"
WI="docs/features/900-x"
mkdir -p "$W/scripts" "$W/$WI"
cp -r "$REPO_ROOT/.agents" "$W/"
cp "$REPO_ROOT"/scripts/{env-paths.sh,workflow-lib.sh,wp-append.sh,code-review.sh,codex-review.sh,review-report.sh,review-diff.sh,review-extract.sh} "$W/scripts/"
git -C "$W" init -q -b main
git -C "$W" config user.email t@t.t
git -C "$W" config user.name t
git -C "$W" add -A && git -C "$W" commit -qm base
git -C "$W" checkout -q -b feature/900-x
printf '# Work Protocol\n\n## Agent Work Log\n' > "$W/$WI/work-protocol.md"
jq -n '{type:"feature", slug:"900-x", stage:"code-reviewer", status:"running",
        gates:{spec:"approved", arch:"n/a", uat:"n/a"}, attempts:{}, open_questions:[]}' > "$W/$WI/state.json"
git -C "$W" add -A && git -C "$W" commit -qm work

# 162: agy exited 0 with "response":"" after a denied shell command. The script
# said "treating as REWORK" and exited 1, which the driver reads as "already
# routed to the Developer" although nothing was routed and no report written.
empty="$(make_stub agy-empty empty)"
out="$(cd "$W" && GEMINI_REVIEW_BIN="$empty" scripts/code-review.sh --reviewer gemini "$WI" 2>&1)"
assert_eq "an empty review answer exits 2 (fall back), not 1 (REWORK)" "2" "$?"
assert_eq "an empty review answer is retried once" "2" "$(calls_of "$empty")"
case "$out" in *"denied actions: Bash"*) ok "an empty review answer names the denied actions" ;;
    *) bad "an empty review answer names the denied actions" "$out" ;; esac
assert_eq "an empty review answer routes no rework" "code-reviewer {}" \
    "$(jq -r '"\(.stage) \(.attempts | tojson)"' "$W/$WI/state.json")"
assert_eq "an empty review answer writes no report" "no" "$([ -f "$W/$WI/code-review.md" ] && echo yes || echo no)"

out="$(cd "$W" && GEMINI_REVIEW_BIN="$stub" scripts/code-review.sh --reviewer gemini "$WI" 2>&1)"
case "$out" in *"Cost: 1234 tokens, 3s"*) ok "a review prints the CLI's own token and duration figures" ;;
    *) bad "a review prints the CLI's own token and duration figures" "$out" ;; esac
assert_eq "the review records its cost in the work protocol" "1" \
    "$(grep -c '^- \*\*Cost:\*\* 1234 tokens, 3s$' "$W/$WI/work-protocol.md")"
assert_eq "an approved review advances the reviewed work item" "uat-tester" "$(jq -r .stage "$W/$WI/state.json")"

# --- codex-review.sh shares the report and state handling -------------------
mkdir -p "$SANDBOX/bin"
printf '#!/usr/bin/env bash\nwhile [ $# -gt 0 ]; do [ "$1" = --output-last-message ] && out="$2"; shift; done\ncat >/dev/null\necho %s > "$out"\n' \
    "'{\"verdict\":\"REWORK\",\"summary\":\"s\",\"verification\":null,\"spec_compliance\":null,\"probed\":null,\"findings\":[{\"severity\":\"Major\",\"title\":\"t\",\"detail\":\"d\",\"file\":null,\"line\":null}]}'" \
    > "$SANDBOX/bin/codex"
chmod +x "$SANDBOX/bin/codex"
jq '.stage = "code-reviewer"' "$W/$WI/state.json" > "$SANDBOX/st" && mv "$SANDBOX/st" "$W/$WI/state.json"
(cd "$W" && PATH="$SANDBOX/bin:$PATH" scripts/code-review.sh --reviewer codex "$WI" >/dev/null 2>&1)
assert_eq "a codex REWORK exits 1" "1" "$?"
assert_eq "a codex REWORK routes the work item back to the Developer" "developer" "$(jq -r .stage "$W/$WI/state.json")"
assert_eq "the codex report has the shared layout" "1" "$(grep -c '^### Majors$' "$W/$WI/code-review.md")"

mkdir -p "$SANDBOX/bin-empty"
printf '#!/usr/bin/env bash\necho x >> "%s"\nwhile [ $# -gt 0 ]; do [ "$1" = --output-last-message ] && out="$2"; shift; done\ncat >/dev/null\n: > "$out"\n' \
    "$SANDBOX/codex-empty.calls" > "$SANDBOX/bin-empty/codex"
chmod +x "$SANDBOX/bin-empty/codex"
jq '.stage = "code-reviewer" | .attempts = {}' "$W/$WI/state.json" > "$SANDBOX/st" && mv "$SANDBOX/st" "$W/$WI/state.json"
(cd "$W" && PATH="$SANDBOX/bin-empty:$PATH" scripts/code-review.sh --reviewer codex "$WI" >/dev/null 2>&1)
assert_eq "an empty codex answer exits 2 (fall back), not 1 (REWORK)" "2" "$?"
assert_eq "an empty codex answer is retried once" "2" "$(calls_of "$SANDBOX/codex-empty")"
assert_eq "an empty codex answer routes no rework" "code-reviewer {}" \
    "$(jq -r '"\(.stage) \(.attempts | tojson)"' "$W/$WI/state.json")"
# The codex stub reports no usage. workflow-gate.sh requires a Cost line on every
# entry, so the review must say the cost is unavailable rather than omit it.
assert_eq "a review without usage figures records the cost as unavailable" "1" \
    "$(grep -c '^- \*\*Cost:\*\* unavailable (reviewer CLI reported no usage)$' "$W/$WI/work-protocol.md")"

# --- 2.x review flags: --base, --model, --report-only, --report --------------
# The 2.x branch has no state.json: a review covers <last-reviewed>..HEAD, writes
# its report under reviews/, and must never read or advance workflow state.
mapfile -t margv < <(GEMINI_REVIEW_BIN=agy "$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer gemini --model m-explicit)
case " ${margv[*]} " in *" --model m-explicit "*) ok "--model reaches the agy argv" ;;
    *) bad "--model reaches the agy argv" "argv: ${margv[*]}" ;; esac
mapfile -t margv < <(GEMINI_REVIEW_MODEL=m-env GEMINI_REVIEW_BIN=agy "$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer gemini --model m-explicit)
case " ${margv[*]} " in *" --model m-explicit "*) ok "--model wins over GEMINI_REVIEW_MODEL" ;;
    *) bad "--model wins over GEMINI_REVIEW_MODEL" "argv: ${margv[*]}" ;; esac
mapfile -t margv < <("$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer claude --model m-claude)
case " ${margv[*]} " in *" --model m-claude "*) ok "--model reaches the claude argv" ;;
    *) bad "--model reaches the claude argv" "argv: ${margv[*]}" ;; esac
"$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer gemini --base no-such-ref-xyz >/dev/null 2>&1
assert_eq "an unknown --base exits 4 (usage), never 1 (REWORK)" "4" "$?"
"$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer gemini --model --report-only >/dev/null 2>&1
assert_eq "a flag given as an option value exits 4" "4" "$?"
"$REPO_ROOT/scripts/code-review.sh" --print-command --reviewer gemini --model >/dev/null 2>&1
assert_eq "a missing option value exits 4" "4" "$?"
"$REPO_ROOT/scripts/code-review.sh" --print-command --bogus >/dev/null 2>&1
assert_eq "an unknown flag exits 4" "4" "$?"

# A capturing agy stub: argv to <stub>.argv, the prompt to <stub>.prompt, and a
# REWORK answer from a fixture written by jq (no hand-escaped nested JSON).
cap="$SANDBOX/agy-capture"
jq -n '{status:"SUCCESS", response: ({verdict:"REWORK", summary:"s",
    findings:[{severity:"Major", title:"t", detail:"d"}]} | tojson)}' > "$cap.answer"
printf '#!/usr/bin/env bash\nprintf "%%s\\n" "$@" > "%s.argv"\ncat > "%s.prompt"\ncat "%s.answer"\n' \
    "$cap" "$cap" "$cap" > "$cap"
chmod +x "$cap"

WI2="docs/features/901-y"
mkdir -p "$W/$WI2"
echo "# Spec" > "$W/$WI2/specification.md"
git -C "$W" add -A && git -C "$W" commit -qm "2.x item"
REVIEWED="$(git -C "$W" rev-parse HEAD)"
echo change > "$W/after-review.txt"
git -C "$W" add -A && git -C "$W" commit -qm "after review"

out="$(cd "$W" && GEMINI_REVIEW_BIN="$cap" scripts/code-review.sh --reviewer gemini --report-only \
    --base "$REVIEWED" --model m-2x --report "$WI2/reviews/01-gemini.md" "$WI2" 2>&1)"
assert_eq "--report-only REWORK exits 1" "1" "$?"
case "$out" in *"REWORK not routed"*) ok "--report-only says the REWORK was not routed" ;;
    *) bad "--report-only says the REWORK was not routed" "$out" ;; esac
assert_eq "--report-only needs no state.json and creates none" "no" "$([ -e "$W/$WI2/state.json" ] && echo yes || echo no)"
assert_eq "--report writes the report where asked" "1" "$(grep -c '^# Code Review: 901-y$' "$W/$WI2/reviews/01-gemini.md" 2>/dev/null || echo 0)"
assert_eq "--report-only leaves no code-review.md behind" "no" "$([ -e "$W/$WI2/code-review.md" ] && echo yes || echo no)"
assert_eq "--model reaches the reviewer CLI" "m-2x" "$(grep -A1 -x -- --model "$cap.argv" | tail -1)"
assert_eq "--base sets the range in the prompt" "1" "$(grep -cF "git diff $REVIEWED...HEAD" "$cap.prompt")"
case "$(cat "$cap.prompt")" in *"+change"*) ok "--base embeds only the commits after it" ;;
    *) bad "--base embeds only the commits after it" "after-review.txt missing from prompt" ;; esac
case "$(cat "$cap.prompt")" in *"+# Spec"*) bad "--base leaves out commits before it" "specification.md was embedded" ;;
    *) ok "--base leaves out commits before it" ;; esac
case "$(cat "$cap.prompt")" in *"evidence the Developer recorded"*) bad "--report-only drops the staged evidence rules" "$(grep -n Developer "$cap.prompt")" ;;
    *) ok "--report-only drops the staged evidence rules" ;; esac

# Without the flags, the staged prompt and the default range are unchanged.
(cd "$W" && GEMINI_REVIEW_BIN="$cap" scripts/code-review.sh --reviewer gemini "$WI" >/dev/null 2>&1)
assert_eq "without --base the range stays main...HEAD" "1" "$(grep -cF 'git diff main...HEAD' "$cap.prompt")"
assert_eq "without --report-only the staged evidence rules stay" "1" "$(grep -cF 'evidence the Developer recorded' "$cap.prompt")"
jq '.stage = "code-reviewer" | .attempts = {}' "$W/$WI/state.json" > "$SANDBOX/st" && mv "$SANDBOX/st" "$W/$WI/state.json"

# codex: flags pass through code-review.sh, -m is always given, nothing is routed.
mkdir -p "$SANDBOX/bin-cap"
printf '#!/usr/bin/env bash
printf "%%s\\n" "$@" > "%s"
while [ $# -gt 0 ]; do [ "$1" = --output-last-message ] && out="$2"; shift; done
cat > "%s"
echo %s > "$out"
' \
    "$SANDBOX/codex-cap.argv" "$SANDBOX/codex-cap.prompt" \
    "'{\"verdict\":\"REWORK\",\"summary\":\"s\",\"verification\":null,\"spec_compliance\":null,\"probed\":null,\"findings\":[{\"severity\":\"Major\",\"title\":\"t\",\"detail\":\"d\",\"file\":null,\"line\":null}]}'" \
    > "$SANDBOX/bin-cap/codex"
chmod +x "$SANDBOX/bin-cap/codex"
wp_before="$(cat "$W/$WI/work-protocol.md")"
(cd "$W" && PATH="$SANDBOX/bin-cap:$PATH" scripts/code-review.sh --reviewer codex --report-only \
    --base "$REVIEWED" --model gpt-x --report "$WI/reviews/01-codex.md" "$WI" >/dev/null 2>&1)
assert_eq "codex --report-only REWORK exits 1" "1" "$?"
assert_eq "codex --report-only routes no rework" "code-reviewer {}" \
    "$(jq -r '"\(.stage) \(.attempts | tojson)"' "$W/$WI/state.json")"
assert_eq "codex --report-only adds no work-protocol entry" "$wp_before" "$(cat "$W/$WI/work-protocol.md")"
assert_eq "codex --model is passed as -m" "gpt-x" "$(grep -A1 -x -- -m "$SANDBOX/codex-cap.argv" | tail -1)"
assert_eq "codex --base sets the range in the prompt" "1" "$(grep -cF "git diff $REVIEWED...HEAD" "$SANDBOX/codex-cap.prompt")"
assert_eq "codex --report writes the report where asked" "1" "$(grep -c '^# Code Review: 900-x$' "$W/$WI/reviews/01-codex.md" 2>/dev/null || echo 0)"
(cd "$W" && PATH="$SANDBOX/bin-cap:$PATH" scripts/codex-review.sh --report-only "$WI" >/dev/null 2>&1)
assert_eq "codex without --model still passes -m from tiers.json" "$(jq -r .tiers.deep.codex "$REPO_ROOT/.agents/tiers.json")" \
    "$(grep -A1 -x -- -m "$SANDBOX/codex-cap.argv" | tail -1)"
(cd "$W" && PATH="$SANDBOX/bin-cap:$PATH" scripts/codex-review.sh --bogus "$WI" >/dev/null 2>&1)
assert_eq "codex-review.sh refuses an unknown flag with exit 4" "4" "$?"
(cd "$W" && PATH="$SANDBOX/bin-cap:$PATH" scripts/codex-review.sh --model --report-only "$WI" >/dev/null 2>&1)
assert_eq "codex-review.sh refuses a flag given as --model's value" "4" "$?"

# After a rebase the last reviewed SHA still resolves but is no longer an
# ancestor: a three-dot diff would silently widen the range to its merge base.
# commit-tree makes the diverged commit without touching the sandbox worktree.
DIVERGED="$(git -C "$W" commit-tree -p "$REVIEWED~1" -m "side commit" "$REVIEWED~1^{tree}")"
rm -f "$cap.prompt" "$SANDBOX/codex-cap.prompt"
(cd "$W" && GEMINI_REVIEW_BIN="$cap" scripts/code-review.sh --reviewer gemini --report-only --base "$DIVERGED" "$WI2" >/dev/null 2>&1)
assert_eq "a --base that is not an ancestor of HEAD exits 4" "4" "$?"
assert_eq "a diverged --base runs no reviewer" "no" "$([ -e "$cap.prompt" ] && echo yes || echo no)"
(cd "$W" && PATH="$SANDBOX/bin-cap:$PATH" scripts/codex-review.sh --report-only --base "$DIVERGED" "$WI" >/dev/null 2>&1)
assert_eq "codex: a --base that is not an ancestor of HEAD exits 4" "4" "$?"
assert_eq "codex: a diverged --base runs no reviewer" "no" "$([ -e "$SANDBOX/codex-cap.prompt" ] && echo yes || echo no)"

# An unwritable report path is refused before the reviewer runs, not reported as REWORK.
mkdir -p "$SANDBOX/ro" && chmod 555 "$SANDBOX/ro"
(cd "$W" && GEMINI_REVIEW_BIN="$cap" scripts/code-review.sh --reviewer gemini --report-only --report "$SANDBOX/ro/r.md" "$WI2" >/dev/null 2>&1)
assert_eq "an unwritable --report exits 4" "4" "$?"
assert_eq "an unwritable --report runs no reviewer" "no" "$([ -e "$cap.prompt" ] && echo yes || echo no)"
(cd "$W" && PATH="$SANDBOX/bin-cap:$PATH" scripts/codex-review.sh --report-only --report "$SANDBOX/ro/r.md" "$WI" >/dev/null 2>&1)
assert_eq "codex: an unwritable --report exits 4" "4" "$?"
jq -n '{verdict:"REWORK", summary:"s", findings:[]}' > "$SANDBOX/rework.json"
(cd "$W" && scripts/review-report.sh --report-only --result "$SANDBOX/rework.json" --report "$SANDBOX/ro/r.md" \
    --reviewer t --base main --via t >/dev/null 2>&1)
assert_eq "review-report.sh: a failed report write exits 4, not 1" "4" "$?"
chmod 755 "$SANDBOX/ro"

# --- the report is lint-clean whatever markdown the reviewer writes ----------
# Reviewer prose put a list straight after a sentence (MD032) in 160's reports.
jq -n '{verdict:"APPROVED", summary:"Reviewed it: a > b & c.\nFindings:\n* first\n*   second\nAfter the list.",
    verification:"# Heading in prose\nText with <T> and `Count > 0 && x<y>`   \n\n\n\n```\nList<T> a = b & c;\n```\nafter the fence",
    spec_compliance:null, probed:"1. one\n2. two\nend",
    findings:[{severity:"Minor", title:"Broken\nthing", detail:"Line one.\nSteps:\n- a\n- b\nDone.", file:"src/x.cs", line:3},
              {severity:"Minor", title:"Second", detail:"Just text.", file:null, line:null}]}' > "$SANDBOX/messy.json"
MESSY="$W/$WI/code-review.md"
(cd "$W" && scripts/review-report.sh --result "$SANDBOX/messy.json" --report "$MESSY" \
    --reviewer t --base main --via t >/dev/null 2>&1)
assert_eq "a list in reviewer prose gets a blank line before it" "[]" \
    "$(awk '/^- first$/ { print "[" prev "]" } { prev = $0 }' "$MESSY")"
assert_eq "headings in reviewer prose sit below the report's own" "1" "$(grep -c '^#### Heading in prose$' "$MESSY")"
assert_eq "a multi-line finding detail stays inside its list item" "1" "$(grep -c '^  - a$' "$MESSY")"
# 162's report showed `a &amp; b` and `Count &gt; 0`: only a tag-opening `<`
# outside code needs escaping.
assert_eq "'>' and '&' in prose are left as written" "1" "$(grep -cF 'Reviewed it: a > b & c.' "$MESSY")"
assert_eq "'<' in prose is escaped, code spans are untouched" "1" \
    "$(grep -cF 'Text with \<T> and `Count > 0 && x<y>`' "$MESSY")"
assert_eq "code fences are untouched" "1" "$(grep -cxF 'List<T> a = b & c;' "$MESSY")"
assert_eq "the report contains no HTML entities" "0" "$(grep -cE '&(amp|lt|gt);' "$MESSY")"
if command -v npx >/dev/null 2>&1 \
    && out="$(cd "$SANDBOX" && timeout 120 npx --yes markdownlint-cli2@0.20.0 --config "$REPO_ROOT/.markdownlint.json" "$MESSY" 2>&1)"; then
    ok "the rendered report passes markdownlint"
elif command -v npx >/dev/null 2>&1; then
    bad "the rendered report passes markdownlint" "$out"
else
    echo "  SKIP the rendered report passes markdownlint (no npx)"
fi

# --- the embedded diff is capped, whole files first ---------------------------
PRE_SIZES="$(git -C "$W" rev-parse HEAD)"
head -c 6000 /dev/zero | tr '\0' 'x' | fold -w 80 > "$W/big.txt"
echo small > "$W/small.txt"
git -C "$W" add -A && git -C "$W" commit -qm sizes
out="$(cd "$W" && REVIEW_DIFF_MAX_BYTES=3000 scripts/review-diff.sh "$PRE_SIZES")"
case "$out" in *"+small"*"## Diff truncated"*"- big.txt"*) ok "an oversized file is listed, not embedded, and smaller files still are" ;;
    *) bad "an oversized file is listed, not embedded, and smaller files still are" "$(printf '%s' "$out" | tail -8)" ;; esac
case "$(cd "$W" && scripts/review-diff.sh "$PRE_SIZES")" in *"Diff truncated"*) bad "a diff under the cap is embedded whole" ;;
    *) ok "a diff under the cap is embedded whole" ;; esac

# Pin the harness: the doctor exits 1 for any missing tool too, so assert on the
# smoke-test line itself, and keep WORKFLOW_HARNESS from routing to a live claude.
stub="$(make_stub agy-doctor usage)"
out="$(WORKFLOW_HARNESS=claude GEMINI_REVIEW_BIN="$stub" \
    "$REPO_ROOT/scripts/agent-doctor.sh" --reviewer-smoke --harness claude 2>&1)"
case "$out" in *"review invocation does not work"*) ok "agent-doctor --reviewer-smoke fails on a misconfigured review CLI" ;;
    *) bad "agent-doctor --reviewer-smoke fails on a misconfigured review CLI" "$out" ;; esac

# --- UAT artifact freshness ignores test-only commits -----------------------
R="$SANDBOX/fresh"
mkdir -p "$R/src/Oocx.TfPlan2Md" "$R/src/tests/Oocx.TfPlan2Md.TUnit"
git -C "$R" init -q
git -C "$R" config user.email t@t.t
git -C "$R" config user.name t
echo a > "$R/src/Oocx.TfPlan2Md/Renderer.cs"
echo a > "$R/src/tests/Oocx.TfPlan2Md.TUnit/RendererTests.cs"
git -C "$R" add -A && git -C "$R" commit -qm base
printf 'Generated by tfplan2md 1.0.0 (%s) on today\n' "$(git -C "$R" rev-parse --short HEAD)" > "$R/artifact.md"
git -C "$R" add -A && git -C "$R" commit -qm artifact
echo b >> "$R/src/tests/Oocx.TfPlan2Md.TUnit/RendererTests.cs"
git -C "$R" commit -qam "test only"

freshness() {
    (
        cd "$R" || exit 9
        log_info() { :; }; log_warn() { :; }; log_error() { :; }
        # shellcheck source=scripts/uat-helpers.sh
        . "$REPO_ROOT/scripts/uat-helpers.sh"
        check_artifact_freshness artifact.md
    )
}
freshness
assert_eq "a test-only commit does not make UAT artifacts stale" "0" "$?"
echo b >> "$R/src/Oocx.TfPlan2Md/Renderer.cs"
git -C "$R" commit -qam "product change"
freshness
assert_eq "a product source commit still makes UAT artifacts stale" "1" "$?"

# --- uat-run.sh --check-only: preconditions only, lock file tolerated -------
if git -C "$REPO_ROOT" check-ignore -q docs/features/000-x/state.json.lock; then
    ok "state.json.lock is git-ignored"
else
    bad "state.json.lock is git-ignored" "add it to .gitignore; uat-run.sh refuses a dirty tree"
fi

mkdir -p "$R/scripts" "$R/docs/features/001-x"
cp "$REPO_ROOT"/scripts/{uat-run.sh,uat-helpers.sh,env-paths.sh} "$R/scripts/"
git -C "$R" checkout -q -b feature/001-x
echo '{}' > "$R/docs/features/001-x/state.json"
printf 'Generated by tfplan2md 1.0.0 (%s) on today\n' "$(git -C "$R" rev-parse --short HEAD)" > "$R/artifact.md"
git -C "$R" add -A && git -C "$R" commit -qm "fresh artifact"
# Not git-ignored in this sandbox, so this exercises uat-run.sh's own filter.
touch "$R/docs/features/001-x/state.json.lock"
uat_check() { (cd "$R" && scripts/uat-run.sh --report artifact.md --check-only --platform github >/dev/null 2>&1); }
uat_check
assert_eq "uat-run --check-only passes with fresh artifacts and a stray state.json.lock" "0" "$?"
echo dirty > "$R/stray.txt"
uat_check
assert_eq "uat-run --check-only still refuses a genuinely dirty tree" "1" "$?"
rm "$R/stray.txt"
echo c >> "$R/src/Oocx.TfPlan2Md/Renderer.cs"
git -C "$R" commit -qam "product change after artifact"
uat_check
assert_eq "uat-run --check-only refuses a stale artifact" "1" "$?"

# --- the snapshot guard watches the path snapshots actually live in ---------
S="$SANDBOX/snap"
SNAP_DIR="src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots"
mkdir -p "$S/scripts" "$S/$SNAP_DIR"
cp "$REPO_ROOT/scripts/validate-snapshot-changes.sh" "$S/scripts/"
git -C "$S" init -q -b main
git -C "$S" config user.email t@t.t
git -C "$S" config user.name t
echo a > "$S/$SNAP_DIR/x.md"
git -C "$S" add -A && git -C "$S" commit -qm base
git -C "$S" checkout -q -b feature/x
echo b >> "$S/$SNAP_DIR/x.md"
git -C "$S" commit -qam "change snapshot"
(cd "$S" && scripts/validate-snapshot-changes.sh --base-ref main >/dev/null 2>&1)
assert_eq "a snapshot change without SNAPSHOT_UPDATE_OK is refused" "1" "$?"
git -C "$S" commit -q --allow-empty -m "test: justify snapshots SNAPSHOT_UPDATE_OK"
(cd "$S" && scripts/validate-snapshot-changes.sh --base-ref main >/dev/null 2>&1)
assert_eq "a snapshot change with SNAPSHOT_UPDATE_OK passes" "0" "$?"

echo
echo "$pass passed, $fail failed"
[ "$fail" -eq 0 ]
