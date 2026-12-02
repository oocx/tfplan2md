## Role and per-harness effort configuration

Internal workflow and tooling update (no shipped CLI or user-facing output changes):

- Added per-harness default `effort` settings (`claude`: `medium`, `gemini`: `high`) to the `deep` tier in `.agents/tiers.json`, keeping `developer` and other `deep` roles harness-neutral while pinning `medium` on Claude Opus 5.5+ and `high` on Gemini 4 Neon.
- Pinned `effort: high` in `.agents/roles/requirements-engineer.md` and `.agents/roles/architect.md` because upstream spec and design errors propagate through every downstream stage.
- Updated `scripts/sync-agent-config.sh`, `scripts/validate-agents.py`, `scripts/workflow-lib.sh`, `scripts/workflow-next.sh`, and `scripts/code-review.sh` to resolve, validate, emit, and apply effort across `.claude/agents/*.md`, driver output, and cross-family code review runs, with regression coverage in `scripts/test-workflow-driver.sh`.
