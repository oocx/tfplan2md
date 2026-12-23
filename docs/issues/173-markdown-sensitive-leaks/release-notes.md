# Release Notes: Sensitive Values Hidden Wherever They Move

This release fixes cases in which a report showed a sensitive value without `--show-sensitive`. Please update if your
reports are visible to people who may not see the sensitive values of your plans.

## 🐛 Fixes

- **Values in lists that change their order:** Terraform marks sensitive values by position. When a list element moved, the report could show a sensitive value, because it read the mark of the wrong position. This affected firewall policy rules and rule collections, network security rules, routes, subnets, AzApi and msgraph bodies, and lists in all other resources.
- **Condition version of role assignments:** a sensitive `condition_version` (azurerm) or `conditionVersion` (AzApi) was shown in the heading of the condition. The heading now shows `Condition (ABAC version (sensitive))`.
- **Large secret variables in Azure DevOps:** a long value of a variable with `is_secret = true` was hidden in the table but shown under "Large values". Plans of the Azure DevOps provider normally mark all variables as sensitive and were then not affected.
- **Values that become sensitive:** when a plan marks a value as sensitive without changing it, the old value is now hidden too, also in lists, in pipeline variables and in the drift section.
- **Values that are no longer sensitive:** the new value is now visible. Before, many parts of the report hid it because the old value was sensitive. In the same way, an old public value stays visible when the new value is sensitive.
- **Secret variables in build definitions:** a changed `secret_value` is now shown as a changed variable with a hidden value. Before, the report did not show this change.
- **Child resources:** when a child such as a route or a security rule moves between a block in its parent and a resource of its own, a value that is sensitive in one of them is now hidden in the other one too. This includes names and group members, and the drift section of the parent.

Reports of plans without sensitive values do not change, and `--show-sensitive` still shows all values.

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
- `fix: show values that are not sensitive on their side of a change`
- `fix: hide IDs of sensitive role conditions and other findings of the fifth review`
