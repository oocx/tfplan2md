# Release Notes: Drift Noise Reduction

The `🌀 Drift Detected` section exists to show changes made outside Terraform, but three kinds of harmless drift buried them. This release classifies, groups and optionally hides that noise without losing any address or value.

## ✨ Features

- **Parent-collection drift against managed children (#683):** For `azurerm_network_security_group` / `azurerm_network_security_rule`, `azurerm_route_table` / `azurerm_route` and `azurerm_virtual_network` / `azurerm_subnet`, drift on a parent's inline elements is compared with the managed child resources in the refreshed `prior_state`. Elements that match their managed child are collapsed into a `🔁` group at the end of the drift section; elements that differ or are not managed by any child are flagged with `🚩` so a rule or route added outside Terraform stands out. Parents without child resources in the state render as before.
- **Likely provider read-back (#669):** `null -> value` drift of the same resource type and attribute path is grouped into one `📖` entry labelled "likely provider read-back", listing every address with its after value.
- **`--drift-ignore` and `--drift-ignore-file`:** Hide drift you have accepted with rules of the form `<resource type>.<attribute path>` (`*` for any type, `[*]` for any index or key). Hidden drift is never silent: a collapsed `🔕` note lists each matching rule with its resource count and addresses. Invalid rules fail the run with a message naming the rule and the expected form.

## 📚 Docs

- Updated `docs/features.md` and `docs/report-style-guide.md`; specification, design, code review and UAT plan are under `docs/features/166-drift-noise-reduction/`.

## ▶️ Getting started

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest --drift-ignore "*.tags" > plan.md
```

## 🔗 Commits

- `feat: add drift ignore rule model`
- `feat: add --drift-ignore and --drift-ignore-file`
- `feat: group likely provider read-back drift`
- `feat: index managed resources of the refreshed prior_state`
- `feat: describe drift matching on parent-child relationships`
- `feat: classify parent-collection drift against managed children`
- `feat: snapshot drift noise reduction and drop trailing spaces in attention lines`
- `fix: address drift noise reduction review findings`
