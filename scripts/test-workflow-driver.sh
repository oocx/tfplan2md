#!/usr/bin/env bash
# Exercise the workflow state machine in a throwaway repository.
#
# The driver decides whether roles are skipped and whether gates can be
# bypassed, so it needs coverage that does not depend on anyone remembering to
# check by hand. Every case here corresponds to a defect that a code review
# found in the driver, or to a rule the design depends on.
#
# Usage: scripts/test-workflow-driver.sh
set -uo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=scripts/env-paths.sh
. "$REPO_ROOT/scripts/env-paths.sh"
SANDBOX="$(mktemp -d)"
trap 'rm -rf "$SANDBOX"' EXIT

pass=0
fail=0

ok()   { printf '  \033[32mPASS\033[0m %s\n' "$1"; pass=$((pass + 1)); }
bad()  { printf '  \033[31mFAIL\033[0m %s\n     %s\n' "$1" "${2:-}"; fail=$((fail + 1)); }

# assert_eq <description> <expected> <actual>
assert_eq() {
    if [ "$2" = "$3" ]; then ok "$1"; else bad "$1" "expected '$2', got '$3'"; fi
}

# assert_exit <description> <expected-code> <command...>
assert_exit() {
    local desc=$1 want=$2; shift 2
    "$@" >/dev/null 2>&1
    local got=$?
    if [ "$got" -eq "$want" ]; then ok "$desc"; else bad "$desc" "expected exit $want, got $got"; fi
}

# Build a fresh repo with the workflow tooling and one work item.
# new_repo <type> <slug> <stage> [file-to-touch]
new_repo() {
    local type=$1 slug=$2 stage=$3 touch_file=${4:-README.md}
    local dir="$SANDBOX/$RANDOM$RANDOM"
    mkdir -p "$dir"
    cp -r "$REPO_ROOT/.agents" "$dir/"
    mkdir -p "$dir/scripts"
    cp "$REPO_ROOT"/scripts/{env-paths.sh,workflow-lib.sh,workflow-next.sh,workflow-gate.sh,wp-append.sh} "$dir/scripts/"

    git -C "$dir" init -q
    git -C "$dir" config user.email t@t.t
    git -C "$dir" config user.name t
    git -C "$dir" checkout -q -b main
    echo base > "$dir/README.md"
    git -C "$dir" add -A >/dev/null
    git -C "$dir" commit -qm "base"

    local folder
    folder="$(jq -r --arg t "$type" '.types[$t].folder' "$dir/.agents/workflow.json")"
    local prefix
    prefix="$(jq -r --arg t "$type" '.types[$t].branch_prefix' "$dir/.agents/workflow.json")"
    git -C "$dir" checkout -q -b "$prefix/$slug"

    mkdir -p "$dir/$folder/$slug"
    printf '# Work Protocol\n\n## Agent Work Log\n' > "$dir/$folder/$slug/work-protocol.md"
    jq -n --arg t "$type" --arg s "$slug" --arg st "$stage" \
        '{type:$t, slug:$s, stage:$st, status:"running",
          gates:{spec:"n/a", arch:"n/a", uat:"n/a"},
          attempts:{}, open_questions:[]}' > "$dir/$folder/$slug/state.json"

    mkdir -p "$(dirname "$dir/$touch_file")"
    echo change >> "$dir/$touch_file"
    git -C "$dir" add -A >/dev/null
    git -C "$dir" commit -qm "work"
    echo "$dir"
}

stage_of() { jq -r '.stage' "$(find "$1/docs" -name state.json | head -1)"; }
set_gate() {
    local f; f="$(find "$1/docs" -name state.json | head -1)"
    local t; t="$(mktemp)"
    jq --arg g "$2" --arg v "$3" '.gates[$g] = $v' "$f" > "$t" && mv "$t" "$f"
}
set_contested() {
    local f; f="$(find "$1/docs" -name state.json | head -1)"
    local t; t="$(mktemp)"
    jq --argjson v "$2" '.arch_contested = $v' "$f" > "$t" && mv "$t" "$f"
}
gate_of()  { jq -r --arg g "$2" '.gates[$g]' "$(find "$1/docs" -name state.json | head -1)"; }
attempts_of() { jq -r --arg s "$2" '.attempts[$s] // 0' "$(find "$1/docs" -name state.json | head -1)"; }

echo "Workflow driver"
echo

# --- stage advancement ------------------------------------------------------
R="$(new_repo feature 900-test requirements-engineer)"
assert_eq "feature starts at requirements-engineer" "requirements-engineer" "$(stage_of "$R")"

(cd "$R" && scripts/wp-append.sh --role "Requirements Engineer" --summary s) >/dev/null 2>&1
assert_eq "completing a stage advances to the next" "architect" "$(stage_of "$R")"
assert_eq "a gate declared always:true opens on completion" "pending" "$(gate_of "$R" spec)"
assert_exit "workflow-next blocks while a gate is pending" 2 \
    env -C "$R" scripts/workflow-next.sh

# --- a rejected gate must not unblock the run (Blocker) ---------------------
(cd "$R" && scripts/wp-append.sh --gate spec --decision rejected) >/dev/null 2>&1
assert_eq "rejection routes back to the gate's owning role" "requirements-engineer" "$(stage_of "$R")"
assert_eq "rejection counts an attempt" "1" "$(attempts_of "$R" requirements-engineer)"
# The original defect was not the stored label but the consequence: a stored
# "rejected" was simply not "pending", so the run walked straight past the gate
# into the stage the gate exists to guard.
if [ "$(stage_of "$R")" = "architect" ]; then
    bad "a rejection does not let the run enter the guarded stage" "stage advanced to architect anyway"
else
    ok "a rejection does not let the run enter the guarded stage"
fi
assert_exit "the run proceeds to redo the rejected stage" 0 \
    env -C "$R" scripts/workflow-next.sh

(cd "$R" && scripts/wp-append.sh --role "Requirements Engineer" --summary s2) >/dev/null 2>&1
assert_eq "the gate reopens after the rework" "pending" "$(gate_of "$R" spec)"
(cd "$R" && scripts/wp-append.sh --gate spec --decision approved) >/dev/null 2>&1
assert_eq "approval clears the gate" "approved" "$(gate_of "$R" spec)"
assert_exit "the run continues once approved" 0 env -C "$R" scripts/workflow-next.sh

# --- only the current stage's role may complete it (Blocker) ---------------
assert_exit "a --role that is not the current stage is refused" 1 \
    env -C "$R" scripts/wp-append.sh --role "Developer" --summary wrong
assert_eq "the refused append did not advance the stage" "architect" "$(stage_of "$R")"

# --- gate decisions are validated -------------------------------------------
assert_exit "an unrecognised decision on a yes/no gate is refused" 1 \
    env -C "$R" scripts/wp-append.sh --gate spec --decision "maybe later"
# A gate can only be decided while it is open. Pre-approving a gate that is
# still "n/a" would remove a mandatory human decision from the run.
R2="$(new_repo feature 901-arch architect)"
assert_exit "a decision on a gate that is not open is refused" 1 \
    env -C "$R2" scripts/wp-append.sh --gate arch --decision "Option B"
set_contested "$R2" true
(cd "$R2" && scripts/wp-append.sh --role Architect --summary s) >/dev/null 2>&1
assert_eq "a contested architecture opens the gate" "pending" "$(gate_of "$R2" arch)"
(cd "$R2" && scripts/wp-append.sh --gate arch --decision "Option B: streaming") >/dev/null 2>&1
assert_eq "the architecture gate accepts a choice" "chosen: Option B: streaming" "$(gate_of "$R2" arch)"

R2b="$(new_repo feature 910-archauto architect)"
set_contested "$R2b" false
(cd "$R2b" && scripts/wp-append.sh --role Architect --summary s) >/dev/null 2>&1
assert_eq "an uncontested architecture does not open the gate" "n/a" "$(gate_of "$R2b" arch)"

# --- UAT gate opens before its stage (Blocker) ------------------------------
# The Maintainer is asked to approve the rendered output in the UAT PRs, so the
# gate must be decided AFTER the UAT Tester has created them, not before.
UAT_PATH="src/Oocx.TfPlan2Md/MarkdownGeneration/Renderer.cs"
R3="$(new_repo feature 902-uat uat-tester "$UAT_PATH")"
assert_exit "a UAT-triggering diff dispatches the UAT Tester" 0 \
    env -C "$R3" scripts/workflow-next.sh
assert_eq "UAT is flagged required, not yet decidable" "required" "$(gate_of "$R3" uat)"
(cd "$R3" && scripts/wp-append.sh --role "UAT Tester" --summary s) >/dev/null 2>&1
assert_eq "the gate opens once the PRs exist" "pending" "$(gate_of "$R3" uat)"
assert_exit "the run blocks on the open UAT gate" 2 env -C "$R3" scripts/workflow-next.sh
(cd "$R3" && scripts/wp-append.sh --gate uat --decision failed) >/dev/null 2>&1
assert_eq "a UAT failure routes to the Developer" "developer" "$(stage_of "$R3")"

R4="$(new_repo feature 903-nouat uat-tester "docs/notes.md")"
(cd "$R4" && scripts/workflow-next.sh) >/dev/null 2>&1
assert_eq "skipping UAT preserves the release stage" "release-manager" "$(stage_of "$R4")"
assert_eq "the skip is recorded" "not-required" "$(gate_of "$R4" uat)"

# --- model tiers and escalation ---------------------------------------------
R5="$(new_repo feature 904-esc developer)"
assert_eq "developer starts at deep tier (claude)" "opus" \
    "$( (cd "$R5" && scripts/workflow-next.sh --json) | jq -r '.model')"
assert_eq "developer uses medium effort for opus (claude)" "medium" \
    "$( (cd "$R5" && scripts/workflow-next.sh --json) | jq -r '.effort')"
assert_eq "developer starts at deep tier (gemini)" "gemini-4-neon" \
    "$( (cd "$R5" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.model')"
assert_eq "developer uses high effort for neon (gemini)" "high" \
    "$( (cd "$R5" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.effort')"

R5_RE="$(new_repo feature 924-re-effort requirements-engineer)"
assert_eq "requirements-engineer uses high effort (claude)" "high" \
    "$( (cd "$R5_RE" && scripts/workflow-next.sh --json) | jq -r '.effort')"
assert_eq "requirements-engineer uses high effort (gemini)" "high" \
    "$( (cd "$R5_RE" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.effort')"

R5_AR="$(new_repo feature 925-ar-effort architect)"
assert_eq "architect uses high effort (claude)" "high" \
    "$( (cd "$R5_AR" && scripts/workflow-next.sh --json) | jq -r '.effort')"
assert_eq "architect uses high effort (gemini)" "high" \
    "$( (cd "$R5_AR" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.effort')"

R5b="$(new_repo website 904-esc-std web-designer)"
assert_eq "web-designer starts at standard tier (claude)" "sonnet" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --json) | jq -r '.model')"
assert_eq "web-designer has no explicit effort at standard tier" "null" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --json) | jq -r '.effort // "null"')"
assert_eq "web-designer starts at standard tier (gemini)" "gemini-4-hydrogen" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.model')"
(cd "$R5b" && scripts/wp-append.sh --rework web-designer --reason r) >/dev/null 2>&1
assert_eq "web-designer escalates one tier after rework (claude)" "opus" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --json) | jq -r '.model')"
assert_eq "web-designer gets deep tier effort after escalation (claude)" "medium" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --json) | jq -r '.effort')"
assert_eq "web-designer escalates one tier after rework (gemini)" "gemini-4-neon" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.model')"
assert_eq "web-designer gets deep tier effort after escalation (gemini)" "high" \
    "$( (cd "$R5b" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.effort')"

# --- the reviewer runs in the paired cross-family model --------------------
R6="$(new_repo feature 905-review code-reviewer)"
assert_eq "claude orchestrator pairs code-reviewer with gemini" "gemini" \
    "$( (cd "$R6" && scripts/workflow-next.sh --harness claude --json) | jq -r '.harness')"
assert_eq "claude orchestrator uses gemini neon reviewer" "gemini-4-neon" \
    "$( (cd "$R6" && scripts/workflow-next.sh --harness claude --json) | jq -r '.model')"
assert_eq "gemini orchestrator pairs code-reviewer with claude" "claude" \
    "$( (cd "$R6" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.harness')"
assert_eq "gemini orchestrator uses claude opus reviewer" "opus" \
    "$( (cd "$R6" && scripts/workflow-next.sh --harness gemini --json) | jq -r '.model')"

# --- other workflow types ---------------------------------------------------
R7="$(new_repo workflow 906-wf workflow-engineer)"
(cd "$R7" && scripts/wp-append.sh --role "Workflow Engineer" --summary s) >/dev/null 2>&1
assert_eq "a workflow item goes straight to release" "release-manager" "$(stage_of "$R7")"
assert_eq "no spec gate opens for a workflow item" "n/a" "$(gate_of "$R7" spec)"

# A workflow item that incidentally touches a user-visible path must not be
# reported as needing UAT: its stage list has no uat-tester to act on it.
R7b="$(new_repo workflow 912-wfweb workflow-engineer "website/src/_data/x.js")"
assert_exit "a workflow item is never a UAT candidate" 1 \
    env -C "$R7b" scripts/workflow-gate.sh uat

# Both first stages run deep: a wrong requirement and a misdiagnosed root cause
# propagate through every later stage alike.
R8b="$(new_repo fix 914-tier issue-analyst)"
assert_eq "a bug workflow opens at the deep tier" "opus" \
    "$( (cd "$R8b" && scripts/workflow-next.sh --json) | jq -r '.model')"

R8="$(new_repo fix 907-bug issue-analyst)"
(cd "$R8" && scripts/wp-append.sh --role "Issue Analyst" --summary s) >/dev/null 2>&1
assert_eq "a bug fix goes from analysis to the developer" "developer" "$(stage_of "$R8")"

# --- questions never block --------------------------------------------------
R9="$(new_repo feature 908-q developer)"
assert_exit "a question requires the assumption in force" 1 \
    env -C "$R9" scripts/wp-append.sh --question "why?"
(cd "$R9" && scripts/wp-append.sh --question "why?" --assumed "because") >/dev/null 2>&1
assert_eq "a recorded question does not change the stage" "developer" "$(stage_of "$R9")"
assert_exit "the run continues after a question" 0 env -C "$R9" scripts/workflow-next.sh

# --- the retrospective runs after release and can resume without its branch --
for wt in feature fix; do
    LAST="$(jq -r --arg t "$wt" '.types[$t].stages[-1]' .agents/workflow.json)"
    assert_eq "$wt ends with the retrospective" "retrospective" "$LAST"
    IDX_R="$(jq -r --arg t "$wt" '.types[$t].stages | index("retrospective")' .agents/workflow.json)"
    IDX_M="$(jq -r --arg t "$wt" '.types[$t].stages | index("release-manager")' .agents/workflow.json)"
    if [ "$IDX_M" -lt "$IDX_R" ]; then
        ok "$wt runs the retrospective after release"
    else
        bad "$wt runs the retrospective after release" "release is at $IDX_M, retrospective at $IDX_R"
    fi
done

R_FIX_CLEAN="$(new_repo fix 922-clean-fix retrospective)"
if (cd "$R_FIX_CLEAN" && scripts/workflow-next.sh) 2>&1 | grep -q "skipping retrospective"; then
    ok "clean one-shot bug fix skips retrospective"
else
    bad "clean one-shot bug fix skips retrospective" "expected skipping retrospective note"
fi
assert_eq "skipping retrospective does not dirty state.json" "" \
    "$(git -C "$R_FIX_CLEAN" status --porcelain)"
assert_eq "force-retrospective dispatches retrospective on clean bug fix" "retrospective" \
    "$( (cd "$R_FIX_CLEAN" && scripts/workflow-next.sh --force-retrospective --json) | jq -r '.stage')"

R_FIX_FRICTION="$(new_repo fix 923-friction-fix retrospective)"
(cd "$R_FIX_FRICTION" && scripts/wp-append.sh --question "is X?" --assumed "yes") >/dev/null 2>&1
assert_eq "bug fix with open_questions runs retrospective" "retrospective" \
    "$( (cd "$R_FIX_FRICTION" && scripts/workflow-next.sh --json) | jq -r '.stage')"

# --- the attempt cap must be enforced, not merely documented ---------------
R13="$(new_repo feature 915-cap developer)"
(cd "$R13" && scripts/wp-append.sh --rework code-reviewer --reason a) >/dev/null 2>&1
(cd "$R13" && scripts/wp-append.sh --rework code-reviewer --reason b) >/dev/null 2>&1
assert_exit "the third rework blocks the run" 3 \
    env -C "$R13" scripts/wp-append.sh --rework code-reviewer --reason c
assert_eq "the run is marked blocked" "blocked" \
    "$(jq -r '.status' "$(find "$R13/docs" -name state.json | head -1)")"
assert_exit "a blocked run will not dispatch" 2 env -C "$R13" scripts/workflow-next.sh

# --- rework routing ---------------------------------------------------------
R14="$(new_repo feature 916-route developer)"
assert_exit "an unknown rework target is refused" 1 \
    env -C "$R14" scripts/wp-append.sh --rework not-a-real-stage
(cd "$R14" && scripts/wp-append.sh --rework requirements-engineer --reason "spec gap") >/dev/null 2>&1
assert_eq "an unmapped stage reworks to itself, not the Developer" "requirements-engineer" \
    "$(stage_of "$R14")"

# --- a rejection cannot be erased by the role re-running -------------------
R15="$(new_repo feature 917-sticky architect)"
set_contested "$R15" true
(cd "$R15" && scripts/wp-append.sh --role Architect --summary s) >/dev/null 2>&1
(cd "$R15" && scripts/wp-append.sh --gate arch --decision rejected) >/dev/null 2>&1
assert_eq "rejection sends the architecture back to the Architect" "architect" "$(stage_of "$R15")"
# The Architect re-runs and now judges it uncontested. That must not clear the
# Maintainer's rejection.
set_contested "$R15" false
(cd "$R15" && scripts/wp-append.sh --role Architect --summary s2) >/dev/null 2>&1
assert_eq "a rejected gate reopens even when the role now says uncontested" "pending" \
    "$(gate_of "$R15" arch)"

# --- repeated entries must not produce duplicate markdown headings ---------
# A role logs again on every rework. Bare repeats trip markdownlint MD024,
# which PR validation runs, so every rework loop would fail the build.
R12="$(new_repo feature 913-dup requirements-engineer)"
(cd "$R12" && scripts/wp-append.sh --role "Requirements Engineer" --summary a) >/dev/null 2>&1
(cd "$R12" && scripts/wp-append.sh --gate spec --decision rejected) >/dev/null 2>&1
(cd "$R12" && scripts/wp-append.sh --role "Requirements Engineer" --summary b) >/dev/null 2>&1
WP12="$(find "$R12/docs" -name work-protocol.md | head -1)"
assert_eq "a repeated role entry gets a distinct heading" "1" \
    "$(grep -c '^### Requirements Engineer (round 2)$' "$WP12")"
assert_eq "the original heading is untouched" "1" \
    "$(grep -c '^### Requirements Engineer$' "$WP12")"
# The numbered heading must still satisfy the completeness matcher. The check
# as a whole still fails here — a feature workflow needs four roles — so
# assert on this role's row rather than the overall exit code.
assert_eq "the completeness matcher accepts a numbered heading" "1" \
    "$( (cd "$R12" && scripts/workflow-gate.sh work-protocol 2>&1) | grep -c '^  ok    Requirements Engineer$')"

# --- website work must not bypass the UAT gate -----------------------------
# Inferring "has a UAT gate" from "schedules uat-tester" exempted the one type
# whose entire purpose is user-visible change.
R16="$(new_repo website 918-site web-designer "website/src/pages/index.njk")"
assert_exit "a website change is a UAT candidate" 0 \
    env -C "$R16" scripts/workflow-gate.sh uat
(cd "$R16" && scripts/wp-append.sh --role "Web Designer" --summary s) >/dev/null 2>&1
assert_eq "completing the Web Designer opens the UAT gate" "pending" "$(gate_of "$R16" uat)"
assert_exit "the website run blocks on that gate" 2 env -C "$R16" scripts/workflow-next.sh

R17="$(new_repo workflow 919-wfonly workflow-engineer "website/src/pages/x.njk")"
assert_exit "a workflow item is still never a UAT candidate" 1 \
    env -C "$R17" scripts/workflow-gate.sh uat

# --- release notes are checked before the PR, workflow items included -------
assert_exit "the release gate fails a workflow item without release-notes.md" 1 \
    env -C "$R17" scripts/workflow-gate.sh release-notes
touch "$(find "$R17/docs" -name state.json -printf '%h')/release-notes.md"
assert_exit "the release gate passes once release-notes.md exists" 0 \
    env -C "$R17" scripts/workflow-gate.sh release-notes

# --- a repeatedly rejected gate must stop the run --------------------------
R18="$(new_repo feature 920-gcap requirements-engineer)"
for i in 1 2; do
    (cd "$R18" && scripts/wp-append.sh --role "Requirements Engineer" --summary "s$i") >/dev/null 2>&1
    (cd "$R18" && scripts/wp-append.sh --gate spec --decision rejected) >/dev/null 2>&1
done
(cd "$R18" && scripts/wp-append.sh --role "Requirements Engineer" --summary s3) >/dev/null 2>&1
assert_exit "the third gate rejection blocks the run" 3 \
    env -C "$R18" scripts/wp-append.sh --gate spec --decision rejected
assert_eq "the run is marked blocked" "blocked" \
    "$(jq -r '.status' "$(find "$R18/docs" -name state.json | head -1)")"

# --- regeneration must remove a deleted role and emit effort ----------------
R19="$(new_repo feature 921-stale developer)"
cp "$R19/.agents/roles/developer.md" "$R19/.agents/roles/obsolete-role.md"
sed -i 's/^name: Developer/name: Obsolete Role/' "$R19/.agents/roles/obsolete-role.md"
cp "$REPO_ROOT/scripts/sync-agent-config.sh" "$R19/scripts/"
(cd "$R19" && scripts/sync-agent-config.sh) >/dev/null 2>&1
assert_eq "generated requirements-engineer pins effort: high" "1" \
    "$(grep -c '^effort: high$' "$R19/.claude/agents/requirements-engineer.md")"
assert_eq "generated architect pins effort: high" "1" \
    "$(grep -c '^effort: high$' "$R19/.claude/agents/architect.md")"
assert_eq "generated developer pins effort: medium" "1" \
    "$(grep -c '^effort: medium$' "$R19/.claude/agents/developer.md")"
assert_eq "generated release-manager omits effort when unset" "0" \
    "$(grep -c '^effort:' "$R19/.claude/agents/release-manager.md" || true)"
rm "$R19/.agents/roles/obsolete-role.md"
(cd "$R19" && scripts/sync-agent-config.sh) >/dev/null 2>&1
if [ -f "$R19/.claude/agents/obsolete-role.md" ]; then
    bad "regeneration removes a deleted role" "stale generated agent survived"
else
    ok "regeneration removes a deleted role"
fi

# --- work-protocol completeness --------------------------------------------
R10="$(new_repo workflow 909-gate release-manager)"
assert_exit "release is refused while a required role has no entry" 1 \
    env -C "$R10" scripts/workflow-gate.sh work-protocol

# The Release Manager runs the check before doing its work, so requiring its own
# entry would make every release fail on itself.
if grep -q 'release-manager' <(jq -r '.types[].gate_blocking_stages[]' "$R10/.agents/workflow.json"); then
    bad "the release check does not require the Release Manager's own entry" "release-manager is gate-blocking"
else
    ok "the release check does not require the Release Manager's own entry"
fi

# An undecided gate must fail the pre-release check, not merely be printed.
R11="$(new_repo feature 911-openg release-manager)"
set_gate "$R11" spec pending
assert_exit "an undecided gate fails the pre-release check" 1 \
    env -C "$R11" scripts/workflow-gate.sh gates

# A same-family review fallback must surface at the next gate, not only in the
# log: feature 159 ran both reviews in the implementer's family unnoticed.
R12="$(new_repo workflow 915-fallback release-manager)"
WP12="$(find "$R12/docs" -name work-protocol.md | head -1)"
printf '\n### Workflow Engineer\n\n- **Summary:** a reviewer: same-family-fallback is now loud\n' >> "$WP12"
assert_exit "prose that mentions same-family-fallback is not a fallback" 0 \
    env -C "$R12" scripts/workflow-gate.sh work-protocol
printf -- '- **Problems Encountered:** reviewer: same-family-fallback\n' >> "$WP12"
assert_exit "an unexplained same-family review fails the pre-release check" 1 \
    env -C "$R12" scripts/workflow-gate.sh work-protocol
(cd "$R12" && scripts/wp-append.sh --question "Code review ran same-family: agy failed" \
    --assumed "Opus subagent review is acceptable") >/dev/null 2>&1
assert_exit "a same-family review recorded as an open question passes" 0 \
    env -C "$R12" scripts/workflow-gate.sh work-protocol

# --- UAT trigger paths ------------------------------------------------------
# Feature 159 changed rendering under Providers/ and Platforms/ and was first
# reported as needing no UAT.
for p in "src/Oocx.TfPlan2Md/Providers/AzureRM/Renderer.cs" \
         "src/Oocx.TfPlan2Md/Platforms/AzureDevOps/Renderer.cs" \
         "src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/x.md"; do
    R13="$(new_repo feature 916-uatpath developer "$p")"
    assert_exit "a change to $p requires UAT" 0 env -C "$R13" scripts/workflow-gate.sh uat
done
R14="$(new_repo feature 917-testonly developer "src/tests/Oocx.TfPlan2Md.TUnit/RendererTests.cs")"
assert_exit "a test-code-only change does not require UAT" 1 env -C "$R14" scripts/workflow-gate.sh uat

# --- stage cost is recorded, not estimated ---------------------------------
R15="$(new_repo workflow 918-cost workflow-engineer)"
(cd "$R15" && scripts/wp-append.sh --role "Workflow Engineer" --summary s \
    --tokens 150k --duration "9 min") >/dev/null 2>&1
WP15="$(find "$R15/docs" -name work-protocol.md | head -1)"
assert_eq "--tokens/--duration are written into the entry" "1" \
    "$(grep -c '^- \*\*Cost:\*\* 150k tokens, 9 min$' "$WP15")"
(cd "$R15" && scripts/wp-append.sh --tokens 80k --duration "24 min") >/dev/null 2>&1
assert_eq "the driver can attach a cost to the latest entry" "1" \
    "$(grep -c '^- \*\*Cost:\*\* 80k tokens, 24 min$' "$WP15")"

# Feature 163: five entries had no cost, so the retrospective could not total it.
R20="$(new_repo workflow 920-costgate release-manager)"
WP20="$(find "$R20/docs" -name work-protocol.md | head -1)"
printf '**Created:** 2026-12-06\n\n### Workflow Engineer\n\n- **Summary:** s\n' >> "$WP20"
assert_exit "an entry without a Cost line fails the pre-release check" 1 \
    env -C "$R20" scripts/workflow-gate.sh work-protocol
(cd "$R20" && scripts/wp-append.sh --cost-unavailable "harness reported no usage") >/dev/null 2>&1
assert_eq "--cost-unavailable records the reason" "1" \
    "$(grep -c '^- \*\*Cost:\*\* unavailable (harness reported no usage)$' "$WP20")"
assert_exit "an entry with an unavailable cost passes" 0 \
    env -C "$R20" scripts/workflow-gate.sh work-protocol
R21="$(new_repo workflow 921-costold release-manager)"
WP21="$(find "$R21/docs" -name work-protocol.md | head -1)"
printf '**Created:** 2026-12-05\n\n### Workflow Engineer\n\n- **Summary:** s\n' >> "$WP21"
assert_exit "an item created before the cost rule is not blocked by it" 0 \
    env -C "$R21" scripts/workflow-gate.sh work-protocol

# --- accepted findings need a follow-up ------------------------------------
# Feature 163: three untested rules were accepted at the attempt cap and shipped
# with no item to fix them.
R22="$(new_repo feature 922-accept developer)"
assert_exit "accepting a finding without a follow-up is refused" 1 \
    env -C "$R22" scripts/wp-append.sh --accept-finding "F2a rules untested"
(cd "$R22" && scripts/wp-append.sh --accept-finding "F2a rules untested" --follow-up "#999") >/dev/null 2>&1
assert_eq "an accepted finding is stored with its follow-up" "#999" \
    "$(jq -r '.accepted_findings[0].follow_up' "$(find "$R22/docs" -name state.json | head -1)")"
assert_eq "gate status lists accepted findings" "1" \
    "$( (cd "$R22" && scripts/workflow-gate.sh status) | grep -c 'follow-up: #999')"

# --- user-visible questions come first at the gate ---------------------------
# Feature 163: an assumption about what users see went unanswered at the spec
# gate and came back as a specification change at UAT.
R23="$(new_repo feature 923-visible requirements-engineer)"
(cd "$R23" && scripts/wp-append.sh --question "plain?" --assumed "a" \
    && scripts/wp-append.sh --question "inline or Large values?" --assumed "inline" --visible) >/dev/null 2>&1
set_gate "$R23" spec pending
OUT23="$( (cd "$R23" && scripts/workflow-next.sh --harness claude) 2>&1)"
assert_eq "a visible question is listed under the explicit-answer heading" "inline or Large values?" \
    "$(printf '%s\n' "$OUT23" | sed -n '/the answer changes what users see/{n;p;}' | sed 's/^  - //')"
assert_eq "a plain question is listed separately" "1" \
    "$(printf '%s\n' "$OUT23" | grep -c '^Other questions accumulated')"

echo
echo "$pass passed, $fail failed"
[ "$fail" -eq 0 ]
