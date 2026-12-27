# Terraform Plan Report

## Summary

| Action | Count | Resource Types |
| -------- | ------- | ---------------- |
| ➕ Add | 26 | 1 azapi_resource<br/>1 azuread_group<br/>1 azuread_group_member<br/>1 azuread_group_without_members<br/>1 azuread_invitation<br/>1 azuread_service_principal<br/>1 azuread_user<br/>1 azurerm_api_management_api_operation<br/>1 azurerm_api_management_named_value<br/>1 azurerm_firewall_application_rule_collection<br/>1 azurerm_firewall_network_rule_collection<br/>1 azurerm_key_vault<br/>1 azurerm_key_vault_secret<br/>2 azurerm_log_analytics_workspace<br/>1 azurerm_pim_eligible_role_assignment<br/>1 azurerm_private_dns_a_record<br/>2 azurerm_resource_group<br/>2 azurerm_role_assignment<br/>1 azurerm_storage_account<br/>1 azurerm_subnet<br/>1 azurerm_subscription<br/>2 azurerm_virtual_network |
| 🔄 Change | 8 | 1 azuredevops_variable_group<br/>1 azurerm_firewall_network_rule_collection<br/>1 azurerm_key_vault<br/>1 azurerm_key_vault_secret<br/>1 azurerm_role_management_policy<br/>2 azurerm_storage_account<br/>1 azurerm_virtual_network |
| ♻️ Replace | 2 | 1 azurerm_network_security_group<br/>1 azurerm_subnet |
| ⏏️ Replace, keep old | 1 | 1 azurerm_storage_account |
| ❌ Destroy | 3 | 1 azurerm_role_assignment<br/>1 azurerm_storage_account<br/>1 azurerm_virtual_network |
| 📥 Import | 1 | 1 azurerm_resource_group |
| 🔀 Move | 1 | 1 azurerm_virtual_network |
| **Total** | **40** | |

## 🧪 Checks

❌ 1 failed · ⏳ 1 known after apply · ✅ 1 passed

| Check | Result | Message |
| ----- | ------ | ------- |
| `check.app_certificate` | ❌ Failed | The certificate of app.example.com expires in 5 days. |

## Resource Changes

### 📦 Module: root

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_resource_group <b><code>core</code></b> — <code>🆔 rg-tfplan2md-demo</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| location | `🌍 eastus` |
| name | `🆔 rg-tfplan2md-demo` |

**🏷️ Tags:**
 `environment: demo`
 `owner: tfplan2md`

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_storage_account <b><code>logs</code></b> — <code>🆔 sttfplan2mdlogs</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| account_replication_type | `LRS` |
| account_tier | `Standard` |
| allow_blob_public_access | `❌ false` |
| location | `🌍 eastus` |
| min_tls_version | `TLS1_2` |
| name | `🆔 sttfplan2mdlogs` |
| resource_group_name | `📁 rg-tfplan2md-demo` |

**🏷️ Tags:**
 `cost_center: ops`
 `environment: demo`

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_storage_account <b><code>data</code></b> — <code>🆔 sttfplan2mddata</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> | 2 🔧 account_replication_type, tags.cost_center</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| account_replication_type | `LRS` | `GRS` |
| tags.cost_center | - | `1234` |

#### 🎬 Actions — `azurerm_storage_account.data`

**action.azapi_resource_action.rotate_key** — azapi_resource_action (registry.terraform.io/azure/azapi)

| Property | Value |
| -------- | ----- |
| Trigger | after_update |
| Triggered by | `azurerm_storage_account.data` |
| If it fails | Show a warning and continue |
| Action block index | 0 |
| Actions list index | 0 |

---

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ azurerm_storage_account <b><code>archive</code></b> — *Old object is kept* | <code>🆔 sttfplan2mdarchiveweu</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 westeurope</code></summary>
<br>

> ⏏️ Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer managed by Terraform (`destroy = false`).
>
> ♻️ Replacement forced by `location`, `name`

| Attribute | Before | After |
| ----------- | -------- | ------- |
| location | `🌍 eastus` | `🌍 westeurope` |
| name | `🆔 sttfplan2mdarchive` | `🆔 sttfplan2mdarchiveweu` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ azurerm_storage_account <b><code>legacy</code></b> — <code>🆔 sttfplan2mdlegacy</code> in <code>📁 rg-old</code> <code>🌍 eastus</code></summary>
<br>

> ❌ Destroyed because the resource is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| account_replication_type | `LRS` |
| account_tier | `Standard` |
| location | `🌍 eastus` |
| name | `🆔 sttfplan2mdlegacy` |
| resource_group_name | `📁 rg-old` |

**🏷️ Tags:**
 `environment: old`

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_api_management_api_operation <b><code>get_profile</code></b> <code>Get Profile</code> — <code>users</code>/<code>get-profile</code> @ <code>apim-demo</code> in <code>📁 rg-tfplan2md-demo</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| api_management_name | `apim-demo` |
| api_name | `users` |
| display_name | `Get Profile` |
| operation_id | `get-profile` |
| resource_group_name | `📁 rg-tfplan2md-demo` |

<br/>
<details>
<summary>Large values: policy_content (1 line, 1 change), policy_xml (1 line, 1 change)</summary>

##### **policy_content:** — `azurerm_api_management_api_operation.get_profile`

```json
{
  "properties": {
    "displayName": "Example Policy",
    "mode": "All",
    "description": "A long description that exceeds the large-value threshold for formatting",
    "settings": {
      "foo": "bar",
      "baz": [
        1,
        2,
        3
      ]
    }
  }
}
```

##### **policy_xml:** — `azurerm_api_management_api_operation.get_profile`

```xml
<policies>
  <inbound>
    <base />
    <set-header name="x-test" exists-action="override" value="true" />
  </inbound>
  <backend>
    <base />
  </backend>
</policies>
```

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_api_management_named_value <b><code>client_id</code></b> — <code>🆔 IDP-WEB-CLIENT-ID</code> <code>apim-demo</code> in <code>📁 rg-tfplan2md-demo</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| api_management_name | `apim-demo` |
| name | `🆔 IDP-WEB-CLIENT-ID` |
| resource_group_name | `📁 rg-tfplan2md-demo` |
| secret | `❌ false` |
| value | `https://example.com/api` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_subscription <b><code>demo</code></b> — <code>🔑 Production (12345678-1234-1234-1234-123456789012)</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| subscription | `🔑 Production` |
| subscription_id | `🔑 Production` |

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_resource_group <b><code>imported</code></b> — 📥 *Imported* | <code>🆔 rg-imported-existing</code> <code>🌍 eastus</code></summary>
<br>

> 📥 Prior state from import is empty; the values below show the full desired state.

| Attribute | Value |
| ----------- | ------- |
| location | `🌍 eastus` |
| name | `🆔 rg-imported-existing` |

**🏷️ Tags:**
 `imported: true`

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>  azurerm_virtual_network <b><code>migrated</code></b> — 🔀 *Moved from* <code>module.legacy.azurerm_virtual_network.main</code> | <code>🆔 vnet-legacy</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> <code>🌐 10.50.0.0/16</code></summary>
<br>

_No attribute changes._

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azapi_resource <b><code>container_app</code></b> — <code>🆔 ca-tfplan2md-demo</code> <code>🌍 eastus</code></summary>
<br>

**Type:** `Microsoft.App/containerApps@2023-05-01`

| Attribute | Value |
|-----------|-------|
| name | `🆔 ca-tfplan2md-demo` |
| parent_id | `rg-tfplan2md-demo` |
| location | `🌍 eastus` |

**🏷️ Tags:**
 `environment: demo`

#### Body — `azapi_resource.container_app`

| Property | Value |
|----------|-------|
| managedEnvironmentId | ManagedEnvironments `🆔 cae-demo` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 Production` |
| configuration.secrets[0].name | `registry-password` |
| configuration.secrets[0].value | (sensitive) |
| template.scale.minReplicas | `1` |
| template.scale.maxReplicas | `10` |

###### `configuration.ingress` — `azapi_resource.container_app`

| Property | Value |
|----------|-------|
| external | `✅ true` |
| targetPort | `🔌 8080` |
| transport | `auto` |

###### `template.containers` Array — `azapi_resource.container_app`

| Index | name | image | resources.cpu | resources.memory |
|-------|-------|-------|-------|-------|
| [0] | `🆔 app` | `myregistry.azurecr.io/myapp:latest` | `0.5` | `1Gi` |

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_user <b><code>platform_admin</code></b> — <code>👤 Platform Admin</code> (<code>🆔 platform.admin@contoso.com</code>) <code>📧 platform.admin@contoso.com</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| display_name | `👤 Platform Admin` |
| mail | `📧 platform.admin@contoso.com` |
| user_principal_name | `🆔 platform.admin@contoso.com` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group <b><code>platform_engineers</code></b> — <code>👥 Platform Engineers</code> (<code>🆔 platform-engineers</code>) - Platform engineering team with infrastructure access | <code>3 👤 1 👥 1 💻</code> | ➕ 5 members</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Platform engineering team with infrastructure access` |
| display_name | `Platform Engineers` |
| mail_nickname | `platform-engineers` |

#### Members — `azuread_group.platform_engineers`

⚠️ **Warning:** This resource has children managed both inline and as separate resources. This configuration will cause conflicts.

| Change | Member | Terraform Resource |
| -------- | -------- | -------------------- |
| ➕ | `user-100` | `members attribute` |
| ➕ | `user-101` | `members attribute` |
| ➕ | `group-200` | `members attribute` |
| ➕ | `spn-300` | `members attribute` |
| ➕ | `user-100` | `azuread_group_member.platform_admin_member` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_service_principal <b><code>deployment_spn</code></b> — <code>💻 tfplan2md-deployment</code> (<code>🆔 app-deploy-001</code>) Service principal for automated deployments</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| application_id | `app-deploy-001` |
| description | `Service principal for automated deployments` |
| display_name | `tfplan2md-deployment` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_invitation <b><code>external_consultant</code></b> — <code>📧 consultant@external-partner.com</code> (<code>Guest</code>)</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| user_email_address | `📧 consultant@external-partner.com` |
| user_type | `Guest` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">

<summary>➕ azuread_group_without_members <b><code>readonly_group</code></b> — <code>👥 Read-Only Auditors</code> (<code>🆔 readonly-auditors</code>) - Auditor group with read-only access</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| description | `Auditor group with read-only access` |
| display_name | `Read-Only Auditors` |
| mail_nickname | `readonly-auditors` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azuredevops_variable_group <b><code>pipeline_vars</code></b> — <code>🆔 deploy-pipeline-vars</code> | 5 🔧 🔄 secret_variable <code>DEPLOY_TOKEN</code>, 🔄 variable <code>APP_VERSION</code>, ❌ variable <code>DEPRECATED_VAR</code>, +2 more</summary>
<br>

**Variable Group:** <code>deploy-pipeline-vars</code>

**Description:** <code>Pipeline variables for deployment</code>

#### Variables — `azuredevops_variable_group.pipeline_vars`

| Change | Name | Value | Enabled | Content Type | Expires |
| ------ | ---- | ----- | ------- | ------------ | ------- |
| ➕ | `NEW_FEATURE_FLAG` | `enabled` | `true` | - | - |
| 🔄 | `APP_VERSION` | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- <span style="background-color: #ffc0c0; color: #24292e;">1</span>.0.0</span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">2</span>.0.0</span></code> | `true` | - | - |
| 🔄 | `DEPLOY_TOKEN` | `(sensitive / hidden)` | `true` | - | - |
| 🔄 | `ENVIRONMENT` | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- <span style="background-color: #ffc0c0; color: #24292e;">s</span>t<span style="background-color: #ffc0c0; color: #24292e;">ag</span>in<span style="background-color: #ffc0c0; color: #24292e;">g</span></span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ <span style="background-color: #acf2bd; color: #24292e;">produc</span>ti<span style="background-color: #acf2bd; color: #24292e;">o</span>n</span></code> | `true` | - | - |
| ❌ | `DEPRECATED_VAR` | `old-value` | `true` | - | - |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ vault_kv_secret_v2 <b><code>app_secret</code></b></summary>
<br>

_No attribute changes._

</details>

---

### 📦 Module: `module.network`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_virtual_network <b><code>hub</code></b> — <code>🆔 vnet-hub</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> <code>🌐 10.0.0.0/16</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| address_space | `🌐 10.0.0.0/16` |
| location | `🌍 eastus` |
| name | `🆔 vnet-hub` |
| resource_group_name | `📁 rg-tfplan2md-demo` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_virtual_network <b><code>spoke</code></b> — <code>🆔 vnet-spoke</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> <code>🌐 10.1.0.0/16</code> | ➕ 1 subnets | ♻️ 1 subnets</summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| address_space | `🌐 10.1.0.0/16` |
| location | `🌍 eastus` |
| name | `🆔 vnet-spoke` |
| resource_group_name | `📁 rg-tfplan2md-demo` |

#### Subnets — `azurerm_virtual_network.spoke`

| Change | Name | Address Prefixes | NSG | Delegation | Other | Terraform Resource |
| -------- | -------- | -------- | -------- | -------- | -------- | -------------------- |
| ➕ | `🆔 snet-app` | `🌐 10.1.1.0/24` | - | - | `service_endpoints: ["Microsoft.Storage"]` | `module.network.azurerm_subnet.app` |
| ♻️ | `🆔 snet-db` | `🌐 10.1.20.0/24` | - | - | - | `module.network.azurerm_subnet.db` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_private_dns_a_record <b><code>🆔 api</code></b> — <code>api.contoso.local</code> <code>🌐 10.1.1.4 (in snet-app)</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| name | `🆔 api` |
| records | `🌐 10.1.1.4 (in snet-app)` |
| ttl | `300` |
| zone_name | `contoso.local` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_firewall_network_rule_collection <b><code>new_public</code></b> — <code>🆔 public-egress</code> in <code>📁 rg-tfplan2md-demo</code></summary>
<br>

**Collection:** `public-egress` | **Priority:** `110` | **Action:** `✅ Allow`

| Attribute | Value |
| ----------- | ------- |
| azure_firewall_name | `fw-demo` |
| resource_group_name | `📁 rg-tfplan2md-demo` |

#### Network Rules — `azurerm_firewall_network_rule_collection.new_public`

| Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |
| ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |
| `🆔 allow-http` | `🔗 TCP` | `🌐 10.1.1.0/24 (snet-app)` | `✳️` | `🔌 80` | `Allow outbound HTTP` |
| `🆔 allow-https` | `🔗 TCP` | `🌐 10.1.1.0/24 (snet-app)` | `✳️` | `🔌 443` | `Allow outbound HTTPS` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_virtual_network <b><code>branch</code></b> — <code>🆔 vnet-branch</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> <code>🌐 10.2.0.0/16</code> | 1 🔧 address_space</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| address_space | `🌐 10.2.0.0/16` | `🌐 10.2.0.0/16`<br>➕ `🌐 10.3.0.0/16` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_firewall_network_rule_collection <b><code>network_rules</code></b> — <code>🆔 network-rules</code> in <code>📁 rg-tfplan2md-demo</code> | 6 🔧 ➕ <code>🆔 allow-web-secure</code>, ➕ <code>🆔 allow-log-ingest</code>, ➕ <code>🆔 allow-icmp-ping</code>, +3 more</summary>
<br>

**Collection:** `network-rules` | **Priority:** `120` | **Action:** `✅ Allow`

#### Rule Changes — `azurerm_firewall_network_rule_collection.network_rules`

| Change | Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |
| -------- | ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |
| ➕ | `🆔 allow-web-secure` | `🔗 TCP` | `🌐 10.1.1.0/24 (snet-app)` | `🌐 10.1.3.0/24 (in vnet-spoke)` | `🔌 443` | `Secure web` |
| ➕ | `🆔 allow-log-ingest` | `🔗 TCP` | `🌐 10.1.4.0/24 (in vnet-spoke)` | `🌐 10.1.5.0/24 (in vnet-spoke)` | `🔌 8080` | `Log ingestion` |
| ➕ | `🆔 allow-icmp-ping` | `📡 ICMP` | `🌐 10.1.1.0/24 (snet-app)` | `🌐 10.1.4.0/24 (in vnet-spoke)` | `✳️` | `ICMP ping for network diagnostics` |
| 🔄 | `🆔 allow-dns` | 📨 UDP | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- 🌐 10.1.1.0/24 (snet-app)</span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ 🌐 10.1.1.0/24 (snet-app)<span style="background-color: #acf2bd; color: #24292e;">, 🌐 10.1.2.0/24 (snet-db, before)</span></span></code> | 🌐 168.63.129.16 | 🔌 53 | <code>DNS to Azure</code> |
| 🔄 | `🆔 allow-api` | 🔗 TCP | 🌐 10.1.1.0/24 (snet-app) | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- 🌐 10.<span style="background-color: #ffc0c0; color: #24292e;">1</span>.2.0/24 (snet-db, before)</span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ 🌐 10.<span style="background-color: #acf2bd; color: #24292e;">2</span>.2.0/24 (in vnet-branch)</span></code> | <code style="display:block; white-space:normal; padding:0; margin:0;"><span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">- 🔌 8443</span><br><span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;">+ 🔌 8443<span style="background-color: #acf2bd; color: #24292e;">, 🔌 9443</span></span></code> | <code>API tier</code> |
| ❌ | `🆔 allow-web` | `🔗 TCP` | `🌐 10.1.1.0/24 (snet-app)` | `🌐 10.1.3.0/24 (in vnet-spoke)` | `🔌 80` | `Legacy HTTP` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>♻️ azurerm_network_security_group <b><code>app</code></b> — <code>🆔 nsg-app</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> | ➕ 3 security rules | ❌ 1 security rules</summary>
<br>

> ♻️ Replacement forced by `security_rule`

#### Security Rules — `azurerm_network_security_group.app`

| Change | Name | Priority | Direction | Access | Protocol | Source Addresses | Source Ports | Destination Addresses | Destination Ports | Description |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| ➕ | `🆔 allow-https` | `100` | `⬇️ Inbound` | `✅ Allow` | `🔗 TCP` | `✳️` | `✳️` | `✳️` | `🔌 443` | - |
| ➕ | `🆔 deny-rdp` | `200` | `⬇️ Inbound` | `⛔ Deny` | `🔗 TCP` | `✳️` | `✳️` | `✳️` | `🔌 3389` | `Block RDP from internet` |
| ➕ | `🆔 allow-outbound-https` | `300` | `⬆️ Outbound` | `✅ Allow` | `🔗 TCP` | `✳️` | `✳️` | `✳️` | `🔌 443` | `Allow outbound HTTPS` |
| ❌ | `🆔 allow-http` | `100` | `⬇️ Inbound` | `✅ Allow` | `🔗 TCP` | `✳️` | `✳️` | `✳️` | `🔌 80` | - |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ azurerm_virtual_network <b><code>decom</code></b> — <code>🆔 vnet-old</code> in <code>📁 rg-old</code> <code>🌍 eastus</code> <code>🌐 10.50.0.0/16</code></summary>
<br>

> ❌ Destroyed because the resource is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| address_space | `🌐 10.50.0.0/16` |
| location | `🌍 eastus` |
| name | `🆔 vnet-old` |
| resource_group_name | `📁 rg-old` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_firewall_application_rule_collection <b><code>web_access</code></b> — <code>🆔 app-web-access</code> in <code>📁 rg-tfplan2md-demo</code></summary>
<br>

**Collection:** `app-web-access` | **Priority:** `200` | **Action:** `✅ Allow`

| Attribute | Value |
| ----------- | ------- |
| azure_firewall_name | `fw-hub` |
| resource_group_name | `📁 rg-tfplan2md-demo` |

#### Application Rules — `azurerm_firewall_application_rule_collection.web_access`

| Rule Name | Protocols | Source Addresses | Source IP Groups | Target FQDNs | FQDN Tags | Description |
| --- | --- | --- | --- | --- | --- | --- |
| `🆔 allow-github` | `Https:443` | `10.0.1.0/24` |  | `github.com, *.github.io, api.github.com` |  | `GitHub access for CI/CD` |
| `🆔 allow-azure-services` | `Https:443, Http:80` | `10.0.0.0/16` |  | `*.azure.com, *.azurewebsites.net, *.windows.net, ... +3 more` |  | `Azure platform services` |
| `🆔 allow-monitoring` | `Https:443` | `10.0.2.0/24` |  | `*.applicationinsights.azure.com, *.monitor.azure.com` |  | `Monitoring endpoints` |

</details>

---

### 📦 Module: `module.security`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>rg_reader</code></b> — <code>👤 Jane Doe</code> → <code>🛡️ Reader</code> on <code>📁 rg-tfplan2md-demo</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-tfplan2md-demo` in subscription `🔑 Production` |
| role_definition_id | `🛡️ Reader` |
| principal_id | `👤 Jane Doe` |
| principal_type | `👤 User` |
| role_definition_name | `🛡️ Reader` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Jane Doe | `00000000-0000-0000-0000-000000000001` | mapping: users |
| Reader | `acdd72a7-3385-48ef-bd42-f606fba81ae7` | built-in |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_role_assignment <b><code>storage_reader</code></b> — <code>👥 DevOps Team</code> → <code>🛡️ Storage Blob Data Reader</code> on Storage Account <code>sttfplan2mdlogs</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| scope | Storage Account `🆔 sttfplan2mdlogs` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 Production` |
| role_definition_id | `🛡️ Storage Blob Data Reader` |
| principal_id | `👥 DevOps Team` |
| principal_type | `👥 Group` |
| role_definition_name | `🛡️ Storage Blob Data Reader` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| DevOps Team | `00000000-0000-0000-0000-000000000002` | mapping: groups |
| Storage Blob Data Reader | `2a2b9908-6ea1-4ae2-8e65-a410df84e7d1` | built-in |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_pim_eligible_role_assignment <b><code>ops</code></b> — Assign <code>🛡️ Owner</code> to <code>👤 Jane Doe</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| principal_id | `👤 Jane Doe` |
| principal_type | `👤 User` |
| role_definition_id | `🛡️ Owner` |
| scope | `📁 rg-tfplan2md-demo` in subscription `🔑 Production` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Owner | `8e3af657-a8ff-443c-a75c-2fe8c4bcb635` | built-in |
| Jane Doe | `00000000-0000-0000-0000-000000000001` | mapping: users |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_role_management_policy <b><code>ops</code></b> — <code>🛡️ Reader</code> in <code>🗂️ Tenant Contoso Corp root</code></summary>
<br>

_No attribute changes._
<details><summary>🆔 Identifiers (2)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Reader | `acdd72a7-3385-48ef-bd42-f606fba81ae7` | built-in |
| Contoso Corp | `mg-root` | mapping: tenants |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_key_vault <b><code>main</code></b> — <code>🆔 kv-tfplan2md</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| enabled_for_deployment | `✅ true` |
| location | `🌍 eastus` |
| name | `🆔 kv-tfplan2md` |
| public_network_access_enabled | `✅ true` |
| resource_group_name | `📁 rg-tfplan2md-demo` |
| sku_name | `standard` |
| tenant_id | `🏢 Contoso Tenant` |

**🏷️ Tags:**
 `environment: demo`
 `owner: security`

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Contoso Tenant | `11111111-2222-3333-4444-555555555555` | mapping: tenants |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_log_analytics_workspace <b><code>security</code></b> — <code>🆔 law-security</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| location | `🌍 eastus` |
| name | `🆔 law-security` |
| resource_group_name | `📁 rg-tfplan2md-demo` |
| retention_in_days | `90` |
| sku | `PerGB2018` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_key_vault_secret <b><code>db_password</code></b> — <code>🆔 db-password</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| content_type | `password` |
| key_vault_id | Key Vault `🆔 kv-tfplan2md` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 Production` |
| name | `🆔 db-password` |
| value | `(sensitive)` |

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_key_vault_secret <b><code>audit_policy</code></b> — <code>🆔 audit-policy</code> | 1 🔧 value</summary>
<br>

Large values: value (4 lines, 2 changes)

##### **value:** — `azurerm_key_vault_secret.audit_policy`

<pre style="font-family: monospace; line-height: 1.5;"><code>line1: allow
<span style="background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">- line2: log <span style="background-color: #ffc0c0; color: #24292e;">o</span>l<span style="background-color: #ffc0c0; color: #24292e;">d</span> activity</span>
<span style="background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: block; padding-left: 8px; margin-left: 0;">+ line2: log <span style="background-color: #acf2bd; color: #24292e;">critica</span>l activity</span>
line3: end
</code></pre>

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_storage_account <b><code>analytics</code></b> — <code>🆔 sttfplan2mdanalytics</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> | 3 🔧 account_replication_type, min_tls_version, tags.retention</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| account_replication_type | `LRS` | `ZRS` |
| min_tls_version | - | `TLS1_2` |
| tags.retention | - | `long` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>🔄 azurerm_key_vault <b><code>audit</code></b> — <code>🆔 kv-audit</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code> | 2 🔧 public_network_access_enabled, tags.tier</summary>
<br>

| Attribute | Before | After |
| ----------- | -------- | ------- |
| public_network_access_enabled | `✅ true` | `❌ false` |
| tags.tier | - | `gold` |

</details>

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>❌ azurerm_role_assignment <b><code>obsolete</code></b> — remove <code>🛡️ Reader</code> on <code>📁 rg-old</code> from <code>💻 Legacy App</code></summary>
<br>

> ❌ Destroyed because the resource is no longer in the configuration

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-old` in subscription `🔑 Production` |
| role_definition_id | `🛡️ Reader` |
| principal_id | `💻 Legacy App` |
| principal_type | `💻 ServicePrincipal` |
| role_definition_name | `🛡️ Reader` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Reader | `acdd72a7-3385-48ef-bd42-f606fba81ae7` | built-in |
| Legacy App | `00000000-0000-0000-0000-000000000005` | mapping: servicePrincipals |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>

</details>

---

### 📦 Module: `module.network.module.monitoring`

<details style="margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;">
<summary>➕ azurerm_log_analytics_workspace <b><code>core</code></b> — <code>🆔 law-core</code> in <code>📁 rg-tfplan2md-demo</code> <code>🌍 eastus</code></summary>
<br>

| Attribute | Value |
| ----------- | ------- |
| location | `🌍 eastus` |
| name | `🆔 law-core` |
| resource_group_name | `📁 rg-tfplan2md-demo` |
| retention_in_days | `30` |
| sku | `PerGB2018` |

</details>

## Refactoring Summary

| Operation | Resource | Details | Status |
| --------- | -------- | ------- | ------ |
| 📥 Import | `azurerm_resource_group.imported` — <code>rg-imported-existing</code> | ID: `📁 rg-imported-existing` in subscription `🔑 12345678-1234-1234-1234-123456789012` | ✅ Ready |
| 🔀 Move | `azurerm_virtual_network.migrated` — <code>vnet-legacy</code> | From: `module.legacy.azurerm_virtual_network.main` | ✅ Ready |
