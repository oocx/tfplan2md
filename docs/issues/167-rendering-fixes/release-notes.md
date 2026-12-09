# Release Notes: Rendering Fixes (stack-guard crash, AzDO variable summaries, per-resource headings)

This release fixes three rendering bugs reported against 1.53.0: a crash in the Docker image
([#715](https://github.com/oocx/tfplan2md/issues/715)), index-shifted variable summaries for
Azure DevOps resources ([#716](https://github.com/oocx/tfplan2md/issues/716)) and duplicate
sibling headings that fail markdownlint MD024
([#706](https://github.com/oocx/tfplan2md/issues/706)). It also closes eight places where
values Terraform marked sensitive, or provider secret flags, were printed in clear text. **If you
publish reports from plans that contain Azure DevOps variable groups, update.**

## 🔒 Security: sensitive values no longer leak into reports

A renderer audit found eight leak paths. Sensitive values now render as `(sensitive)` **in place**:
provider-specific tables, summaries and headers keep their layout, only the affected cells are masked.
A masked value that changed still shows as a change (`(sensitive)` on both sides of the diff), and
masking applies when either the before or after side is sensitive.

- **Variable group secrets (D1):** `azuredevops_variable_group` printed `secret_value` in clear text in the Variables table (create, update and delete), and ignored `is_secret = true` on a variable. Present since 1.52.0. `secret_value` is never output now and `is_secret` on either side masks the value.
- **Per-element marks in Azure DevOps tables (D2, D3):** variable group and build definition tables, and the #716 variable summary, now honour per-element sensitivity marks. When Terraform marks the whole `variable` set sensitive, names and values of non-secret variables stay visible and only real secrets are masked.
- **Summary lines and tag badges (D4):** resource group, location, subscription, name, address space and tag badges in the summary line respect sensitivity.
- **AzApi (D5):** an update with a sensitive ancestor (for example `body` or `output` marked sensitive as a whole) masks all child properties; the metadata table (name, parent_id, location) is masked too.
- **APIM named values (D6):** a named value that changes from `secret = true` to `false` no longer shows the old secret.
- **Provider tables (D7):** NSG rules, firewall rule collections (including the `**Collection:**` header and summary), route tables, vnet subnets, Entra ID group members, Azure DevOps team/group/membership, build definition triggers, repositories and jobs, and role assignments (`principal_id`, `description`) mask sensitive cells. Sensitive booleans and numbers show `(sensitive)`, not `-`.
- **Outputs (D8):** outputs with sensitive elements inside arrays are masked.

Not changed: attributes such as `password` that Terraform does not mark sensitive are not masked by name, and map keys of a sensitive map (for example tag keys) stay visible, only their values are masked.

## 🐛 Fixes

- **No more `JsonElementDeepEqualsInsufficientExecutionStack` crash in the Docker image (#715):** The CLI now runs on a worker thread with an explicit 16 MB stack. On musl (Alpine) the main-thread stack bounds confused the NativeAOT stack guard, so small plans failed intermittently regardless of `ulimit -s`. In the rebuilt image the issue plan rendered 30 of 30 times; a Docker regression test now runs it 10 times.
- **Azure DevOps variable summaries name the changed variables (#716):** When variables are removed from the middle of a `variable` list of `azuredevops_build_definition` or `azuredevops_variable_group` and list-level sensitivity disables generic name matching, the `<summary>` now reads like `2 🔧 ❌ variable <code>foo</code>, ❌ variable <code>my_secret</code>` instead of `variable[2].name, variable[2].value, ... +9 more`. Variable group secrets are labelled `secret_variable`. Other lists (jobs, key vault, name-matched variable lists) keep their existing summaries, so existing output does not change. Names marked sensitive are not shown.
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
- fix: mask sensitive values in summaries, provider views and AzDO variables (D1-D8)
- fix: mask sensitive values in place and keep every customized view
- fix: resolve JSON-escaped tokens, delegate changed sensitive headers and tags, mask typed cells
- fix: detect changed sensitive firewall headers, policy headings and AzDO extras on raw values
