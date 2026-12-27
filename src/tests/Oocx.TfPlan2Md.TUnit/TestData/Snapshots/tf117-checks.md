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

❌ 3 failed · ⚠️ 1 not evaluated · ⏳ 1 known after apply · ✅ 7 passed

| Check | Result | Message |
| ----- | ------ | ------- |
| `check.certificate` | ❌ Failed | Renew it this week.<br/>The certificate of shop.example.com expires in 5 days. |
| `check.not_evaluated` | ⚠️ Not evaluated | No message. The pipeline log may explain it. |
| `check.secret` | ❌ Failed | No message. The pipeline log may explain it. |
| `module.web.check.health` | ❌ Failed | The module \*\*should\*\* use &lt;b&gt;TLS 1.3&lt;/b&gt; &#124; not \`1.2\`. |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>changed</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `v2` |

</details>

---

### 📦 Module: `module.web`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>app["green"]</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `green` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ terraform_data <b><code>app["yellow"]</code></b></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| input | `yellow` |

</details>

## 📤 Outputs

| Change | Name | Description | Sensitive | Value |
| ------ | ---- | ----------- | --------- | ----- |
| ➕ | `days` |  | No | `5` |
