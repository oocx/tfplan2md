# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 1 | 1 example_app |
| **Total** | **1** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ example_app <b><code>web</code></b> — <code>🆔 web</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| name | `🆔 web` |

#### 🎬 Actions — `example_app.web`

**action.example_notify.tainting** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| If it fails | Stop and mark the resource as tainted |
| Action block index | 0 |
| Actions list index | 0 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

**action.example_notify.continuing** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| If it fails | Show a warning and continue |
| Action block index | 0 |
| Actions list index | 1 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

**action.example_notify.halting** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| Action block index | 0 |
| Actions list index | 2 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

**action.example_notify.short_taint** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| If it fails | Stop and mark the resource as tainted |
| Action block index | 0 |
| Actions list index | 3 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

**action.example_notify.short_halt** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| Action block index | 0 |
| Actions list index | 4 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

**action.example_notify.future** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| If it fails | ActionOnFailureRetry |
| Action block index | 0 |
| Actions list index | 5 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

**action.example_notify.unset** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_create |
| Triggered by | `example_app.web` |
| Action block index | 0 |
| Actions list index | 6 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---

</details>

## 🎬 Other Actions

### Lifecycle actions without a matching resource change

**action.example_notify.orphan** — example_notify (registry.terraform.io/example/example)

| Property | Value |
| -------- | ----- |
| Trigger | after_update |
| Triggered by | `example_app.elsewhere` |
| If it fails | Stop and mark the resource as tainted |
| Action block index | 0 |
| Actions list index | 0 |

**Config**

| Key | Value |
| --- | ----- |
| `channel` | ops |

---
