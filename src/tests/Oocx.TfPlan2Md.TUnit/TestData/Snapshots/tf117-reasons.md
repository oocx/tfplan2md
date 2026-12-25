# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 1 | 1 terraform_data |
| 🔄 Change | 1 | 1 terraform_data |
| ♻️ Replace | 4 | 4 terraform_data |
| ⏏️ Replace, keep old | 2 | 2 terraform_data |
| ❌ Destroy | 7 | 7 terraform_data |
| 🔀 Move | 1 | 1 terraform_data |
| **Total** | **15** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>after_move</code></b> — 🔀 *Moved from* <code>terraform_data.before_move</code></summary>
<br>

> ❌ Destroyed because it was moved to an address that is not in the configuration

| Attribute | Value |
| ----------- | ------- |
| id | `c5328e10-faf3-ff68-e999-54e128157277` |
| input | `moved` |
| output | `moved` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>app["blue"]</code></b></summary>
<br>

> ❌ Destroyed because key `["blue"]` is not in `for_each`

| Attribute | Value |
| ----------- | ------- |
| id | `c9cbabca-b49a-c585-49dc-f26871aff7b6` |
| input | `blue` |
| output | `blue` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ terraform_data <b><code>cannot_update</code></b></summary>
<br>

> ♻️ Replacement forced by `triggers_replace`

| Attribute | Before | After |
| ----------- | -------- | ------- |
| id | `5c7a4b2f-a7e9-e3e8-12eb-f47788c0bf23` | `(known after apply)` |
| output | `subnet` | `(known after apply)` |
| triggers_replace.name | `app` | `application` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ terraform_data <b><code>keep_old</code></b> — *Old object is kept*</summary>
<br>

> ⏏️ Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer managed by Terraform (`destroy = false`).
>
> ♻️ Replacement forced by `triggers_replace`

| Attribute | Before | After |
| ----------- | -------- | ------- |
| id | `2328b29e-ffa2-2a32-d0b1-23d609adb368` | `(known after apply)` |
| output | `logs` | `(known after apply)` |
| triggers_replace | ➖ `westeurope` | ➕ `northeurope` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ terraform_data <b><code>keep_old_create_first</code></b> — *Old object is kept*</summary>
<br>

> ⏏️ Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer managed by Terraform (`destroy = false`).
>
> ♻️ Replacement forced by `triggers_replace`

| Attribute | Before | After |
| ----------- | -------- | ------- |
| id | `a7487da4-2e35-eb0f-8c67-5e775e081af7` | `(known after apply)` |
| output | `archive` | `(known after apply)` |
| triggers_replace | ➖ `westeurope` | ➕ `northeurope` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>no_config</code></b></summary>
<br>

> ❌ Destroyed because the resource is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| id | `564a0867-e046-e724-7ff2-c97227fa9621` |
| input | `old` |
| output | `old` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>repetition[0]</code></b></summary>
<br>

> ❌ Destroyed because the resource now uses, or no longer uses, `count` or `for_each`

| Attribute | Value |
| ----------- | ------- |
| id | `47fa20f1-f14d-40c9-635a-bfdc8d0a32ac` |
| input | `single` |
| output | `single` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>repetition[1]</code></b></summary>
<br>

> ❌ Destroyed because the resource now uses, or no longer uses, `count` or `for_each`

| Attribute | Value |
| ----------- | ------- |
| id | `6503bbd6-5359-c657-8244-c4b5800ab53e` |
| input | `single` |
| output | `single` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>repetition["a"]</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `single` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ terraform_data <b><code>requested</code></b></summary>
<br>

> ♻️ Replaced on request (`-replace`)

| Attribute | Before | After |
| ----------- | -------- | ------- |
| id | `a8881b72-af86-63c4-0b62-202bc54efe18` | `(known after apply)` |
| output | `requested` | `(known after apply)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ terraform_data <b><code>tainted</code></b></summary>
<br>

> ♻️ Replaced because the resource is tainted

| Attribute | Before | After |
| ----------- | -------- | ------- |
| id | `52eec087-f7a2-21ef-b8fe-dfd56cdd31c2` | `(known after apply)` |
| output | `gateway` | `(known after apply)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ terraform_data <b><code>triggered</code></b></summary>
<br>

> ♻️ Replaced because of `replace_triggered_by`

| Attribute | Before | After |
| ----------- | -------- | ------- |
| id | `7d914eeb-dc7d-26b4-83bc-87924ab63488` | `(known after apply)` |
| output | `triggered` | `(known after apply)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 terraform_data <b><code>version</code></b> — 2 🔧 input, output</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| input | `v1` | `v2` |
| output | `v1` | `(known after apply)` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>worker[2]</code></b></summary>
<br>

> ❌ Destroyed because index `[2]` is outside the range of `count`

| Attribute | Value |
| ----------- | ------- |
| id | `439adffb-1524-b7fa-dc36-cee3ced84b84` |
| input | `worker-2` |
| output | `worker-2` |

</details>

---

### 📦 Module: `module.network`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>inside</code></b></summary>
<br>

> ❌ Destroyed because the resource is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| id | `665cf0e5-7f07-1499-5e22-601d8de466a3` |
| input | `inside` |
| output | `inside` |

</details>

## Refactoring Summary

| Operation | Resource | Details | Status |
| --------- | -------- | ------- | ------ |
| 🔀 Move | `terraform_data.after_move` | From: `terraform_data.before_move` | ✅ Ready |
