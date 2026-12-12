# UAT Report: 1.54.0 Runtime and SARIF Review Fixes

**Maintainer Decision:** Pending Maintainer review (UAT gate)
**Date:** 2026-12-12
**UAT Branch:** `uat/fix-169-runtime-review-fixes-uat-20261212161957` (from `fix/169-runtime-review-fixes` at `1f565fc`)

## UAT PRs (Open for Review)

- **GitHub:** [#140](https://github.com/oocx/tfplan2md-uat/pull/140) (Overview: <https://github.com/oocx/tfplan2md-uat/pulls>)
- **Azure DevOps:** [#125](https://dev.azure.com/oocx/test/_git/test/pullrequest/125) (Overview: <https://dev.azure.com/oocx/test/_git/test/pullrequests?_a=mine>)

## Artifacts Posted

| Platform | Fix-Specific Report | Comprehensive Regression Artifact |
| --- | --- | --- |
| GitHub | `docs/issues/169-runtime-review-fixes/uat-plan.md` | `artifacts/comprehensive-demo-simple-diff.md` |
| Azure DevOps | `docs/issues/169-runtime-review-fixes/uat-plan.md` | `artifacts/comprehensive-demo.md` |

## What Was Tested on Each Platform

Both GitHub PR #140 and Azure DevOps PR #125 include:

1. **Fix-specific validation (`docs/issues/169-runtime-review-fixes/uat-plan.md`)** covering rendering Findings 1-8:
   - **Finding 1 (`module.f1_nested_sensitivity`):** Nested list sensitive entries (`input[0][0]`, `obj.input[0][0]`, `a[0][0].b`, `matrix[0][0]`) render as `(sensitive)` while non-sensitive siblings (`[1][0]`) remain visible.
   - **Finding 2 (`module.f2_literal_map_keys`):** Literal keys with dots and trailing brackets (`["a.b"]`, `["foo]"].bar`, `tags["kubernetes.io/app"]`, `tags["kubernetes.io/new-app"]`) render without overwriting nested paths, crashing, or losing `(known after apply)`.
   - **Finding 3 (`module.f3_json_types`):** JSON type-only diffs (`bool_to_str`, `str_to_bool`, `num_to_str`, `str_to_num`, `null_to_str`) render with disambiguated quotes on string values.
   - **Finding 4 (`module.f4_actionability_filtering`):** Casing-only `azurerm_role_assignment.casing_only_with_stable` is filtered (count `1` in the footer notice) while `null_resource.empty_update` remains visible with `_No attribute changes._`.
   - **Finding 5 (`module.f5_identity_imports`):** Identity-based and unknown imports (`imported_identity`, `imported_sensitive_identity`, `imported_unknown`) show `📥 Imported` summaries and `Refactoring Summary` rows with sensitive masking.
   - **Finding 6 (`module.f6_pending_moves`):** Pending `no-op` move (`azurerm_virtual_network.migrated`) shows neutral `🔀 Moved from ...` in `<summary>` and `✅ Ready` (not `⚠️ Already moved`) in `Refactoring Summary`.
   - **Finding 7 (`module.f7_deposed_objects`):** Live update and both deposed delete entries (`(deposed 1a2b3c4d)`, `(deposed 9f8e7d6c)`) for `aws_instance.web` render distinctly with deposed labels and large-value headings.
   - **Finding 8 (`module.f8_relevant_attributes`):** `example_resource.web` Forced replacement cites only `example_resource.source.id` and leaves `source.location` and `shared_cfg.*` in `Other plan inputs (3)`.
2. **Comprehensive demo regression check** (`comprehensive-demo-simple-diff.md` on GitHub; `comprehensive-demo.md` on Azure DevOps), including `azurerm_virtual_network.migrated` under Finding 6.

*(Findings 9-11 cover SARIF path/wildcard handling, rule `defaultConfiguration.level` resolution, and loader validation/exit codes; they do not alter PR markdown rendering directly and are covered by the automated test suite.)*

## Defects

None reported yet (awaiting Maintainer inspection of PR #140 and PR #125).

## Next Steps

- Maintainer reviews GitHub PR #140 and Azure DevOps PR #125 and records PASS/FAIL at the UAT gate.
- After approval, Release Manager cleans up the UAT PRs/branches (`scripts/uat-run.sh --cleanup-last`).
