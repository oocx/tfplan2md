# Release Notes: Rendering Fixes (stack-guard crash, AzDO variable summaries, per-resource headings)

This release fixes three rendering bugs reported against 1.53.0: a crash in the Docker image
([#715](https://github.com/oocx/tfplan2md/issues/715)), index-shifted variable summaries for
Azure DevOps resources ([#716](https://github.com/oocx/tfplan2md/issues/716)) and duplicate
sibling headings that fail markdownlint MD024
([#706](https://github.com/oocx/tfplan2md/issues/706)).

## 🐛 Fixes

- **No more `JsonElementDeepEqualsInsufficientExecutionStack` crash in the Docker image (#715):** The CLI now runs on a worker thread with an explicit 16 MB stack. On musl (Alpine) the main-thread stack bounds confused the NativeAOT stack guard, so small plans failed intermittently regardless of `ulimit -s`. In the rebuilt image the issue plan rendered 30 of 30 times; a Docker regression test now runs it 10 times.
- **Azure DevOps variable summaries name the changed variables (#716):** When variables are removed from the middle of a `variable` list of `azuredevops_build_definition` or `azuredevops_variable_group` and list-level sensitivity disables generic name matching, the `<summary>` now reads like `2 🔧 ❌ variable <code>foo</code>, ❌ variable <code>my_secret</code>` instead of `variable[2].name, variable[2].value, ... +9 more`. Variable group secrets are labelled `secret_variable`. Other lists (jobs, key vault, name-matched variable lists) keep their existing summaries, so existing output does not change.
- **Per-resource headings are unique within a module (#706):** All per-resource headings (provider sections such as `#### Members`, large value headings at H5, AzApi body headings at H6) keep their levels and now carry the module-relative resource address, for example `#### Members — <code>azuredevops_group.engineering</code>`. Sibling resources in one module no longer trigger MD024, and modules no longer need to be split to lint clean. A new test checks every test plan against MD024 `siblings_only`.

## 📚 Docs

- Updated `docs/report-style-guide.md` (new Resource Section Headings section, large value format), `docs/features.md`, `docs/architecture.md`, `docs/testing-strategy.md` and `README.md` heading examples.

## ▶️ Getting started

No new flags or configuration are required:

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest > plan.md
```

## 🔗 Commits

- fix: run the CLI on a worker thread with an explicit stack (#715)
- fix: summarise AzDO variable changes by variable name (#716)
- fix: scope the AzDO variable summary to unmatched variable lists (#716)
- fix: scope per-resource headings with the module-relative address (#706)
