# Work Protocol: 173-markdown-sensitive-leaks

**Work Item:** `docs/issues/173-markdown-sensitive-leaks/`
**Workflow Type:** fix
**Created:** 2026-12-22

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-22
- **Summary:** Reproduced the six reported leaks on main (994ddec7), found the shared root cause (positional marks against matching by name or content) and audited the other views, drift, outputs, identity names and debug output. Done in the driving session, as the task asked, instead of a subagent.
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/analysis.md
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Developer

- **Date:** 2026-12-22
- **Summary:** Marks are shared between the states of a resource before the report is built (SensitivePlanMarks, SensitiveMarkSharing); condition versions, secret variable rows, outputs, drift and the name index are fixed separately. The new tests without the unit tests of the new class were also run against unmodified main: 24 of 34 failed there (first version of the tests, with plain list entries still included), all pass on the branch. Full suite: 3754 passed, 0 failed. Byte comparison of old and new output over all plans in TestData and examples in 5 modes: only the three new secrets plans differ, and they are identical with --show-sensitive.
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/Sensitive*.cs; Providers/AzureDevOps/Models/AzureDevOpsSecretRows.cs; tests under MarkdownGeneration/Sensitivity; docs/architecture.md; docs/features.md; release-notes.md
- **Problems Encountered:** The first version also shared marks of plain list entries, which broke the recorded decision of feature 148; that part was removed and recorded as an open question.
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)
