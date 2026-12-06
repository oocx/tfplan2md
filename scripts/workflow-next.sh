#!/usr/bin/env bash
# Resolve the next stage of the current work item and print everything needed
# to run it. Deterministic and cheap: this is what makes an unattended run
# resumable from a cold session.
#
# Usage:
#   scripts/workflow-next.sh          what to run next
#   scripts/workflow-next.sh --json   the same, as JSON
#   scripts/workflow-next.sh --harness <claude|gemini>
#   scripts/workflow-next.sh --work-item docs/features/NNN-slug
#       resume a post-release stage after the source branch has been deleted
#   scripts/workflow-next.sh --force-retrospective
#       force running Retrospective even for a clean one-shot bug fix
set -euo pipefail
# shellcheck source=scripts/workflow-lib.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/workflow-lib.sh"

require_jq

AS_JSON=0
FORCE_RETROSPECTIVE=0
ORCHESTRATOR="${WORKFLOW_HARNESS:-claude}"
WORK_ITEM_OVERRIDE="${WORK_ITEM_OVERRIDE:-}"
while [ $# -gt 0 ]; do
    case "$1" in
        --json) AS_JSON=1; shift ;;
        --force-retrospective) FORCE_RETROSPECTIVE=1; shift ;;
        --harness)
            [ $# -ge 2 ] || die "--harness needs claude or gemini"
            ORCHESTRATOR="$2"
            shift 2 ;;
        --work-item)
            [ $# -ge 2 ] || die "--work-item needs a path"
            WORK_ITEM_OVERRIDE="$2"
            shift 2 ;;
        -h|--help)
            sed -n '2,15p' "$0"
            exit 0 ;;
        *) die "unknown argument: $1" ;;
    esac
done
export WORK_ITEM_OVERRIDE

case "$ORCHESTRATOR" in
    claude|gemini) ;;
    *) die "unknown harness '$ORCHESTRATOR' (expected claude or gemini)" ;;
esac

TYPE="$(workflow_type_from_branch)"
DIR="$(work_item_dir)"
REL_DIR="${DIR#"$REPO_ROOT"/}"
STAGE="$(state_get '.stage')"
STATUS="$(state_get '.status')"

# --- has the run finished? -------------------------------------------------
LAST="$(jq -r --arg t "$TYPE" '.types[$t].stages[-1]' "$WORKFLOW_JSON")"
if [ "$STATUS" = "done" ]; then
    echo "Work item $REL_DIR is complete (last stage: $LAST)."
    exit 0
fi

# --- has the run been stopped for a human? ---------------------------------
if [ "$STATUS" = "blocked" ]; then
    echo "BLOCKED: this run has stopped for the Maintainer."
    echo
    state_get '.attempts | to_entries[] | select(.value >= 3) | "  \(.key) has failed \(.value) times."'
    echo
    echo "Repeated failure at one stage is usually a specification problem. Decide what"
    echo "changes before continuing. If the Maintainer accepts an open review finding"
    echo "instead of another attempt, file a follow-up item for it first, then record it:"
    echo "  scripts/wp-append.sh --accept-finding \"<finding>\" --follow-up \"<issue>\""
    echo "Then clear the block:"
    echo "  jq '.status = \"running\"' <state.json> | sponge <state.json>"
    exit 2
fi

# --- is a gate open? -------------------------------------------------------
# A gate blocks the run until state records a decision. Gate state lives in
# .gates.<name>: "pending" blocks; anything else does not.
for gate in spec arch uat; do
    value="$(state_get ".gates.$gate // \"n/a\"")"
    if [ "$value" = "pending" ]; then
        prompt="$(jq -r --arg g "$gate" '.gates[$g].prompt' "$WORKFLOW_JSON")"
        echo "BLOCKED at gate: $gate"
        echo
        echo "$prompt"
        echo
        # Questions whose answer changes the visible output come first and are
        # put to the Maintainer one by one. On feature 163 such an assumption sat
        # in the list unanswered, was the opposite of what the Maintainer wanted,
        # and came back as a specification change at UAT.
        visible_q="$(state_get '[.open_questions[]? | select(.visible == true)] | length')"
        if [ "$visible_q" -gt 0 ]; then
            echo "Answer each of these explicitly — the answer changes what users see ($visible_q):"
            state_get '.open_questions[] | select(.visible == true) | "  - \(.q)\n    assumed: \(.assumed)"'
            echo
        fi
        other_q="$(state_get '[.open_questions[]? | select(.visible != true)] | length')"
        if [ "$other_q" -gt 0 ]; then
            echo "Other questions accumulated since the last gate ($other_q):"
            state_get '.open_questions[] | select(.visible != true) | "  - \(.q)\n    assumed: \(.assumed)"'
            echo
        fi
        echo "Record the decision with:"
        echo "  scripts/wp-append.sh --gate $gate --decision <approved|rejected|the choice>"
        exit 2
    fi
done

# Decide whether a conditional retrospective must run (friction or Maintainer request).
retrospective_required() {
    if [ "$FORCE_RETROSPECTIVE" -eq 1 ]; then
        return 0
    fi
    if [ "$(state_get '.retrospective_requested // false')" = "true" ] \
       || [ "$(state_get '.ci_failed // false')" = "true" ]; then
        return 0
    fi
    if [ "$(state_get '[.attempts[]? | select(. > 0)] | length')" -gt 0 ]; then
        return 0
    fi
    if [ "$(state_get '.open_questions | length')" -gt 0 ]; then
        return 0
    fi
    local wp
    wp="$(work_item_dir)/work-protocol.md"
    if [ -f "$wp" ] && grep -iE '^[[:space:]]*-[[:space:]]+\*\*Problems Encountered:\*\*' "$wp" \
       | grep -viEq '\*\*Problems Encountered:\*\*[[:space:]]*None[[:space:]]*$'; then
        return 0
    fi
    return 1
}

# --- should this stage be skipped? -----------------------------------------
# Conditional stages run only when their condition holds.
while :; do
    is_conditional="$(jq -r --arg t "$TYPE" --arg s "$STAGE" \
        '.types[$t].conditional_stages | index($s) != null' "$WORKFLOW_JSON")"
    if [ "$is_conditional" = "true" ] && [ "$STAGE" = "uat-tester" ]; then
        if uat_required; then
            break
        fi
        NEXT="$(jq -r --arg t "$TYPE" --arg s "$STAGE" \
            '.types[$t].stages as $st | $st[(($st | index($s)) + 1)] // "done"' "$WORKFLOW_JSON")"
        echo "note: skipping uat-tester — the diff does not touch user-visible output" >&2
        state_set ".stage = \"$NEXT\" | .gates.uat = \"not-required\""
        STAGE="$NEXT"
        [ "$STAGE" = "done" ] && { state_set '.status = "done"'; echo "Work item complete."; exit 0; }
        continue
    fi
    if [ "$is_conditional" = "true" ] && [ "$STAGE" = "retrospective" ]; then
        if retrospective_required; then
            break
        fi
        echo "note: skipping retrospective — clean one-shot $TYPE with no friction (pass --force-retrospective if requested)" >&2
        echo "Work item $REL_DIR complete (retrospective skipped)."
        exit 0
    fi
    break
done

# --- flag a gate that is decided after this stage ---------------------------
# UAT is declared with before_stage rather than after_stage, so nothing on the
# completion path opens it. Open it here, once, when the stage it guards is
# about to run and it has not already been decided.
# The UAT gate is decided after the UAT Tester has created the PRs the
# Maintainer is asked to look at — asking for approval of artifacts that do not
# exist yet is not a gate anyone can answer. Mark it required here so the
# completion path knows to open it.
UAT_AFTER="$(jq -r --arg t "$TYPE" '.types[$t].uat_gate_after // "null"' "$WORKFLOW_JSON")"
if [ "$STAGE" = "$UAT_AFTER" ]; then
    CURRENT="$(state_get '.gates.uat // "n/a"')"
    if [ "$CURRENT" != "approved" ]; then
        state_set '.gates.uat = "required"'
    fi
fi

# --- describe the stage ----------------------------------------------------
NAME="$(role_name "$STAGE")"
DECLARED_TIER="$(role_tier "$STAGE")"
TIER="$(effective_tier "$STAGE")"
ATTEMPTS="$(state_get ".attempts[\"$STAGE\"] // 0")"

SUBAGENT_MODEL=""
if [ "$STAGE" = "code-reviewer" ]; then
    HARNESS="$(resolve_reviewer_harness "$ORCHESTRATOR")"
    MODEL="$(resolve_model "$STAGE" "$HARNESS")"
    EFFORT="$(resolve_effort "$STAGE" "$HARNESS")"
    RUN="scripts/code-review.sh --reviewer $HARNESS $REL_DIR  (exit 0=approved, 1=rework, 2=fall back to an isolated Code Reviewer subagent, 3=script misconfigured: stop, do not fall back)"
else
    HARNESS="$ORCHESTRATOR"
    MODEL="$(resolve_model "$STAGE" "$HARNESS")"
    EFFORT="$(resolve_effort "$STAGE" "$HARNESS")"
    if [ "$HARNESS" = "gemini" ]; then
        SUBAGENT_MODEL="$(resolve_model "$STAGE" antigravity_subagent)"
        if [ -n "$EFFORT" ]; then
            RUN="spawn subagent '$NAME' (model: $MODEL; effort: $EFFORT; Antigravity invoke_subagent Model: $SUBAGENT_MODEL)"
        else
            RUN="spawn subagent '$NAME' (model: $MODEL; Antigravity invoke_subagent Model: $SUBAGENT_MODEL)"
        fi
    else
        if [ -n "$EFFORT" ]; then
            RUN="spawn subagent '$NAME' (model: $MODEL; effort: $EFFORT)"
        else
            RUN="spawn subagent '$NAME' (model: $MODEL)"
        fi
    fi
fi

if [ "$AS_JSON" -eq 1 ]; then
    jq -n \
        --arg type "$TYPE" --arg dir "$REL_DIR" --arg stage "$STAGE" \
        --arg name "$NAME" --arg tier "$TIER" --arg declared "$DECLARED_TIER" --arg model "$MODEL" \
        --arg effort "$EFFORT" \
        --arg harness "$HARNESS" --arg run "$RUN" --arg subagent_model "$SUBAGENT_MODEL" \
        --argjson attempts "$ATTEMPTS" \
        --arg role_file ".agents/roles/$STAGE.md" \
        '{type:$type, work_item:$dir, stage:$stage, role:$name, tier:$tier, declared_tier:$declared,
          model:$model, harness:$harness, attempts:$attempts,
          role_file:$role_file, run:$run}
         + (if $effort != "" then {effort:$effort} else {} end)
         + (if $subagent_model != "" then {subagent_model:$subagent_model} else {} end)'
    exit 0
fi

echo "Work item : $REL_DIR ($TYPE)"
echo "Next stage: $STAGE"
echo "Role      : $NAME"
printf 'Model     : %s (%s tier' "$MODEL" "$TIER"
[ "$ATTEMPTS" -ge 1 ] && printf ', escalated from %s — attempt %d' "$DECLARED_TIER" "$((ATTEMPTS + 1))"
printf ')\n'
[ -n "$EFFORT" ] && echo "Effort    : $EFFORT"
echo "Role file : .agents/roles/$STAGE.md"
echo "Run       : $RUN"
echo
echo "Prompt:"
echo "  Act as the $NAME role. Read .agents/roles/$STAGE.md and the agent-runtime"
echo "  skill, then do your stage for the work item in $REL_DIR."
