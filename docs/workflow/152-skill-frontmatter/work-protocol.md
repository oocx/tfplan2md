# Work Protocol: 152-skill-frontmatter

**Work Item:** `docs/workflow/152-skill-frontmatter/`
**Workflow Type:** workflow
**Created:** 2026-11-28

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Workflow Engineer

- **Date:** 2026-11-28
- **Summary:** Quoted malformed compatibility scalars and template placeholders so all skill frontmatter parses with string metadata; regenerated and validated the Claude adapter.
- **Artifacts Produced:** .agents skill frontmatter; regenerated .claude skill adapters; docs/workflow/152-skill-frontmatter/{state.json,tasks.md,work-protocol.md}
- **Problems Encountered:** GitHub issue text was unavailable because gh is not installed and direct web fetch failed; proceeded from the maintainer's reproduced report. yq and jq required the Linuxbrew PATH supplied by the parent agent.
