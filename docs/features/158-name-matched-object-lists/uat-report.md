# UAT Report: Name-Matched Object Lists and Firewall Policy Rule Collection Groups

**Work Item:** `docs/features/158-name-matched-object-lists/`
**Date:** 2026-12-02
**UAT Tester:** UAT Tester (automated PR creation via `scripts/uat-run.sh --create-only`)
**Commit Tested:** `0fd9db7` (artifact build) / `48b6f8ef` (HEAD)

## UAT Pull Requests

- **GitHub:** <https://github.com/oocx/tfplan2md-uat/pull/130> (overview: <https://github.com/oocx/tfplan2md-uat/pulls>)
- **Azure DevOps:** <https://dev.azure.com/oocx/test/_git/test/pullrequest/115> (overview: <https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine>)

State for later cleanup (Release Manager) is saved in `.tmp/uat-run/last-run.json` (`uat/feature-158-name-matched-object-lists-uat-20261202223049`).

## What Was Posted to Each Platform

### GitHub (`oocx/tfplan2md-uat#130`)

1. `docs/features/158-name-matched-object-lists/uat-plan.md` — default rendering (unchanged elements, rules, collections, and existing-table items hidden), covering all 10 resources and drift scenarios from `design.md`.
2. `docs/features/158-name-matched-object-lists/uat-plan-show-unchanged.md` — `--show-unchanged-values` rendering (unchanged items and attributes shown with `⏺️`).
3. `artifacts/comprehensive-demo-simple-diff.md` — regression check.

### Azure DevOps (`oocx/test` PR `#115`)

1. `docs/features/158-name-matched-object-lists/uat-plan.md` — default rendering with validation instructions.
2. `docs/features/158-name-matched-object-lists/uat-plan-show-unchanged.md` — `--show-unchanged-values` rendering with validation instructions.
3. `artifacts/comprehensive-demo.md` — regression check.

## Maintainer Validation Checklist

- `&emsp;` indentation is visible in nested generic element group rows (`azurerm_application_gateway.main`, `azurerm_web_application_firewall_policy.waf`).
- Group header bold and code spans render cleanly, and special-character element names (`api|v2 <beta>`) do not break tables, `<summary>` lines, or large-value headings.
- `azurerm_firewall_policy_rule_collection_group` headings render as `h4` with code spans; collections appear in NAT -> network -> application order; `E-to-F` shows `170` -> `175` and `No rule changes.`; merged Source/Destination cells distinguish kinds; `(known after apply: azurerm_ip_group.new_a)` / `new_b` appear; `http_headers` changes appear in Description; diff cells are coloured in Azure DevOps and `-`/`+` prefixed in GitHub; `created` and `deleted` omit the Change column.
- `azurerm_network_security_group.nsg`, `azurerm_firewall_network_rule_collection.classic`, and `azuredevops_variable_group.vars` hide unchanged rows by default and show them with `⏺️` in `uat-plan-show-unchanged.md`.
- `azurerm_lb.dup` (duplicate name) stays indexed without groups; drift lists only `http_listener["app-manual-http"]` paths.
- Comprehensive demo regression comment renders without regressions.

## Maintainer Decision

Pending Maintainer review at the UAT gate.

## Defects Found

None reported at PR creation time (awaiting Maintainer inspection).
