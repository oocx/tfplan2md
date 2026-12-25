# Feature: Terraform 1.16 and 1.17 Plan Support

**Status:** proposed on 2026-12-25, waiting for the Maintainer's approval. Part of work item 171, for a 2.0 beta after
`2.0.0-beta.1`. The general rules in [specification.md](specification.md) apply, including R6 (no network) and R7
(sensitive values).

## Overview

A Terraform plan tells reviewers more than tfplan2md shows. The most serious case is misleading: with `destroy = false`,
new in Terraform 1.16, Terraform replaces a resource but leaves the old object in place, unmanaged. The report shows it
as an ordinary replacement, so reviewers assume the old object is gone. Failed checks, the reasons for replacements and
deletions, and new details of actions are missing.

The gaps were found by comparing the plan JSON types of Terraform 1.14.0 to 1.17.3 with the parser, and by rendering
hand-written plans with the 2.0 branch (`4b40d26d`) in both formats.

| Part | Plan data | Since | Report today |
|---|---|---|---|
| 1. Replacement that keeps the old object | `actions` is `["create","forget"]` or `["forget","create"]` | `destroy = false` on resources: 1.16.0; second order written since 1.16.3 | Ordinary "♻️ Replace" |
| 2. Check results | `checks[]` | Before 1.14 | Nothing |
| 3. Reasons for replacements and deletions | `action_reason`, `replace_paths` | Before 1.14 | HTML names the attributes that force a replacement, markdown does not; neither shows `action_reason` |
| 4. Action details | `on_failure`, `calling_resource_address` | 1.16 | Action without these details |
| 5. Deferred changes (proposed to drop, Q1) | `deferred_changes[]` | Before 1.14, experimental | "Plan is incomplete", without the resources |

## User Goals

- **See what stays behind.** An object that Terraform stops managing can still cost money, hold data or be exposed.
- **See failed checks in the report.** A failed `check` block is only a warning in Terraform, so it is easily lost in the
  pipeline log.
- **Understand why** a resource is replaced or destroyed, without opening the pipeline log.
- **Know the effect of a failing action** before approving the plan.

## Scope

### In Scope

#### 1. Replacement that keeps the old object

- Both orders of the action are recognised and shown as their own kind of change, distinct from a replacement that
  destroys the old object.
- The report says that the old object stays in place and is no longer managed by Terraform.
- It has its own row in the summary table, counts once in the total, and is not counted as a destroyed or an ordinary
  replaced resource.
- In HTML, "Review before applying" counts it separately, and it can be found with the action filters.
- The provider views (for example role assignments and AzAPI) treat its values like those of any other replacement.

#### 2. Check results

- The report has a "Checks" section when at least one result is `fail` or `error`. It covers `check` blocks,
  preconditions, postconditions, and conditions of variables and outputs, in all modules.
- Every failed instance is listed with its address, its result and all its messages. If a result has no instances, the
  address of the checked object is used.
- Results that passed or are only known after apply are counted, not listed.
- `error` means that Terraform could not evaluate the condition. The plan JSON does not contain the cause, so the report
  says that the pipeline log has it.
- The section comes directly after the summary, because it matters for the decision. HTML also counts failed checks in
  "Review before applying" and links to the resource if the report contains it.
- Messages are free text from the configuration. They are escaped like any other value and may have several lines.
- Terraform leaves the message empty if it refers to a sensitive or ephemeral value. The report then says that there is
  no message and that the pipeline log may explain it.

#### 3. Reasons for replacements and deletions

- Both formats show the reason inside the resource's details:

| `action_reason` | Text |
|---|---|
| `replace_because_cannot_update` | Replacement forced by `location` (all attributes from `replace_paths`) |
| `replace_because_tainted` | Replaced because the resource is tainted |
| `replace_by_request` | Replaced on request (`-replace`) |
| `replace_by_triggers` | Replaced because of `replace_triggered_by` |
| `delete_because_no_resource_config` | Destroyed because the resource is no longer in the configuration |
| `delete_because_no_module` | Destroyed because `module.network` is no longer in the configuration |
| `delete_because_wrong_repetition` | Destroyed because the resource now uses, or no longer uses, `count` or `for_each` |
| `delete_because_count_index` | Destroyed because index `[2]` is outside the range of `count` |
| `delete_because_each_key` | Destroyed because key `["blue"]` is not in `for_each` |
| `delete_because_no_move_target` | Destroyed because it was moved to an address that is not in the configuration |

- A deposed object is explained as a leftover of a replacement that failed partway.
- `replace_paths` is shown even when `action_reason` is missing, as HTML does today.
- An unknown reason is ignored. Terraform reserves the right to add values.

#### 4. Action details

- An action that does not stop the run on failure says so: `taint` or `continue`. The default, `halt`, is not shown.
- Terraform writes these values as `ActionOnFailureHalt`, `ActionOnFailureTaint` and `ActionOnFailureContinue`. The short
  forms are accepted too. Any other value is shown as it is.
- An action started with `-invoke` shows the resource it was called for, if the plan names one.

#### 5. Deferred changes (only if Q1 is answered with "keep")

- Each entry of `deferred_changes[]` is listed with its address, the planned action and the reason in plain words. It is
  not counted as a change of this plan.
- A plan that only has deferred changes no longer says "No changes".

#### 6. Compatibility and documentation

- Older plans, and OpenTofu plans, that lack this data render as before. Markdown changes only through parts 1 to 4.
- Tests with plans from Terraform 1.17 confirm that imports inside modules and the `store` block of `terraform_data`
  already render correctly, and that sensitive values in `store` stay hidden.
- `docs/features.md` and the 2.0 release notes describe the new output.

### Out of Scope

- **Terraform Policy results.** They are not in the plan JSON and would need a second input file. This needs its own
  investigation.
- **Generated configuration of imports** (`generated_config`), and the resource identity before and after a change.
- **Reasons for reading data sources** (`read_because_…`).
- **A new exit code for failed checks.**
- **Reasons in the drift section.** `action_reason` explains planned actions, not drift.
- **Output of `terraform query`, `terraform test` and Terraform Stacks.**
- **New command-line options.** Everything here is shown whenever the plan contains it.

## User Experience

The examples are markdown. HTML shows the same information with its existing notes, badges and tables.

### Replacement that keeps the old object

```markdown
| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ♻️ Replace | 2 | 2 azurerm_subnet |
| ⏏️ Replace, keep old | 1 | 1 azurerm_storage_account |
| **Total** | **3** | |
```

```markdown
♻️ azurerm_storage_account logs — *Old object is kept* | 🆔 stlogs 🌍 northeurope

> ⏏️ Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer
> managed by Terraform (`destroy = false`).
>
> ♻️ Replacement forced by `location`
```

HTML adds to "Review before applying": "⏏️ 1 replaced object stays in place without Terraform".

### Checks

```markdown
## 🧪 Checks

❌ 2 failed · ⏳ 1 known after apply · ✅ 12 passed

| Check | Result | Message |
| ----- | ------ | ------- |
| `check.certificate` | ❌ Failed | The certificate expires in 5 days. |
| `module.web.azurerm_linux_web_app.app["blue"]` | ❌ Failed | The app must use at least TLS 1.2. |
```

### Reasons

```markdown
♻️ azurerm_public_ip gateway — 🆔 pip-gateway

> ♻️ Replaced because the resource is tainted
```

### Action details

```markdown
| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `azurerm_linux_web_app.app` |
| If it fails | Stop and mark the resource as tainted |
```

For `continue`, the text is "Show a warning and continue". An invoked action has the row "Called for" with the address.

### Error behaviour

Missing or `null` data hides the part it belongs to. A wrong JSON type is reported like today for other plan sections.

## Success Criteria

- [ ] Plans with `["create","forget"]` and with `["forget","create"]` show the new kind of change in both formats, with
      its own summary row, and do not count it as an ordinary replacement or a deletion.
- [ ] The default and the `summary` template use the same summary row.
- [ ] A failed `check` block, precondition, postcondition, variable condition and output condition each appear in the
      Checks section with all messages, in the root module and in a child module.
- [ ] Results `error` and `unknown`, a result without instances, and an empty message are covered by tests.
- [ ] A plan whose checks all passed or are unknown has no Checks section.
- [ ] Check messages with markdown, HTML and line breaks are shown as text and break neither format.
- [ ] Each reason in the table of part 3 has a test in both formats. An unknown reason changes nothing.
- [ ] Markdown names the attributes that force a replacement, as HTML does.
- [ ] `taint` and `continue` are shown for actions, `halt` is not, and an invoked action names its calling resource.
- [ ] Sensitive values stay hidden in all new places, checked by the existing sentinel tests in both formats.
- [ ] Test plans created with Terraform 1.17 cover every part that the built-in `terraform_data` resource can produce.
      Hand-written plans are used only for the rest.
- [ ] Markdown of existing test and example plans changes only where a plan contains data from parts 1 to 4. Each
      changed snapshot is reviewed.
- [ ] The image stays within 2,200,000 bytes, and the report size budgets of R8 are met.

## Open Questions and Assumptions

The specification is written against the assumption in each row.

| # | Question | Assumption and reason |
|---|---|---|
| Q1 | Keep part 5, deferred changes? | **Drop it.** The option that allows deferrals, `-allow-deferral`, is accepted only by experimental Terraform builds, so ordinary plans should not contain deferred changes. |
| Q2 | Show a replacement that keeps the old object in its own summary row? | **Yes.** A note in the details alone is easy to miss when the resource is collapsed. |
| Q3 | Show the Checks section when nothing failed? | **No.** Conditions on variables would otherwise add a section to many plans that need no attention. |
| Q4 | Show the reasons in markdown too? | **Yes.** This adds a line to each replaced or destroyed resource in markdown, inside its details. |
| Q5 | Also fix part 1 in 1.x? | **No, 2.0 only.** The 1.x code treats these plans the same way, so 1.x stays misleading until users move to 2.0. |
