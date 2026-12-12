# Release Notes: GUID Display-Name Resolution

tfplan2md now shows the name behind an ID wherever a report displays one. This release also contains the review fixes from [#674](https://github.com/oocx/tfplan2md/issues/674) (fix 168).

## ⚠️ Output changes by default

Name resolution is **on by default**, so existing reports change: resolved IDs are replaced by icon and name in the cell, and a collapsed `🆔 Identifiers (N)` legend below the resource keeps the full ID and its source. Values that were already resolved (`tenant_id`, `principal_id`, `subscription_id`, role definitions, Azure DevOps members) lose their inline `name (GUID)` form and use the same cell format and legend. Resource summary lines of existing types show names without IDs; IDs without a known name stay in full.

To get the previous output, pass `--no-resolve-guids`. It removes the new names and all legends, and attributes recognised by name show the ID beside the name again.

## ✨ Features

- **Identity resolution for any attribute.** Works for any resource and provider, including `msgraph_resource` and `azapi_resource`, in attribute tables, collections, `Large values`, drift entries and summary lines. A name is also given to a value that is known after apply, when it references a plan resource directly.
- **Sources, first match wins:** the mapping file, resources of the plan itself (named by display name or address), then built-in catalogs (Entra roles, authentication strengths, common Microsoft first-party apps, Azure RBAC roles, Graph application permissions, Conditional Access keywords). Nothing calls a network service.
- **Path hints** such as `includeUsers`, `excludeLocations` or `included_users` resolve well-known, non-random IDs and keywords (for example `All` shows "All users"). This also covers `azuread_conditional_access_policy`.
- **Same name, different IDs:** both cells also show the full ID, so they never look alike.
- **New mapping sections:** `directoryRoles`, `applications` and `namedLocations`. `users`, `groups`, `servicePrincipals` and the new sections accept an object map or an array of `{ "id", "displayName" }`.
- **`--unresolved-guids <file>`** writes the GUIDs that could not be named, with their locations, as JSON. `scripts/lookup-unresolved-guids.py` looks them up in Microsoft Graph (needs Python 3 and `az login`) and adds them to the mapping file. Export commands for `az` cover directory roles and named locations. The script is not part of the Docker image.
- **msgraph summary lines** show what the object is (CA policy with state, named location, cross-tenant partner with its tenant, group, application, service principal, directory role assignment). On `--no-resolve-guids` the kind, name and state remain.
- **Names on existing summary lines** of types such as `azuread_group_member`, `azuread_app_role_assignment`, `azurerm_subscription`, `azurerm_role_assignment` and `azurerm_role_management_policy`.
- A long Azure DevOps descriptor that resolves no longer gets a `Large values` entry, because the identifier is in the legend.
- For msgraph resources, `Provider settings` now follows the legend (visible only when `Large values` exist).

## 🐛 Fixes (#674 review, fix 168)

- **msgraph summary lines show `body.displayName`**, so `for_each` instances can be told apart.
- **`--report-title` is escaped once:** `(__default)` no longer renders as `(\_\_default)`.
- **No more `(fatal: )` in the version line;** it shows `(unknown)` when git cannot give a commit (Docker image builds still show `(unknown)`).
- **No trailing dot** on whole-object `relevant_attributes` entries in "Other plan inputs" and inline annotations.
- **Principal mapping files accept arrays** of `{ "id", "displayName" }` for `users`, `groups` and `servicePrincipals`, as the README shows. They were silently ignored before.

## Known limitations

- `azurerm_role_assignment` shows a raw ID for principals known only from the plan, and names containing `<` or `>` are not escaped on its summary line. Both are planned as a follow-up.
- The new `az` export commands and the lookup script were not run against a real tenant.

## ▶️ Getting started

```bash
tfplan2md plan.json --principal-mapping principals.json --unresolved-guids unresolved.json
scripts/lookup-unresolved-guids.py unresolved.json principals.json
tfplan2md plan.json --no-resolve-guids   # previous output
```

See [Identity Resolution](https://github.com/oocx/tfplan2md/blob/main/docs/features.md#identity-resolution).

## 🔗 Commits

User-facing commits are listed in the pull request.
