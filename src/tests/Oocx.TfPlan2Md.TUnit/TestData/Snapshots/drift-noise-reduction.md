# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| 🔄 Change | 1 | 1 azurerm_route_table |
| **Total** | **1** | |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_route_table <b><code>shared</code></b> — <code>🆔 rt-shared</code> in <code>📁 rg-network</code> <code>🌍 westeurope</code> | 1 🔧 tags.env</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| tags.env | - | `prod` |

#### Routes — `azurerm_route_table.shared`

_2 routes unchanged._

</details>

## 🌀 Drift Detected

<details><summary>🚩 azuread_group <code>azuread_group.admins</code> — <code>👥 Platform Admins</code> — 1 <code>members</code> entry not managed by any <code>azuread_group_member</code> in this state: <code>00000005-aaaa-4bbb-8ccc-000000000005</code></summary>

- ➕ <code>00000005-aaaa-4bbb-8ccc-000000000005</code>

</details>
<details><summary>🚩 azuredevops_group <code>azuredevops_group.release_managers</code> — <code>Release Managers</code> — 1 <code>members</code> entry not managed by any <code>azuredevops_group_membership</code> in this state: <code>aad.MDAwMDAwMDItYWFhYS00YmJi</code></summary>

- ➕ <code>aad.MDAwMDAwMDItYWFhYS00YmJi</code>

</details>
<details><summary>🚩 azurerm_network_security_group <code>azurerm_network_security_group.hub</code> — <code>nsg-hub</code> — 1 <code>security_rule</code> not managed by any <code>azurerm_network_security_rule</code> in this state: <code>allow-any-inbound&#124;v2</code></summary>

- ➕ <code>security_rule["allow-any-inbound&#124;v2"]</code>
  - <code>access</code>: <code>Allow</code>
  - <code>description</code>:
  - <code>destination_address_prefix</code>: <code>*</code>
  - <code>destination_port_range</code>: <code>*</code>
  - <code>direction</code>: <code>Inbound</code>
  - <code>priority</code>: <code>100</code>
  - <code>protocol</code>: <code>*</code>
  - <code>source_address_prefix</code>: <code>*</code>
  - <code>source_port_range</code>: <code>*</code>

</details>
<details><summary>🚩 azurerm_network_security_group <code>azurerm_network_security_group.legacy</code> — <code>nsg-legacy</code> — 2 <code>security_rule</code> elements not managed by any <code>azurerm_network_security_rule</code> in this state: <code>allow-old</code>, <code>allow-rdp</code></summary>

- ❌ <code>security_rule["allow-old"]</code> — removed; not managed by any <code>azurerm_network_security_rule</code> in this state
  - <code>access</code>: <code>Allow</code>
  - <code>description</code>:
  - <code>destination_address_prefix</code>: <code>*</code>
  - <code>destination_port_range</code>: <code>8080</code>
  - <code>direction</code>: <code>Inbound</code>
  - <code>priority</code>: <code>200</code>
  - <code>protocol</code>: <code>Tcp</code>
  - <code>source_address_prefix</code>: <code>*</code>
  - <code>source_port_range</code>: <code>*</code>
- ➕ <code>security_rule["allow-rdp"]</code>
  - <code>access</code>: <code>Allow</code>
  - <code>description</code>:
  - <code>destination_address_prefix</code>: <code>*</code>
  - <code>destination_port_range</code>: <code>3389</code>
  - <code>direction</code>: <code>Inbound</code>
  - <code>priority</code>: <code>300</code>
  - <code>protocol</code>: <code>Tcp</code>
  - <code>source_address_prefix</code>: <code>10.10.0.0/16</code>
  - <code>source_port_range</code>: <code>*</code>

</details>
<details><summary>🚩 azurerm_route_table <code>azurerm_route_table.shared</code> — <code>rt-shared</code> — 3 <code>route</code> elements need review: <code>route-c</code>, <code>route-x</code>, <code>route-y</code></summary>

- 🔄 <code>route["route-c"]</code> — differs from managed <code>azurerm_route.route_c</code>
  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code> → <code>10.0.0.5</code> (managed resource has <code>10.0.0.4</code>)
- ❌ <code>route["route-x"]</code> — removed, but still managed by <code>azurerm_route.route_x</code>
  - <code>address_prefix</code>: <code>10.40.0.0/16</code>
  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code>
  - <code>next_hop_type</code>: <code>VirtualAppliance</code>
- ➕ <code>route["route-y"]</code> — not managed by any <code>azurerm_route</code> in this state
  - <code>address_prefix</code>: <code>10.50.0.0/16</code>
  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code>
  - <code>next_hop_type</code>: <code>VirtualAppliance</code>

</details>
<details><summary>🚩 azurerm_virtual_network <code>azurerm_virtual_network.core</code> — <code>vnet-core</code> — 1 <code>subnet</code> differs from its managed <code>azurerm_subnet</code>: <code>data</code></summary>

- 🔄 <code>subnet["data"]</code> — differs from managed <code>azurerm_subnet.data</code>
  - <code>security_group</code>:  → <code>/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-network/providers/Microsoft.Network/networkSecurityGroups/nsg-data</code> (managed resource has no <code>security_group</code>)

</details>
<details><summary>🌀 1 azurerm_network_security_group resources — <code>tags.owner</code>: <code>network-team</code> → <code>platform-team</code></summary>

- <code>azurerm_network_security_group.hub</code>

</details>
<details><summary>🌀 1 azurerm_route resources — <code>next_hop_in_ip_address</code>: <code>10.0.0.3</code> → <code>10.0.0.4</code></summary>

- <code>azurerm_route.route_c</code>

</details>
<details><summary>🌀 1 azurerm_storage_container resources — <code>metadata.env</code>:  → <code>prod</code></summary>

- <code>azurerm_storage_container.backup</code>

</details>
<details><summary>🔁 1 azuread_group resource — <code>members</code> drift matches managed <code>azuread_group_member</code> resources</summary>

- <code>azuread_group.admins</code>: ➕ <code>00000002-aaaa-4bbb-8ccc-000000000002</code> (<code>azuread_group_member.bob</code>)

</details>
<details><summary>🔁 1 azuredevops_team resource — <code>administrators</code> drift matches managed <code>azuredevops_team_administrators</code> resources</summary>

- <code>azuredevops_team.platform</code>: ➕ <code>aad.MDAwMDAwMTMtYWFhYS00YmJiLThjY2MtMDAwMDAwMDAwMDEz</code> (<code>azuredevops_team_administrators.platform</code>)

</details>
<details><summary>🔁 1 azuredevops_team resource — <code>members</code> drift matches managed <code>azuredevops_team_members</code> resources</summary>

- <code>azuredevops_team.platform</code>: ➕ <code>aad.MDAwMDAwMTEtYWFhYS00YmJiLThjY2MtMDAwMDAwMDAwMDEx</code> (<code>azuredevops_team_members.platform</code>), ➕ <code>aad.MDAwMDAwMTItYWFhYS00YmJiLThjY2MtMDAwMDAwMDAwMDEy</code> (<code>azuredevops_team_members.platform</code>)

</details>
<details><summary>🔁 1 azurerm_network_security_group resource — <code>security_rule</code> drift matches managed <code>azurerm_network_security_rule</code> resources</summary>

- <code>azurerm_network_security_group.hub</code>: 🔄 <code>deny-all</code> (<code>azurerm_network_security_rule.deny_all</code>)

</details>
<details><summary>🔁 2 azurerm_route_table resources — <code>route</code> drift matches managed <code>azurerm_route</code> resources</summary>

- <code>azurerm_route_table.hub</code>: ➕ <code>route-b</code> (<code>module.network.azurerm_route.route_b</code>)
- <code>azurerm_route_table.spoke</code>: ❌ <code>route-old</code> (no <code>azurerm_route</code> manages it any more)

</details>
<details><summary>🔁 1 azurerm_virtual_network resource — <code>subnet</code> drift matches managed <code>azurerm_subnet</code> resources</summary>

- <code>azurerm_virtual_network.core</code>: ➕ <code>app</code> (<code>azurerm_subnet.app</code>)

</details>
<details><summary>📖 1 azurerm_key_vault_secret resource — <code>value</code>: no value → set, likely provider read-back</summary>

- <code>azurerm_key_vault_secret.api</code>: <code>(sensitive)</code>

</details>
<details><summary>📖 3 azurerm_storage_container resources — <code>url</code>: no value → set, likely provider read-back</summary>

- <code>azurerm_storage_container.backup</code>: <code>https://stdata.blob.core.windows.net/backup</code>
- <code>azurerm_storage_container.data</code>: <code>https://stdata.blob.core.windows.net/data</code>
- <code>azurerm_storage_container.logs</code>: <code>https://stdata.blob.core.windows.net/logs</code>

</details>
