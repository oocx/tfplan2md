# Release Notes: Unchanged Secrets Hidden in AzApi JSON Text

This release fixes a case in which a report showed a sensitive value without `--show-sensitive`, and a crash on Azure
DevOps variables with the same name. Please update if your AzApi resources write `body` with `jsonencode` and your
reports are visible to people who may not see the sensitive values of your plans.

## 🐛 Fixes

- **AzApi JSON text:** when a plan newly marked a JSON text `body` or `output` as sensitive and one value in it changed, the report showed the old values of the secrets that did not change. They now read `(sensitive)`, and public values that changed stay visible. This also applies to a `body` that changes from text to an object (azapi 1.x to 2.x).
- **Role assignment conditions:** an unchanged ABAC condition in such a JSON text, including its GUIDs, was shown in the condition section. It is now hidden.
- **Drift:** the drift section showed the whole old JSON text, including the secret. It now hides a text that contains a hidden value.
- **Variables with the same name:** a variable group or build definition with two variables of one name, also names that differ only in case, ended the run with `Argument_AddingDuplicateWithKey` and no report. Every variable now has its own row.

`--show-sensitive` still shows all values.

## ⚠️ Known limits

- JSON text in other resource types (for example `jsonencode` in a policy attribute) is compared as one value. When only the new state marks it, a secret inside a changed text can still show in the old value.
- JSON text nested inside a `body` value is also compared as one value.

## 📚 Docs

- Analysis and code review are under `docs/issues/174-json-text-leak-and-duplicate-variables/`.

## ▶️ Getting started

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest > plan.md
```

## 🔗 Commits

- `fix: hide unchanged secrets in AzApi JSON text and accept repeated variable names`
