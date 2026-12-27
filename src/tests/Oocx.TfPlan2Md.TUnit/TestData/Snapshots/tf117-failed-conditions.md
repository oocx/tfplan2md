# Terraform Plan Report

> 🛑 **Plan errored** — Terraform encountered errors while computing this plan.
> ⛔ **Plan is not applyable** — Terraform refused to apply this plan.
> ⚠️ **Plan is incomplete** — this plan does not represent the full intended state.

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 3 | 3 terraform_data |
| **Total** | **3** | |

## 🧪 Checks

❌ 10 failed · ✅ 2 passed

| Check | Result | Message |
| ----- | ------ | ------- |
| `check.certificate` | ❌ Failed | Root check failed.<br/>Second \*\*line\*\* with &lt;b&gt;HTML&lt;/b&gt;, a &#124; pipe and a \`tick\`. |
| `module.web.check.health` | ❌ Failed | Child check failed. |
| `module.web.output.zone` | ❌ Failed | Child output condition failed. |
| `module.web.terraform_data.post` | ❌ Failed | Child postcondition failed. |
| `module.web.terraform_data.pre` | ❌ Failed | Child precondition failed. |
| `module.web.var.zone` | ❌ Failed | Zone 9 does not exist. |
| `output.days` | ❌ Failed | Root output condition failed. |
| `terraform_data.post["blue"]` | ❌ Failed | Root postcondition failed for blue. |
| `terraform_data.pre` | ❌ Failed | Root precondition failed. |
| `var.days` | ❌ Failed | Days must be more than 30. |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>post["blue"]</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `blue` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>post["green"]</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `green` |

</details>

---

### 📦 Module: `module.web`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>post</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `x` |

</details>
