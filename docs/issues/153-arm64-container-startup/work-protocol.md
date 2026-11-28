# Work Protocol: 153-arm64-container-startup

**Work Item:** `docs/issues/153-arm64-container-startup/`
**Workflow Type:** fix
**Created:** 2026-11-28

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-11-28
- **Summary:** Reproduced the published ARM64 image's silent exit 127, verified its incomplete non-AOT OCI layer, identified the Dockerfile regression, and proposed an architecture-specific startup smoke test and packaging fix.
- **Artifacts Produced:** docs/issues/153-arm64-container-startup/analysis.md
- **Problems Encountered:** Docker Desktop was initially unavailable; reproduced after the daemon started and independently verified the layer through Docker Hub's OCI registry API.
