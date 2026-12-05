# Release Notes: Complete Attribute Rendering

Resource-specific renderers used to drop attributes they did not know about, and several reports showed long identifiers or truncated lists. This release makes every attribute of a changed resource appear in the report, in the table or in the Large values section, and tightens how long values and unchanged child rows are shown.

## ✨ Features

- **Nothing is silently dropped (#695):** Resource-specific renderers (AzureRM, Azure DevOps, AzApi) now build on a shared default renderer. Attributes a custom renderer does not handle, and large or multi-line values, are rendered instead of omitted. A completeness test guards this invariant across the demo plans.
- **Long Azure DevOps descriptors (#667):** `vssgp.*`, `aad.*` and `svc.*` descriptors longer than 100 characters resolve via `--principal-mapping`, regardless of the large-value threshold. In attribute tables they show the short display value (for example `👥 Platform Readers`); Large values keeps the display value together with the full descriptor. Unmapped long values stay complete in Large values. Static `svc.*` keys in `azdoUsers` work. Graph API lookups remain out of scope.
- **Full NSG address lists (#666):** `azurerm_network_security_group` rules show every entry of `source_address_prefixes` and `destination_address_prefixes` (CIDRs, service tags, `*`) with semantic formatting, never "N items" or a truncated list.
- **Unchanged child rows (#679):** Inline parent-child tables hide unchanged rows on updates. When all rows are unchanged, the heading stays with a one-line note such as `_5 routes unchanged._`. `--show-unchanged-values` shows all rows.

## 🐛 Fixes

- AzApi `body` rendering for unchanged and replaced resources.
- Update summary lines no longer contain an empty `— |` segment when a resource has no context attributes.

## 📚 Docs

- Updated `docs/features.md`, `docs/architecture.md` and added ADR-013; specification, design and UAT plan are under `docs/features/163-complete-attribute-rendering/`.

## ▶️ Getting started

No new CLI options are required:

```bash
terraform show -json plan.tfplan | docker run -i oocx/tfplan2md:latest > plan.md
```

## 🔗 Commits

- `feat: add DefaultResourceRenderer hooks and formatter-aware large rendering`
- `feat: resolve long AzDO descriptors and large values regardless of threshold`
- `feat: compose AzureRM renderers onto DefaultResourceRenderer and render full NSG address lists`
- `feat: migrate AzDO and AzApi renderers and fix remaining child extractors`
- `feat: show unchanged child count note when parent-child table rows are all hidden`
- `feat: add completeness invariant and fix AzApi unchanged and replace body rendering`
- `feat: resolve code review findings for complete attribute rendering`
- `feat: show short display values for long identifiers in attribute tables`
- `fix: omit empty separator in update summaries without context attributes`
