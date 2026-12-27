# Work Protocol: 176-2-0-beta-2

**Work Item:** `docs/website/176-2-0-beta-2/`
**Workflow Type:** website
**Created:** 2026-12-27

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Web Designer

- **Date:** 2026-12-27
- **Summary:** Updated README-2.0-beta.md, the website page 2-0.html and the notices on the home and examples pages to 2.0.0-beta.2. The page now links eight example HTML reports. Written by Gemini Neon (agy); the driving session generated the reports, checked facts, numbers, link anchors, contrast and layout (desktop, 390 px, dark), and corrected some wording and the card grid.
- **Artifacts Produced:** README-2.0-beta.md, website/src/pages/2-0.njk, website/src/styles/pages.css, website/src/assets/reports/
- **Problems Encountered:** The first run of Gemini ended without a change, because it used a command that its permissions did not allow.
- **Cost:** 461k tokens, 8 min

### Web Designer (screenshots)

- **Date:** 2026-12-27
- **Summary:** Added 17 screenshots to the beta page, one for each new view and feature, as the Maintainer asked. The driving session took them from the example reports with `screenshots.cjs` (light and dark, double resolution) and gave the access tree report readable names (`access-tree-principals.json`). Gemini Neon (agy) wrote the page layout and extended the lightbox. The driving session checked it in the browser and corrected the names of the image buttons for screen readers and the enlarged view on phones.
- **Artifacts Produced:** website/src/assets/screenshots/2-0/, website/src/pages/2-0.njk, website/src/site-assets/js/modules/lightbox.js, website/src/styles/, screenshots.cjs, access-tree-principals.json
- **Problems Encountered:** The screenshots showed a layout bug in the resource previews of the report. It is fixed on the 2.0 branch, and the example reports contain the fix.
- **Cost:** 223k tokens, 9 min

### Release Manager

- **Date:** 2026-12-27
- **Summary:** Published 2.0.0-beta.2 first and checked that the links to it work, then merged pull request 728 for the beta readme and the website page. The Maintainer approved the merge and the deployment. The driving session did this stage itself.
- **Artifacts Produced:** release-notes.md, pull request 728
- **Problems Encountered:** None
- **Cost:** unavailable (done in the driving session)
