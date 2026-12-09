# Issue: rendering fixes for 1.53.0 (stack-guard crash, index-shifted variable summaries, unscoped per-resource headings)

GitHub issues: [#715](https://github.com/oocx/tfplan2md/issues/715),
[#716](https://github.com/oocx/tfplan2md/issues/716),
[#706](https://github.com/oocx/tfplan2md/issues/706).

The Maintainer bundles the three bugs into one work item so they ship in one release. Their
causes are independent, so each section is split per issue: A = #715, B = #716, C = #706.

Reproduction inputs and outputs are in `.tmp/167/` (not committed): `plan715.json` and
`plan716.json` (verbatim from the issues), `plan716-vg.json` (variable group variant),
`plan706.json` (fixture `azuredevops-long-principal-mapping-plan.json` with the feature 163
module split undone).

## Problem Description

### A. #715: `JsonElementDeepEqualsInsufficientExecutionStack`

**Observed:** the 1.53.0 Docker image exits 1 with
`Unexpected error: JsonElementDeepEqualsInsufficientExecutionStack` on most runs of a tiny plan
that updates one `azuredevops_build_definition`. No output is written.

**Expected:** the plan renders, as it does with 1.52.0.

### B. #716: summary line lists index-shifted `variable[n].*` paths

**Observed:** when variables are removed from the middle of the `variable` set of an
`azuredevops_build_definition` or `azuredevops_variable_group`, the `<summary>` reports the change
by array index and pairs unrelated neighbours:
`12 🔧 variable[2].name, variable[2].value, variable[3].allow_override, +9 more`.
The variables table of the same resource is correct (two `❌` rows).

**Expected:** `2 🔧 ❌ variable <code>foo</code>, ❌ variable <code>my_secret</code>`, consistent
with the table.

### C. #706: per-resource headings are not scoped per resource (MD024)

**Observed:** two resources in one module that share a large attribute both emit
`##### **<attribute>:**`. Resources are `<details>` blocks, not headings, so markdownlint treats
both headings as siblings under the module's `###` heading and reports MD024
(`.markdownlint.json`: `"MD024": { "siblings_only": true }`). Provider section headings
(`#### Members`, `#### Variables`, ...) and AzApi body headings collide the same way.

**Expected:** a module with sibling resources lints clean without splitting the module.

## Steps to Reproduce

### A. #715

Released images, Podman 6.2.1 `docker` shim, WSL2 x86_64:

```bash
for v in 1.53.0 1.52.0; do f=0; for i in $(seq 1 20); do
  docker run --rm -v "$PWD:/data:ro" docker.io/oocx/tfplan2md:$v /data/plan715.json >/dev/null 2>err.txt || f=$((f+1))
done; echo "$v: $f/20 failed"; done
```

- `1.53.0: 16/20 failed` (error text as in the issue); `1.52.0: 0/20 failed`.
- 1.53.0 with `--ulimit stack=` 1 MB / 2 MB / 8 MB / 64 MB: 8/10, 7/10, 9/10, 9/10 failed. The
  stack limit does not matter.
- Image built locally from `f77db757` with `src/Dockerfile`: 17/20 failed.
- Same build with the `upx` step replaced by `true`: 17/20 failed. **UPX is not involved.**
- The JIT build (glibc, `dotnet build`) never fails.

### B. #716

```bash
dotnet build src/Oocx.TfPlan2Md/Oocx.TfPlan2Md.csproj -o .tmp/167/bin
.tmp/167/bin/tfplan2md .tmp/167/plan716.json | grep 'summary>🔄'
#  -> 12 🔧 variable[2].name, variable[2].value, variable[3].allow_override, +9 more
.tmp/167/bin/tfplan2md .tmp/167/plan716-vg.json | grep 'summary>🔄'
#  -> 9 🔧 variable[2].name, variable[2].value, variable[3].content_type, +6 more
```

Control (verified): the same build-definition plan with `before_sensitive`/`after_sensitive` set
to `{}` renders `2 🔧 ❌ variable <code>foo</code>, ❌ variable <code>my_secret</code>`.

### C. #706

```bash
.tmp/167/bin/tfplan2md --principal-mapping src/tests/Oocx.TfPlan2Md.TUnit/TestData/azdo-long-principal-mapping.json \
  .tmp/167/plan706.json > .tmp/167/out706.md
scripts/markdownlint.sh .tmp/167/out706.md
#  -> :60 MD024 "**group:**", :66 MD024 "**members:**", :122 MD024 "Members"
```

An MD012 on the last line comes from the CLI's trailing blank line when writing to a file; it
also occurs on the unmodified fixture and is unrelated.

`scripts/markdownlint.sh artifacts/*.md` reports 49 MD024 errors in 13 committed artifacts. All
but the two in `details-display-mode-uat.md` (which concatenates whole reports, so
`Terraform Plan Report` repeats) are per-resource headings repeated across sibling resources:
`Large values` H5, provider H4 sections (`Variables`, `Members`, `Subnets`, `Routes`,
`Security Rules`, `DNS Records`) and AzApi `Body` headings.

## Root Cause

### A. #715: the NativeAOT stack guard reads musl's main-thread stack bounds (verified)

1. The only `JsonElement.DeepEquals` call is
   `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Renderers/AzureDevOpsCompositionSupport.cs:172`
   (`AreJsonPropertiesEqual`), reached from `:57` for `ci_trigger`, `pull_request_trigger`,
   `schedules`, `repository` and `jobs` on update/replace. It is unchanged between `v1.52.0` and
   `v1.53.0`. `DeepEquals` throws this exception when
   `RuntimeHelpers.TryEnsureSufficientExecutionStack()` returns `false`.
2. The whole CLI runs on the process main thread: `src/Oocx.TfPlan2Md/Program.cs` calls
   `ProgramEntry.Run(args)` synchronously (`ProgramEntry.cs:15` says this is deliberate).
3. The image is a static NativeAOT musl build (`src/Dockerfile`: `RID=linux-musl-x64`,
   `-p:StaticExecutable=true`). musl's `pthread_getattr_np` for the main thread ignores
   RLIMIT_STACK and measures, with `mremap` probes, how much stack is currently mapped. A static
   musl probe (`.tmp/167/cprobe/probe.c`, Alpine 3.22, 5 runs) reports a main-thread stack of
   128 KB or 132 KB under the default 8 MB limit.
4. NativeAOT sets the guard limit to "lower bound + 128 KB" on 64-bit and caches it per thread
   (dotnet/runtime NativeAOT `RuntimeHelpers`; not re-read in this session). With a "stack" that
   only covers what has been touched so far, the guard fails whenever the current frame is less
   than 128 KB above the deepest point touched so far. That is unrelated to real recursion depth,
   and it explains why a depth-4 JSON document fails, why runs vary (ASLR stack alignment), and
   why `--ulimit stack` makes no difference.
5. Prototype confirmation: running `ProgramEntry.Run` on
   `new Thread(..., 16 * 1024 * 1024)` (`Start`/`Join`), image built without UPX: **0/40**
   failures with default limits, 0/10 each with `--ulimit stack=1 MB` and `8 MB`, and the output
   contains the resource. Without the change: 17/20 failures.

**Not verified:** why 1.52.0 never fails. The `v1.52.0..v1.53.0` diff adds the drift pipeline
(`MarkdownGeneration/Drift/*`, `ReportModelBuilder.Drift.cs`, `TerraformPlan.PriorState`) and
does not touch `AreJsonPropertiesEqual`, the Dockerfile or the SDK pin. The most likely
explanation (inferred, not measured) is that 1.53.0 changes how deep the main-thread stack is
touched before the first guarded call, which moves it to the failing side of the 128 KB margin.
The defect itself, a guard working from wrong bounds, is already present in 1.52.0.

### B. #716: list-level sensitivity disables name matching, and the AzDO factories do not set the summary (verified)

Line numbers refer to `f77db757`.

1. Terraform cannot keep sensitivity marks on set elements, so the sensitive `secret_value`
   marks the whole set: `"before_sensitive": { "variable": true }`, even when no variable is
   secret.
2. `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/NamedListQualifier.cs:88-89` (`Qualifies`)
   rejects the list when `IsAnySensitive` (`:99-121`, check at `:106`) finds the list path itself
   sensitive, so `NamedElements` stays empty.
3. `src/Oocx.TfPlan2Md/MarkdownGeneration/Summaries/NamedElementSummaryNames.cs:21-23`
   (`ForHtml`) then falls back to the index-based `AttributeChanges` names. After a removal from
   the middle of the set, each later index pairs two different variables.
4. `src/Oocx.TfPlan2Md/MarkdownGeneration/Stages/ResourceChangeStage.cs:257-277`: the provider
   factory runs first, and the generic summary is used only when the factory left
   `ChangedAttributesSummary` empty. `BuildDefinitionViewModelFactory` and
   `VariableGroupViewModelFactory` (`src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/`) never set
   it, although their variable rows are already matched by `name`
   (`BuildDefinitionChangeBuilders.cs`, `VariableGroupChangeBuilders.cs`).
5. `AttributeFilteringStage.cs:76-102` recomputes the summary only when it still equals the
   generic default, so a summary set by a factory survives filtering.

### C. #706: per-resource headings share one heading scope per module (verified)

1. Resources are rendered as `<details><summary>` blocks (`docs/report-style-guide.md`,
   "Resource Display Structure"). The nearest heading above every resource is the module `###`
   heading (`src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/ReportRenderer.cs:196`), so every
   heading a resource emits is a sibling of the same-level headings of all other resources in
   that module.
2. Every per-resource heading text is built only from a fixed label or an attribute path, never
   from the resource, so the same heading in two resources is a duplicate. Emitters found with
   `grep -rn 'Heading(\|"#### '` on `src/Oocx.TfPlan2Md`:

   | Emitter | Level | Text |
   |---|---|---|
   | `MarkdownGeneration/Rendering/DefaultResourceRenderer.Helpers.cs:235` | H5 | `**{attribute}:**` (Large values) |
   | `MarkdownGeneration/Rendering/DefaultResourceRenderer.Helpers.cs:96` | H4 | child group label (parent-child, e.g. `Members`, `Subnets`) |
   | `MarkdownGeneration/Rendering/DefaultResourceRenderer.cs:166` | H4 | `🎬 Actions` |
   | `Providers/AzureDevOps/Renderers/BuildDefinitionRenderer.cs:305,322,339,356,373,391,421` | H4 | `Variables`, triggers, schedules, repository, jobs |
   | `Providers/AzureDevOps/Renderers/VariableGroupTableWriter.cs:75,101,140` | H4 | `Variables`, Key Vault sections |
   | `Providers/AzureRM/Renderers/NsgRenderer.cs:90,99` | H4 | `Security Rules` |
   | `Providers/AzureRM/Renderers/FirewallRuleTableWriter.cs:29,48,76,94` | H4 | `Network Rules`, `Application Rules`, `Rule Changes` |
   | `Providers/AzureRM/Renderers/FirewallPolicyRuleCollectionGroupRenderer.cs:58` | H4 | collection heading |
   | `Providers/AzApi/Helpers/AzApiBodyRenderer.cs:124` (raw `####` prefix, via `WriteHeading` at `:34`, `:99`) | H4 | `Body` and variants |
   | `Providers/AzApi/Helpers/AzApiBodyRenderer.cs:162,188` and `AzApiBodyRenderer.Helpers.cs:18,45` | H6 | `` `{path}` ``, `` `{path}` Array `` |
   | `Providers/AzApi/Helpers/AzApiBodyRenderer.Helpers.cs:92,134` | H5 | `**{property}:**` (large body properties) |
   | `Providers/AzApi/Renderers/AzApiCompositionSupport.cs:280` | H4 | `Additional Attributes` |

   `DefaultResourceRenderer.Helpers.cs:53` (`Security & Quality Findings for {address}`) already
   contains the address and is unique.
3. Feature 163 worked around the collision by moving fixture resources into separate modules
   (`docs/features/163-complete-attribute-rendering/work-protocol.md`, Developer round 4), and
   `MarkdownLintIntegrationTests.cs:47` allowlists MD024 for `role-assignment-conditions-plan.json`.

## Suggested Fix Approach

### A. #715

Run the CLI workflow on a dedicated thread with an explicit stack size in
`src/Oocx.TfPlan2Md/Program.cs`:
`new Thread(() => exitCode = ProgramEntry.Run(args), 16 * 1024 * 1024)`, then `Start()`, then
`Join()`. A thread created with `pthread_create` has exact bounds on musl, so every stack guard
(`DeepEquals`, `System.Text.Json`, `Regex`, ...) gets a correct limit. `Thread` does not pull in
the ThreadPool, so the NativeAOT trimming reason for staying synchronous still holds; update the
comment at `ProgramEntry.cs:15`. `RunWithErrorHandling` runs inside `Run`, so exceptions are
caught on the worker; make sure nothing can escape it, because an unhandled exception on a
thread terminates the process. Verified by the prototype above (0/40 against 17/20).

Rejected: a hand-written replacement for `JsonElement.DeepEquals`. It fixes one call site and
leaves every other runtime guard on the main thread working from the same wrong bounds.

### B. #716

Follow the issue and the firewall pattern (`src/Oocx.TfPlan2Md/Providers/AzureRM/Models/Factories.cs:50-60`
with `FirewallApplicationRuleCollectionViewModelFactory.BuildChangedAttributesSummary`). On
update, `BuildDefinitionViewModelFactory` and `VariableGroupViewModelFactory` (or their
`IResourceViewModelFactory` adapters) set `ChangedAttributesSummary` from the name-matched
variable rows, in the named-element entry format (`❌ variable <code>foo</code>`, `➕ ...`,
`🔄 ...`, as `NamedElementSummaryNames.ForHtml`). Changed non-variable attributes (`name`,
`path`, triggers, `key_vault`, ...) stay in the summary. Keep the `N 🔧 a, b, c, +M more` shape
and the 3-entry cap. Variable names already appear in the table, and secret values never reach
the summary.

Do not relax `NamedListQualifier` globally: list-level sensitivity is a valid reason to skip name
matching for generic resources.

### C. #706 (Maintainer decision: all per-resource headings, keep headings, add the module-relative address)

Fix every per-resource heading collision in this release: every emitter in the table under
Root Cause C. Keep each heading at its current level (H4/H5/H6) and add the resource's
module-relative address to the heading text, so a heading is unique within its module.
User-visible change, covered by UAT.

1. **One shared format.** Add one helper (for example on `MarkdownWriter` or `MarkdownHelpers`)
   that every emitter uses to build the heading text from the label and the resource. Do not
   build the suffix separately in each renderer.
2. **What the suffix contains (Maintainer decision).** The module-relative address
   (`type.name[key]`) in code format, for example
   ``#### Members — `azuredevops_group.engineering` `` and
   ``##### **group:** — `azuredevops_group_membership.mixed_readers` ``. The bare `name` is not
   unique inside one module: `count`/`for_each` instances share it (`this[0]`, `this["a"]`), and
   two resource types can share a name (`azuredevops_group.x` and `azuredevops_team.x` both emit
   `#### Members`). The module-relative address is unique by construction.
3. **AzApi raw heading.** `AzApiBodyRenderer.cs:124` writes a raw `####` prefix with `writer.Raw`. Move it to
   the shared helper so it cannot be missed.
4. **Docs.** Update `docs/report-style-guide.md`: "Large Value Headings" format, the "Headings"
   list (it still says H4 is not used), and the examples. Update `docs/features.md` where it
   quotes these headings.
5. **Clean-up enabled by the fix.** Undo the module split in
   `azuredevops-long-principal-mapping-plan.json` (or add a new un-split fixture). Remove the
   `role-assignment-conditions-plan.json` MD024 allowlist entry in
   `MarkdownLintIntegrationTests.cs:47` if it is the same collision (the list is designed to fail
   when an entry no longer occurs). Regenerate snapshots (`SNAPSHOT_UPDATE_OK`) and demo
   artifacts. `artifacts/*.md` should then have no MD024 errors except the two in
   `details-display-mode-uat.md`, which repeats whole-report titles and is not per-resource.

## Related Tests

### A. #715

- **Should have caught it:** `src/tests/Oocx.TfPlan2Md.TUnit/Docker/DockerIntegrationTests.cs`,
  the only tests that run the real musl NativeAOT binary. None of them renders an
  `azuredevops_build_definition` update, and a single run passes about 20% of the time anyway.
- **Failing test first:** a Docker-category test in that file that runs the issue's plan (added
  under `src/tests/Oocx.TfPlan2Md.TUnit/TestData/`) about 10 times and asserts exit code 0 each
  time. At an 80% failure rate, a false pass has a probability of about 1e-7. Run it with
  `scripts/run-docker-tests.sh`, and record "NOT RUN LOCALLY" honestly if it cannot run.
- A unit test cannot reproduce this: the glibc/JIT test host reports correct bounds.

### B. #716

- **Should have caught it:** `src/tests/Oocx.TfPlan2Md.TUnit/Providers/AzureDevOps/AzureDevOpsBuildDefinitionTests.cs`,
  `AzureDevOpsVariableGroupTests.cs` and the factory tests next to them. Their fixtures
  (`TestData/azuredevops-build-definitions.json`, `azuredevops-variable-groups.json`) use
  per-element sensitivity maps, which Terraform never produces for a set.
- **Failing tests first:** one per resource type in those files, with list-level
  `"variable": true` and a removal from the middle of the set. Assert that the `<summary>`
  contains `❌ variable <code>foo</code>` and no `variable[`. Also cover a non-variable attribute
  changing together with variables.

### C. #706

- **Should have caught it:** `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownLintIntegrationTests.cs`
  (`Lint_AllTestPlans_PassAllRules`). After feature 163 split the fixture, no plan had sibling
  resources with the same per-resource heading in one module, and the allowlist hid the
  role-assignment case. It is Docker-category and returns early without Docker.
- **Failing tests first:**
  1. A non-Docker invariant in `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownInvariantTests.cs`
     asserting that no report from any test plan has duplicate sibling headings (MD024
     `siblings_only` semantics). It runs locally and covers all emitters at once.
  2. An un-split fixture with two sibling resources in one module sharing a large attribute and
     an H4 section (the un-split `azuredevops-long-principal-mapping` plan has both `group`/`members`
     Large values and `#### Members`). Add sibling NSGs, AzApi resources, and `count`/`for_each`
     instances with the same name, so that both the type and the index key are exercised.

## Open Questions

All answered by the Maintainer on 2026-12-09. `scripts/wp-append.sh` cannot mark an open
question as answered, so the three entries in `state.json` still carry the analyst's original
assumptions; the answers below take precedence.

1. **#706 scope:** fix all per-resource heading collisions in this release (Large values H5,
   provider H4 sections, AzApi Body/H6), with no follow-up issue.
2. **#706 form:** keep the headings at their current levels and add the resource to the heading
   text, not a bold paragraph.
3. **#706 heading text:** the module-relative address (`type.name[key]`) in code format, for
   example ``#### Members — `azuredevops_group.engineering` ``.

## Added scope D: secret leaks (Maintainer request before merge)

During Developer round 2 a secret leak in `azuredevops_variable_group` tables was found. The
Maintainer stopped the release (PR #717 open, not merged) and asked to fix it in this release and
to audit the renderer for similar leaks. An Issue Analyst subagent ran the audit out of band (the
stage was already `developer` after `--rework release-manager`; cost 174k tokens, 8 min). The
driver merged its findings here.

Reproductions are in `.tmp/167/sec/` (not committed). `sweep.py` builds one plan per resource
type and action from all TUnit fixtures with every top-level attribute marked sensitive on both
sides and greps the report for raw values; `sweepall.py` does the same for drift/prior state.
Leak counts are identical on `main` (`f77db757`) and the branch, except D3.

**Background for every AzDO fix:** a sensitive attribute inside a Terraform *set* marks the whole
set (`"variable": true`). For `azuredevops_variable_group` and `azuredevops_build_definition`, a
real plan only ever carries "the whole `variable` set is sensitive"; per-element marks do not
occur for these sets.

### Maintainer decisions (2026-12-09)

1. **Scope:** fix all of D1–D8 in this release.
2. **Whole-set sensitivity on AzDO variables (D2 policy):** keep showing names and values of
   non-secret variables; mask only real secrets (`is_secret` on either side, the
   `secret_variable` list). Honour per-element marks whenever they appear.
3. **#716 summary behaviour:** keep the current behaviour (the AzDO variable summary replaces the
   generic summary only when list-level sensitivity disabled generic name matching).

### D1. Variable group prints `secret_value` in clear text (reported leak; on main since v1.52.0)

- Repro: `.tmp/167/sec/vg-*.json` (create, delete, update add/modify/remove, `variable: true`),
  e.g. `| ➕ | \`token\` | - | \`false\` | - | \`is_secret: true\`<br>\`secret_value: LEAK1A\` |`;
  modify shows old and new secret in an inline diff.
- Root cause: `Providers/AzureDevOps/Models/VariableGroupExtractors.cs:22-29`
  `VariableColumnKeys` lacks `secret_value`/`is_secret`, so they become extras (`:166`) printed in
  the Expires cell (`VariableGroupFormatters.cs:44,116,165`). `IsSecret` comes only from the list
  name (`:88-89`, `:168`); `is_secret = true` on a `variable` element is ignored by masking
  (`VariableGroupFormatters.cs:138-146,186`) and by `CollectSecretVariableNames`
  (`VariableGroupExclusionFilter.cs:106-127`). Introduced in `d0ae4588`. The build definition does
  it right (`BuildDefinitionExtractors.cs:21-24` excludes `secret_value`, `:83` reads `is_secret`).
- Fix: add `secret_value`/`is_secret` to the column keys; `IsSecret = listIsSecret || is_secret`
  on either side; mask the Value cell when either side is secret; never output `secret_value`.
- Failing test first: `Build_VariableWithIsSecretAndSecretValue_DoesNotRenderSecretValue`
  (create, update add/modify, delete; `{"variable": true}`), new fixture
  `azuredevops-variable-group-secret-value-plan.json`; assert no `LEAK` token and
  `(sensitive / hidden)` present.

### D2. AzDO tables ignore per-element sensitivity marks (on main)

- Repro: `vg-value-sens-*.json`, `bd-value-sens-*.json` print per-element sensitive values.
- Root cause: `VariableGroupExtractors` and `BuildDefinitionExtractors` build rows from raw
  `before`/`after`; masking depends only on `is_secret`/list name, never on the sensitivity maps.
- Fix (per decision 2): whole-set `true` keeps showing non-secret variables; per-element marks
  mask the marked cells. Pin both behaviours with tests
  (`Build_VariableValueMarkedSensitivePerElement_MasksValue`, plus a whole-set test).
- Minor, no leak: a sensitive large value renders `(see Large values)` with nothing under Large
  values (`vg-value-sens-large.json`); fix together.

### D3. Branch only: the #716 variable summary prints names marked sensitive

- Repro: `bd-namesens-update.json` (only `name` marked per element) prints
  `➕ variable <code>LEAKNAME_NEW</code>` on the branch; main prints index paths.
- Root cause: `AzureDevOpsVariableSummary.Build` (`:54`, `UnmatchedLists`) reads names from raw
  state even when `variable[i].name` is marked sensitive.
- Fix: per decision 2, whole-set `true` keeps showing names (consistent with the table);
  an element-level sensitive name renders a placeholder in summary and table alike.
- Test: `Build_VariableNameMarkedSensitive_SummaryDoesNotContainName`.

### D4. Summary line context and tag badges ignore sensitivity (on main)

- Repro: `unmapped-create.json` prints `📁 LEAKA_RG`, `🌍 LEAKA_LOC`, `🔑 LEAKA_SUB` and tag badge
  `t: LEAKA_TAG`; `generic-delete-tags.json` prints the tag badge; mapped types print a sensitive
  `name` (storage account, key vault secret, subnet, vnet, `azapi_resource`, azuread user,
  private DNS records).
- Root cause: `MarkdownGeneration/Helpers/ResourceSummaryHtmlBuilder.cs:33-40` reads `name`,
  `resource_group_name`, `location`, `address_space[0]`, `subscription`, `subscription_id` raw;
  only generic types use the sensitivity-aware `SummaryDisplayIdentity` (`:47`), name only.
  `AppendRemainingMappedAttributes` (`:296`) and `BuildTagsBadges` (`:241-268`) are raw. Same
  pattern in `ResourceSummaryBuilder` and the provider summary builders (APIM
  `BuildSubresourceSummaryHtml`, role assignment, azuread, private DNS, firewall, NSG).
- Fix: pass flattened before/after sensitivity into summary and badge builders and use
  `SensitivityHelper.IsSensitiveAttribute` per side; omit or show `(sensitive)` unless
  `ShowSensitive`.
- Tests: `BuildSummaryHtml_LocationAndResourceGroupSensitive_DoesNotRenderValues`,
  `BuildTagsBadges_TagsSensitive_DoesNotRenderTagValues`.

### D5. AzApi update ignores ancestor sensitivity; metadata table is raw (on main)

- Repro: `azapi-body-true.json` (`body: true`) renders `| sku.name | \`Basic\` | \`Standard\` |`;
  `azapi-output-true.json` renders outputs in clear. Leaf marks and create/delete are masked.
- Root cause: `Providers/AzApi/Helpers/AzApiBodyRenderPlanner.Helpers.cs:134` (`Compare`) uses an
  exact `Contains(path)` instead of `AzApiSensitivityHelper.IsPathSensitive` (no parents, no root
  `""`). Create/delete (`AzApiBodyRenderPlanner.cs:250-252`) is correct. The `**Type:**` line and
  the name/parent_id/location table read raw state.
- Fix: `IsPathSensitive(path, before) || IsPathSensitive(path, after)` in `Compare`; gate the
  metadata fields on sensitivity.
- Tests: `BuildUpdatePlan_WholeBodySensitive_MasksAllProperties`, plus an `output: true` variant.

### D6. APIM named value shows the old secret when `secret` goes true → false (on main)

- Repro: `apim-secret-to-plain.json` renders `| value | \`LEAK5_OLDSECRET\` | \`public-value\` |`.
- Root cause: `Providers/AzureRM/Models/AzureRMApimNamedValueFactory.cs:98-103` resolves `secret`
  from the after state; `OverrideSensitiveValueWhenNotSecret` then unmasks both sides.
- Fix: unmask only when both sides have `secret == false` (the either-side rule used for AzDO).
- Test: `ApplyViewModel_SecretTrueToFalse_KeepsBeforeValueMasked`.

### D7. Provider table renderers rebuild rows from raw JSON (on main)

- Repro (sweep, `.tmp/167/sec/sweep-branch/`): NSG security rules; firewall network rule
  collection (rules table, `**Collection:**` header, summary names); route table routes; vnet
  subnets; azuread group members; azuredevops team/group/membership descriptors;
  build-definition trigger, repository and job blocks; `azurerm_role_assignment`
  `principal_id`/`description` (`RoleAssignmentViewModelFactory.cs:662` hard-codes
  `IsSensitive = false`). Firewall application rule collection: same pattern by code reading.
- Root cause: the `*RowExtractor`/`*ViewModelFactory` classes call `UncolumnedAttributeHelper.Extract`
  and read raw `before`/`after` without the sensitivity maps. Only
  `FirewallPolicyOtherAttributeChanges.cs:101-143` (`maskedExtras`) and the firewall policy RCG
  path do it right (0 leaks).
- Fix: one shared helper (row path → masked cell, honouring `ShowSensitive`) for columns and
  extras in every row extractor, modelled on `FirewallPolicyOtherAttributeChanges.AppendSingleState`.
- Tests: a parameterized invariant over every registered resource type that marks all attributes
  sensitive and asserts no raw state value appears (the `sweep.py` check as a test), plus
  targeted per-renderer tests where useful.

### D8. Outputs ignore sensitivity inside arrays (on main, low severity)

- Repro: output `o6` with `after_sensitive: [true, false]` renders `"LEAK7_ELEM2"`.
- Root cause: `MarkdownGeneration/ReportModelBuilder.Outputs.cs` `IsSensitiveValue` (`:246-247`)
  maps arrays to `false`; `CheckNestedSensitivity` (`:276-288`) does not descend into arrays.
- Fix: treat arrays like objects, recursively.
- Test: `BuildOutputs_ArrayElementSensitive_MasksOutput`.

### Checked and found safe

Default/generic attribute table (update, create, delete, replace; parent and list-level `true`;
before-only/after-only marks); generic `ChangedAttributesSummary` (paths only); named-element
summaries (`NamedListQualifier` refuses sensitive names); generic summary identity name; drift
and prior-state read-back; output changes (`true`, mismatches, nested objects); action
`config_values`; MsGraph `body`; firewall policy rule collection group; build-definition
`secret_value`; VG `secret_variable` list; Large-value routing in the AzDO renderers.

### Not in scope: name heuristics

Attributes such as `password`, `client_secret` or `*_key` without a sensitivity mark are not
masked anywhere, which matches Terraform's contract (providers mark them when their schema says
so). No name heuristic is added; provider secret flags (`is_secret`, `secret`) are handled
consistently with the either-side rule.

### Maintainer decision after code review round 3 (2026-12-09)

4. **No feature loss for sensitivity (overrides the Developer's D7 assumption):** a resource with
   sensitive values must keep its customized view. Do not fall back from provider-specific tables
   (NSG, firewall, role assignment, AzDO header tables, ...) to the default attribute table, do
   not skip provider summaries, and do not keep sensitive children out of parent-child merging.
   Mask the affected cells, extras and summary parts in place, with the either-side rule. Only
   fix the leaks; do not remove features. The Maintainer granted a fourth Developer attempt for
   this and for the round 3 findings.

### Maintainer decision during code review round 4 (2026-12-09)

5. **Sensitive booleans:** a boolean marked sensitive renders as `(sensitive)` in provider tables,
   like every other masked cell, not as `-` (which reads as "no value").
