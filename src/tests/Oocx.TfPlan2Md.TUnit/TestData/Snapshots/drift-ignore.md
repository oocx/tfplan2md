# Terraform Plan Report

## Summary

No changes

## 🌀 Drift Detected

<details><summary>🌀 1 azurerm_storage_account resources — <code>tags.cost_center</code>: <code>cc-100</code> → <code>cc-200</code></summary>

- <code>azurerm_storage_account.main</code>

</details>
<details><summary>🔕 5 resources with ignored drift</summary>

- <code>*.etag</code> — 1 resource: <code>azurerm_storage_account.main</code>
- <code>azuredevops_git_repository.size</code> — 3 resources: <code>azuredevops_git_repository.api</code>, <code>azuredevops_git_repository.infra</code>, <code>azuredevops_git_repository.web</code>
- <code>azuredevops_build_definition.repository[*].branch_name</code> — 1 resource: <code>azuredevops_build_definition.ci</code>

</details>
