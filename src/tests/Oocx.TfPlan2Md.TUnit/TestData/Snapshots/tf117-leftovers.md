# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ❌ Destroy | 3 | 3 terraform_data |
| ⏏️ Forget | 2 | 2 terraform_data |
| **Total** | **5** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>kept_gone</code></b></summary>
<br>

> ❌ Destroyed because the resource is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| id | `edebd5a8-0d42-c411-3171-4d67dc821b9d` |
| input | `x` |
| output | `x` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>⏏️ terraform_data <b><code>kept_worker[0]</code></b> (deposed <code>5e6f7a8b</code>) — *Removed from state*</summary>
<br>

> ⏏️ This resource will no longer be managed by Terraform, but will not be destroyed.
>
> ⏏️ No longer managed because it is left over from a replacement that failed partway

| Attribute | Value |
| ----------- | ------- |
| id | `90bd4683-922e-3656-b40e-1f39a7de36fb` |
| input | `worker` |
| output | `worker` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>⏏️ terraform_data <b><code>kept_worker[1]</code></b> — *Removed from state*</summary>
<br>

> ⏏️ This resource will no longer be managed by Terraform, but will not be destroyed.
>
> ⏏️ No longer managed because index `[1]` is outside the range of `count`

| Attribute | Value |
| ----------- | ------- |
| id | `bae9d649-2867-e446-11d6-3133910ace98` |
| input | `worker` |
| output | `worker` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>leftover</code></b> (deposed <code>4f1a2b3c</code>)</summary>
<br>

> ❌ Destroyed because it is left over from a replacement that failed partway

| Attribute | Value |
| ----------- | ------- |
| id | `1ff9e66b-5b96-2aba-15f1-fe787406fbfa` |
| input | `certificate` |
| output | `certificate` |

</details>

---

### 📦 Module: `module.network["spoke"]`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ terraform_data <b><code>inside</code></b></summary>
<br>

> ❌ Destroyed because `module.network["spoke"]` is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| id | `376cc1d9-7a63-643e-9aa0-cf794a4bdf03` |
| input | `spoke` |
| output | `spoke` |

</details>
