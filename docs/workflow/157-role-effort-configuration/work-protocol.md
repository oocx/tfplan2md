# Work Protocol: 157-role-effort-configuration

**Work Item:** `docs/workflow/157-role-effort-configuration/`
**Workflow Type:** workflow
**Created:** 2026-12-02

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Workflow Engineer

- **Date:** 2026-12-02
- **Summary:** Configured role and per-harness effort levels: pinned requirements-engineer and architect to high effort, set deep tier default effort to medium for Claude (Opus 5.5+) and high for Gemini (Neon) so developer uses medium on Opus 5.5 and high on Neon, propagated effort through sync-agent-config.sh, validate-agents.py, workflow-lib.sh, workflow-next.sh, and code-review.sh, updated skills, regenerated .claude/, and added driver/adapter regression tests.
- **Artifacts Produced:** docs/workflow/157-role-effort-configuration/{tasks.md,state.json,work-protocol.md}; .agents/tiers.json; .agents/roles/{requirements-engineer,architect}.md; .agents/skills/{agent-runtime,authoring-roles,run-workflow}/SKILL.md; .claude/; scripts/{sync-agent-config.sh,validate-agents.py,workflow-lib.sh,workflow-next.sh,code-review.sh,test-workflow-driver.sh}
- **Problems Encountered:** Sandbox read-only .git/ and offline mode required running next-issue-number.sh and git fetch/switch/push/commit outside the sandbox; npx --offline markdownlint-cli2@0.20.0 returned ENOTCACHED so cached npx markdownlint-cli2 v0.23.3 was used directly.
