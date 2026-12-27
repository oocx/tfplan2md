# Work Protocol: 175-2-0-beta

**Work Item:** `docs/website/175-2-0-beta/`
**Workflow Type:** website
**Created:** 2026-12-23

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Web Designer

- **Date:** 2026-12-23
- **Summary:** Added README-2.0-beta.md and the website page 2-0.html with four example HTML reports, plus links from README.md, the home page and the examples page. Written by Gemini Neon (agy, high effort); the driving session checked facts, layout (desktop, 360 px, dark) and corrected one wording.
- **Artifacts Produced:** README-2.0-beta.md, website/src/pages/2-0.njk, website/src/assets/reports/
- **Problems Encountered:** None
- **Cost:** 257k tokens, 5 min

### Release Manager

- **Date:** 2026-12-23
- **Summary:** Published 2.0.0-beta.1 first, then opened pull request 727 for the readme and the website page. The Maintainer approved the merge and the deployment. The driving session did this stage itself.
- **Artifacts Produced:** release-notes.md, pull request 727
- **Problems Encountered:** The first CI run failed because release-notes.md was missing; added.
- **Cost:** unavailable (done in the driving session)
