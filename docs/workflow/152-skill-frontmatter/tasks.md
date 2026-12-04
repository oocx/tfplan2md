# Tasks: Valid skill frontmatter

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | Quote the three GitHub PR skills' `compatibility` values. | ✅ Done | Their embedded `: ` separators make the unquoted values invalid YAML plain scalars. |
| High | Quote the create-agent-skill template's name and description placeholders. | ✅ Done | Unquoted double-brace placeholders parse as mappings instead of strings. |
| High | Regenerate the Claude adapter and verify it matches the canonical `.agents/` tree. | ✅ Done | Both harness trees must expose identical, valid skill frontmatter. |
| Low | Investigate the reported arc42 installer warning. | ⏸️ Deferred | The warning was not reproduced with the frontmatter failures and is outside this parser fix. |

No open items from earlier workflow improvements apply to this narrowly scoped parser fix.
