# Release Notes: Sensitive Values Hidden on Both Sides

This release fixes cases in which a report showed a sensitive value without `--show-sensitive`. Please update if your
reports are visible to people who may not see the sensitive values of your plans.

## 🐛 Fixes

- **Values in lists that change their order:** Terraform marks sensitive values by position. When a list element moved or was renamed, the report could show a value that was marked only at the old or the new position. This affected firewall policy rules and rule collections, network security rules, routes, subnets, AzApi and msgraph bodies, and lists in all other resources. A value that is sensitive before or after the change is now hidden on both sides.
- **Condition version of role assignments:** a sensitive `condition_version` (azurerm) or `conditionVersion` (AzApi) was shown in the heading of the condition. The heading now shows `Condition (ABAC version (sensitive))`.
- **Large secret variables in Azure DevOps:** a long value of a variable with `is_secret = true` was hidden in the table but shown under "Large values". Plans of the Azure DevOps provider normally mark all variables as sensitive and were then not affected.
- **Outputs:** the value of an output is now also hidden in the plan that makes the output non-sensitive.
- **Drift:** a value or resource name that is sensitive in the planned change is now hidden in the drift section too, and the other way round.
- **Renamed or replaced Azure DevOps variables:** the value of a secret variable is now also hidden when a variable with another name has the same value after the change.
- **Secret variables in build definitions:** a changed `secret_value` is now shown as a changed variable with a hidden value. Before, the report did not show this change.
- **Child resources:** when a child such as a route or a security rule moves between a block in its parent and a resource of its own, a value that one of them marks is now hidden in both rows. This includes names and group members, and the drift section of the parent.

Changes stay visible as rows with `(sensitive)`. Reports of plans without sensitive values do not change, and
`--show-sensitive` still shows all values.

One rule stays as it was: an entry of a plain list, such as `["a", "b"]`, is masked only on the side where Terraform
marks it.

## 📚 Docs

- Analysis and code review are under `docs/issues/173-markdown-sensitive-leaks/`.

## ▶️ Getting started

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest > plan.md
```

## 🔗 Commits

- `fix: hide values that are sensitive on only one side of a change`
- `fix: follow sensitive values through renames, drift and prior state`
- `fix: hide sensitive values that only the prior state or a child resource marks`
- `fix: hide secrets that another block, attribute or variable takes over`
- `fix: hide names and values in a parent that only the child resource marks`
- `fix: show changed build definition secrets and public values of blocks with equal names`
