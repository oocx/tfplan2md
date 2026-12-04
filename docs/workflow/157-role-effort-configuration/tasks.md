# Tasks: Configure role and harness effort levels

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | Add per-harness default `effort` configuration (`claude`: `medium`, `gemini`: `high`) to the `deep` tier in `.agents/tiers.json`. | ✅ Done | Keeps `developer` (and other `deep` defaults) harness-neutral in role files while setting `medium` for Opus 5.5 and `high` for Gemini 4 Neon. |
| High | Declare `effort: high` in `.agents/roles/requirements-engineer.md` and `.agents/roles/architect.md`. | ✅ Done | Pins Requirements Engineer and Architect to `high` effort across harnesses because upstream spec/design errors propagate through every downstream stage. |
| High | Update `scripts/sync-agent-config.sh`, `scripts/validate-agents.py`, `scripts/workflow-lib.sh`, `scripts/workflow-next.sh`, and `scripts/code-review.sh` to resolve, validate, emit, and apply `effort`. | ✅ Done | Propagates effort into generated `.claude/agents/*.md` frontmatter, driver output/JSON, and cross-family CLI code review calls. |
| Medium | Update `.agents/skills/agent-runtime/SKILL.md`, `.agents/skills/authoring-roles/SKILL.md`, and `.agents/skills/run-workflow/SKILL.md` to document effort resolution and harness behavior. | ✅ Done | Keeps role authoring and driver instructions aligned with the canonical tier/effort configuration. |
| High | Add regression tests in `scripts/test-workflow-driver.sh`, regenerate `.claude/`, and verify `validate-agents.py`, `sync-agent-config.sh --check`, `test-workflow-driver.sh`, `workflow-gate.sh`, and `markdownlint.sh`. | ✅ Done | Verifies effort resolution, adapter sync, validation rules, and markdown cleanliness. |

No open items from previous workflow improvements apply (`docs/workflow/156-simplify-workflow-and-tooling/tasks.md` has all items done, and `docs/workflow/152-skill-frontmatter/tasks.md` has only an unrelated deferred arc42 installer warning check).
