# Work Protocol: HTML output (tfplan2md 2.0)

**Work Item:** `docs/features/171-html-output/`
**Branch:** `feature/171-html-output`
**Workflow Type:** Feature (simplified 2.x workflow, see [workflow.md](workflow.md))
**Created:** 2026-12-20

This log only records pre-releases, reviews and gate outcomes. The day-to-day progress is
in the handoff section of [decisions.md](decisions.md).

## Agent Work Log

### Maintainer + Claude (Opus 5.5)

- **Date:** 2026-12-20
- **Summary:** Compared three architecture proposals and the PR Artifacts preview. The maintainer approved the 2.x workflow, the 2.0 specification and the architecture.
- **Artifacts Produced:** specification.md, workflow.md, architecture.md, decisions.md, reviews.md, release-notes.md
- **Problems Encountered:** None

## Gate outcomes

| Date | Gate | Version | Result |
|---|---|---|---|
| 2026-12-20 | Maintainer UAT in the PR Artifacts preview (artifact 6) | alpha.1 content, `7b43ca33` | Passed ("artifact looks good"). Full CI skipped by the maintainer ("ci not required yet"); alpha.1 not published. |
| 2026-12-20 | Maintainer UAT in the PR Artifacts preview (artifact 6): hover popovers, Expand all, copy button | alpha.2 content, `534708bb` | Passed ("Looks good"). Full CI not yet run; alpha.2 not published. |
| 2026-12-21 | Maintainer check in the PR Artifacts preview (artifacts 6–11): AzureRM provider views, after two feedback rounds | step 4 AzureRM, `9b2c1820` | Passed ("The changes are approved"). Not a pre-release; full CI not run. |
| 2026-12-21 | Maintainer check in the PR Artifacts preview (artifacts 6–15): AzApi provider views, after feedback on facts, full view, sensitive marks and card headers | step 4 AzApi, `84abc375` | Passed ("approved"). Not a pre-release; full CI not run. |
| 2026-12-22 | Maintainer check in the PR Artifacts preview (artifacts 6, 16–18): Azure AD and MsGraph provider views | step 4 Azure AD/MsGraph, `8c74ca95` | Passed ("Approve, continue"). Not a pre-release; full CI not run. |
| 2026-12-22 | Maintainer check in the PR Artifacts preview (artifacts 6, 19–22): Azure DevOps provider views | step 4 Azure DevOps, `13ea6593` | Passed ("Approve, start beta"). Not a pre-release; full CI not run. |
