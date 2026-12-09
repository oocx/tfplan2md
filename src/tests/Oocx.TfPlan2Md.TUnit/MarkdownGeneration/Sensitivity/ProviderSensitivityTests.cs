using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Secret-leak regression tests for provider-specific renderers: AzApi ancestor sensitivity and metadata (D5), the API
/// Management named value <c>secret</c> transition (D6), and provider tables built from raw state (D7).
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
public class ProviderSensitivityTests
{
    /// <summary>Provider name of the AzureRM provider.</summary>
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";

    /// <summary>Provider name of the AzApi provider.</summary>
    private const string AzApi = "registry.terraform.io/azure/azapi";

    /// <summary>Provider name of the Azure DevOps provider.</summary>
    private const string AzureDevOps = "registry.terraform.io/microsoft/azuredevops";

    /// <summary>AzApi before state.</summary>
    private const string AzApiBefore = """
        {"type": "Microsoft.Automation/automationAccounts@2021-06-22", "name": "myAccount", "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/example-resources", "location": "westeurope",
         "body": {"properties": {"sku": {"name": "LEAK_BODY_OLD"}}}, "output": {"state": "LEAK_OUT_OLD", "sku": {"name": "LEAK_OUT_SKU"}}}
        """;

    /// <summary>AzApi after state.</summary>
    private const string AzApiAfter = """
        {"type": "Microsoft.Automation/automationAccounts@2021-06-22", "name": "myAccount", "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/example-resources", "location": "westeurope",
         "body": {"properties": {"sku": {"name": "LEAK_BODY_NEW"}}}, "output": {"state": "LEAK_OUT_NEW", "sku": {"name": "LEAK_OUT_SKU2"}}}
        """;

    /// <summary>
    /// Verifies that an AzApi update with <c>"body": true</c> masks every body property.
    /// </summary>
    [Test]
    public void BuildUpdatePlan_WholeBodySensitive_MasksAllProperties()
    {
        const string marks = """{"body": true, "output": {}}""";

        var block = ResourceBlock(Render(Plan("azapi_resource", AzApi, ["update"], AzApiBefore, AzApiAfter, marks, marks)), "ex");

        block.Should().NotContain("LEAK_BODY");
        block.Should().Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that an AzApi update with <c>"output": true</c> masks every output value.
    /// </summary>
    [Test]
    public void BuildUpdatePlan_WholeOutputSensitive_MasksAllOutputValues()
    {
        const string marks = """{"output": true}""";

        var block = ResourceBlock(Render(Plan("azapi_resource", AzApi, ["update"], AzApiBefore, AzApiAfter, marks, marks)), "ex");

        block.Should().NotContain("LEAK_OUT");
    }

    /// <summary>
    /// Verifies that sensitive AzApi metadata (type, name, parent_id, location) shows as <c>(sensitive)</c> in the metadata
    /// block instead of moving to the attribute table.
    /// </summary>
    [Test]
    public void Render_AzApiMetadataSensitive_DoesNotRenderValues()
    {
        const string after = """{"type": "Microsoft.Leak/things@2021-06-22", "name": "LEAK_NAME", "parent_id": "/subscriptions/LEAK_SUB/resourceGroups/LEAK_RG", "location": "LEAK_LOC", "body": {"properties": {"x": "visible-body"}}}""";
        const string marks = """{"type": true, "name": true, "parent_id": true, "location": true}""";

        var block = ResourceBlock(Render(Plan("azapi_resource", AzApi, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("Microsoft.Leak");
        block.Should().Contain("visible-body");
        block.Should().Contain("**Type:** `(sensitive)`");
    }

    /// <summary>
    /// Verifies that an API Management named value going from <c>secret = true</c> to <c>secret = false</c> keeps the
    /// former secret masked.
    /// </summary>
    [Test]
    public void ApplyViewModel_SecretTrueToFalse_KeepsBeforeValueMasked()
    {
        const string before = """{"name": "nv", "api_management_name": "apim", "resource_group_name": "rg", "display_name": "nv", "secret": true, "value": "LEAK_OLD_SECRET"}""";
        const string after = """{"name": "nv", "api_management_name": "apim", "resource_group_name": "rg", "display_name": "nv", "secret": false, "value": "public-value"}""";
        const string marks = """{"value": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_api_management_named_value", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK_OLD_SECRET");
        block.Should().Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a named value that is not secret on either side still shows its value (the existing override).
    /// </summary>
    [Test]
    public void ApplyViewModel_SecretFalseOnBothSides_ShowsValue()
    {
        const string before = """{"name": "nv", "api_management_name": "apim", "resource_group_name": "rg", "display_name": "nv", "secret": false, "value": "old-public"}""";
        const string after = """{"name": "nv", "api_management_name": "apim", "resource_group_name": "rg", "display_name": "nv", "secret": false, "value": "new-public"}""";
        const string marks = """{"value": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_api_management_named_value", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().Contain("new-public");
    }

    /// <summary>
    /// Verifies that an NSG whose security rules are sensitive keeps its security rules table, shows the rule values as
    /// <c>(sensitive)</c> in place, and still shows the modified rule as removed and added (Maintainer decision 4).
    /// </summary>
    [Test]
    public void Render_NsgSecurityRuleSensitive_KeepsRulesTableAndMasksValues()
    {
        const string before = """{"name": "nsg", "location": "westeurope", "resource_group_name": "rg", "security_rule": [{"name": "allow-db", "priority": 100, "direction": "Inbound", "access": "Allow", "protocol": "Tcp", "source_address_prefix": "10.9.9.1/32", "source_port_range": "*", "destination_address_prefix": "*", "destination_port_range": "1433", "description": "LEAK_DESC_OLD"}, {"name": "allow-web", "priority": 200, "direction": "Inbound", "access": "Allow", "protocol": "Tcp", "source_address_prefix": "*", "source_port_range": "*", "destination_address_prefix": "*", "destination_port_range": "443", "description": "web"}]}""";
        const string after = """{"name": "nsg", "location": "westeurope", "resource_group_name": "rg", "security_rule": [{"name": "allow-db", "priority": 100, "direction": "Inbound", "access": "Allow", "protocol": "Tcp", "source_address_prefix": "10.9.9.2/32", "source_port_range": "*", "destination_address_prefix": "*", "destination_port_range": "1433", "description": "LEAK_DESC_NEW"}, {"name": "allow-web", "priority": 200, "direction": "Inbound", "access": "Allow", "protocol": "Tcp", "source_address_prefix": "*", "source_port_range": "*", "destination_address_prefix": "*", "destination_port_range": "443", "description": "web"}]}""";
        const string marks = """{"security_rule": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_network_security_group", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("10.9.9");
        block.Should().NotContain("allow-db");
        block.Should().Contain("#### Security Rules");
        block.Should().Contain("| Change | Name | Priority |");
        var rows = block.Split('\n').Where(line => line.StartsWith("| ", StringComparison.Ordinal) && line.Contains("(sensitive)", StringComparison.Ordinal)).ToList();
        rows.Should().ContainSingle(line => line.StartsWith("| ➕ |", StringComparison.Ordinal), "the changed rule shows its new version");
        rows.Should().ContainSingle(line => line.StartsWith("| ❌ |", StringComparison.Ordinal), "the changed rule shows its old version");
        rows.Should().HaveCount(2, "the unchanged rule matches by its raw name and stays hidden");
    }

    /// <summary>
    /// Verifies that a route-table route with sensitive values keeps its row in the parent's routes table and shows the
    /// values as <c>(sensitive)</c>.
    /// </summary>
    [Test]
    public void Render_RouteTableInlineRouteSensitive_KeepsRoutesTableAndMasksValues()
    {
        const string after = """{"name": "rt", "location": "westeurope", "resource_group_name": "rg", "route": [{"name": "LEAK_ROUTE", "address_prefix": "10.77.0.0/16", "next_hop_type": "VirtualAppliance", "next_hop_in_ip_address": "10.77.1.4"}]}""";
        const string marks = """{"route": [{"name": true, "address_prefix": true, "next_hop_in_ip_address": true}]}""";

        var block = ResourceBlock(Render(Plan("azurerm_route_table", AzureRm, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("10.77");
        block.Should().Contain("VirtualAppliance", "unmarked route values stay visible");
        block.Should().Contain("(sensitive)");
        block.Should().NotContain("| route[0].", "the route stays in the routes table, not in the attribute table");
    }

    /// <summary>
    /// Verifies that a sensitive subnet still merges into its virtual network's subnet table (separate parent-child
    /// merging) and shows its values as <c>(sensitive)</c> (code review round 3, major 3).
    /// </summary>
    [Test]
    public void Render_SeparateChildSensitive_MergesIntoParentAndMasksValues()
    {
        var markdown = Render(TwoResourcePlan(
            """{"address": "azurerm_virtual_network.vnet", "mode": "managed", "type": "azurerm_virtual_network", "name": "vnet", "provider_name": "registry.terraform.io/hashicorp/azurerm", "change": {"actions": ["create"], "before": null, "after": {"name": "vnet-hub", "location": "westeurope", "resource_group_name": "rg", "address_space": ["10.0.0.0/16"]}, "after_unknown": {"id": true}, "before_sensitive": false, "after_sensitive": {}}}""",
            """{"address": "azurerm_subnet.app", "mode": "managed", "type": "azurerm_subnet", "name": "app", "provider_name": "registry.terraform.io/hashicorp/azurerm", "change": {"actions": ["create"], "before": null, "after": {"name": "LEAK_SUBNET", "resource_group_name": "rg", "virtual_network_name": "vnet-hub", "address_prefixes": ["10.0.42.0/24"]}, "after_unknown": {"id": true}, "before_sensitive": false, "after_sensitive": {"name": true, "address_prefixes": true}}}"""));

        markdown.Should().NotContain("LEAK");
        markdown.Should().NotContain("10.0.42");
        markdown.Should().NotContain("<b><code>app</code></b>", "the subnet merges into its virtual network");
        var vnet = ResourceBlock(markdown, "vnet");
        vnet.Should().Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a role assignment with a sensitive principal and description keeps its role assignment view and
    /// shows the values as <c>(sensitive)</c>.
    /// </summary>
    [Test]
    public void Render_RoleAssignmentPrincipalSensitive_KeepsViewAndMasksValues()
    {
        const string after = """{"scope": "/subscriptions/12345678-1234-1234-1234-123456789012", "role_definition_name": "Reader", "principal_id": "99999999-8888-7777-6666-555555555555", "principal_type": "User", "description": "LEAK_DESCRIPTION"}""";
        const string marks = """{"principal_id": true, "description": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_role_assignment", AzureRm, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("99999999-8888");
        SummaryLine(block).Should().Contain("Reader", "the role assignment summary stays");
        SummaryLine(block).Should().Contain("(sensitive)", "the principal is masked in place");
    }

    /// <summary>
    /// Verifies that a firewall network rule collection with a sensitive rule list keeps its rules table and its rule
    /// summary, and shows the rule values as <c>(sensitive)</c>.
    /// </summary>
    [Test]
    public void Render_FirewallNetworkRuleCollectionSensitive_KeepsRulesTableAndSummary()
    {
        const string before = """{"name": "net-rules", "azure_firewall_name": "fw", "resource_group_name": "rg", "priority": 100, "action": "Allow", "rule": [{"name": "LEAK_RULE_A", "protocols": ["TCP"], "source_addresses": ["10.1.0.0/16"], "destination_addresses": ["10.2.0.0/16"], "destination_ports": ["443"], "source_ip_groups": [], "destination_ip_groups": [], "destination_fqdns": [], "description": ""}]}""";
        const string after = """{"name": "net-rules", "azure_firewall_name": "fw", "resource_group_name": "rg", "priority": 100, "action": "Allow", "rule": [{"name": "LEAK_RULE_A", "protocols": ["TCP"], "source_addresses": ["10.1.0.0/16"], "destination_addresses": ["10.3.0.0/16"], "destination_ports": ["443"], "source_ip_groups": [], "destination_ip_groups": [], "destination_fqdns": [], "description": ""}]}""";
        const string marks = """{"rule": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_firewall_network_rule_collection", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("10.2.0.0");
        block.Should().NotContain("10.3.0.0");
        block.Should().Contain("| Change | Rule Name |", "the rules table stays");
        block.Should().Contain("(sensitive)");
        SummaryLine(block).Should().NotContain("rule[0]", "the provider summary replaces the generic attribute-path summary");
    }

    /// <summary>
    /// Verifies that an Azure DevOps build definition with sensitive header values keeps its header and repository
    /// tables and shows the values as <c>(sensitive)</c>.
    /// </summary>
    [Test]
    public void Render_BuildDefinitionHeaderSensitive_KeepsHeaderAndMasksValues()
    {
        const string after = """{"name": "LEAK_PIPELINE", "path": "\\", "project_id": "p", "agent_pool_name": "Azure Pipelines", "ci_trigger": [], "repository": [{"repo_id": "LEAK_REPO", "repo_type": "TfsGit", "yml_path": "a.yml", "branch_name": "main"}], "variable": [{"name": "ENV", "value": "prod-visible", "secret_value": "", "is_secret": false, "allow_override": true}]}""";
        const string marks = """{"name": true, "repository": true}""";

        var block = ResourceBlock(Render(Plan("azuredevops_build_definition", "registry.terraform.io/microsoft/azuredevops", ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain("**Build Definition:** <code>(sensitive)</code>");
        block.Should().Contain("**Agent Pool:** <code>Azure Pipelines</code>");
        block.Should().Contain("#### Repository");
        block.Should().Contain("prod-visible", "the variables table stays");
    }

    /// <summary>
    /// Verifies that an Azure DevOps variable group with a sensitive description and key vault keeps its header and key
    /// vault table and shows the values as <c>(sensitive)</c>.
    /// </summary>
    [Test]
    public void Render_VariableGroupHeaderSensitive_KeepsHeaderAndMasksValues()
    {
        const string after = """{"name": "vg", "project_id": "p", "description": "LEAK_DESCRIPTION", "allow_access": false, "key_vault": [{"name": "LEAK_VAULT", "service_endpoint_id": "se", "search_depth": 20}], "variable": [{"name": "alpha", "value": "plain-alpha", "secret_value": "", "is_secret": false, "content_type": "", "enabled": false, "expires": ""}]}""";
        const string marks = """{"description": true, "key_vault": true}""";

        var block = ResourceBlock(Render(Plan("azuredevops_variable_group", "registry.terraform.io/microsoft/azuredevops", ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain("(sensitive)");
        block.Should().Contain("Key Vault");
        block.Should().Contain("plain-alpha", "the variables table stays");
    }

    /// <summary>
    /// Verifies that AzApi tags marked sensitive stay in the custom tags block with masked values.
    /// </summary>
    [Test]
    public void Render_AzApiTagsSensitive_KeepsCustomTagsAndMasksValues()
    {
        const string after = """{"type": "Microsoft.Automation/automationAccounts@2021-06-22", "name": "acct", "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg", "location": "westeurope", "tags": {"owner": "LEAK_OWNER"}, "body": {"properties": {"x": "visible-body"}}}""";
        const string marks = """{"tags": true}""";

        var block = ResourceBlock(Render(Plan("azapi_resource", AzApi, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain("(sensitive)");
        block.Should().NotContain("| tags.owner", "tags stay in the custom tags block");
    }

    /// <summary>
    /// Verifies that <c>--show-sensitive</c> still shows values in a provider table.
    /// </summary>
    [Test]
    public void Render_ShowSensitive_ShowsProviderTableValues()
    {
        const string after = """{"name": "rt", "location": "westeurope", "resource_group_name": "rg", "route": [{"name": "shown-route", "address_prefix": "10.77.0.0/16", "next_hop_type": "VirtualAppliance", "next_hop_in_ip_address": "10.77.1.4"}]}""";
        const string marks = """{"route": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_route_table", AzureRm, ["create"], null, after, "false", marks), "--show-sensitive"), "ex");

        block.Should().Contain("shown-route");
    }

    /// <summary>
    /// Verifies that a sensitive uncolumned array attribute of a merged child (a subnet's <c>service_endpoints</c>, written
    /// as compact JSON into its extras cell) shows <c>(sensitive)</c> and no JSON-escaped internal token (code review
    /// round 4, blocker).
    /// </summary>
    [Test]
    public void Render_SeparateChildUncolumnedArraySensitive_ResolvesTokens()
    {
        var markdown = Render(TwoResourcePlan(
            """{"address": "azurerm_virtual_network.vnet", "mode": "managed", "type": "azurerm_virtual_network", "name": "vnet", "provider_name": "registry.terraform.io/hashicorp/azurerm", "change": {"actions": ["create"], "before": null, "after": {"name": "vnet-hub", "location": "westeurope", "resource_group_name": "rg", "address_space": ["10.0.0.0/16"]}, "after_unknown": {"id": true}, "before_sensitive": false, "after_sensitive": {}}}""",
            """{"address": "azurerm_subnet.app", "mode": "managed", "type": "azurerm_subnet", "name": "app", "provider_name": "registry.terraform.io/hashicorp/azurerm", "change": {"actions": ["create"], "before": null, "after": {"name": "snet-app", "resource_group_name": "rg", "virtual_network_name": "vnet-hub", "address_prefixes": ["10.0.42.0/24"], "service_endpoints": ["LEAK_ENDPOINT"]}, "after_unknown": {"id": true}, "before_sensitive": false, "after_sensitive": {"service_endpoints": true}}}"""));

        markdown.Should().NotContain("LEAK");
        markdown.Should().NotContainAny(SensitiveValueInvariantTests.TokenMarkers);
        var vnet = ResourceBlock(markdown, "vnet");
        vnet.Should().Contain("service_endpoints");
        vnet.Should().Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a changed sensitive AzApi tag on update moves the tags to the two-sided attribute table, like a changed
    /// non-sensitive tag, instead of hiding the change in the single-sided tags block (code review round 4, major).
    /// </summary>
    [Test]
    public void Render_AzApiChangedSensitiveTag_MovesTagsToAttributeTable()
    {
        const string before = """{"type": "Microsoft.Automation/automationAccounts@2021-06-22", "name": "acct", "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg", "location": "westeurope", "tags": {"owner": "LEAK_OWNER_OLD"}, "body": {"properties": {"x": "visible-body"}}}""";
        const string after = """{"type": "Microsoft.Automation/automationAccounts@2021-06-22", "name": "acct", "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg", "location": "westeurope", "tags": {"owner": "LEAK_OWNER_NEW"}, "body": {"properties": {"x": "visible-body"}}}""";
        const string marks = """{"tags": true}""";

        var block = ResourceBlock(Render(Plan("azapi_resource", AzApi, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain("| tags.owner", "the changed sensitive tag moves to the attribute table");
    }

    /// <summary>
    /// Verifies that a changed sensitive build definition header attribute on update moves to the two-sided attribute
    /// table instead of the single-sided header (code review round 4, major).
    /// </summary>
    [Test]
    public void Render_BuildDefinitionChangedSensitiveHeader_MovesToAttributeTable()
    {
        const string before = """{"name": "pipeline", "path": "\\", "project_id": "p", "agent_pool_name": "LEAK_POOL_OLD", "ci_trigger": [], "repository": [], "variable": []}""";
        const string after = """{"name": "pipeline", "path": "\\", "project_id": "p", "agent_pool_name": "LEAK_POOL_NEW", "ci_trigger": [], "repository": [], "variable": []}""";
        const string marks = """{"agent_pool_name": true}""";

        var block = ResourceBlock(Render(Plan("azuredevops_build_definition", AzureDevOps, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain("| agent_pool_name", "the changed sensitive header moves to the attribute table");
    }

    /// <summary>
    /// Verifies that a changed sensitive variable group description on update moves to the two-sided attribute table
    /// instead of the single-sided header (code review round 4, major).
    /// </summary>
    [Test]
    public void Render_VariableGroupChangedSensitiveHeader_MovesToAttributeTable()
    {
        const string before = """{"name": "vg", "project_id": "p", "description": "LEAK_DESC_OLD", "allow_access": false, "variable": []}""";
        const string after = """{"name": "vg", "project_id": "p", "description": "LEAK_DESC_NEW", "allow_access": false, "variable": []}""";
        const string marks = """{"description": true}""";

        var block = ResourceBlock(Render(Plan("azuredevops_variable_group", AzureDevOps, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain("| description", "the changed sensitive header moves to the attribute table");
    }

    /// <summary>
    /// Verifies that sensitive booleans and numbers in build definition block tables (CI trigger, pull request trigger and
    /// its <c>forks.enabled</c>, schedule, repository, job) show <c>(sensitive)</c>, not <c>-</c>, which reads as "no value"
    /// (Maintainer decision 5).
    /// </summary>
    [Test]
    public void Render_BuildDefinitionSensitiveTypedBlockValues_ShowSensitive()
    {
        const string after = """
            {"name": "pipeline", "path": "\\", "project_id": "p", "agent_pool_name": "Azure Pipelines",
             "ci_trigger": [{"use_yaml": true, "override": []}],
             "pull_request_trigger": [{"use_yaml": false, "override": [], "forks": {"enabled": true, "share_secrets": false}, "comment_required": "All"}],
             "schedules": [{"branch_filter": [], "days_to_build": ["Mon"], "schedule_only_with_changes": true, "start_hours": 7, "start_minutes": 30, "time_zone": "(UTC) UTC"}],
             "repository": [{"repo_id": "repo", "repo_type": "TfsGit", "yml_path": "a.yml", "branch_name": "main", "report_build_status": true}],
             "jobs": [{"name": "build", "condition": "succeeded()", "timeout_in_minutes": 60}],
             "variable": []}
            """;
        const string marks = """
            {"ci_trigger": [{"use_yaml": true}], "pull_request_trigger": [{"use_yaml": true, "forks": {"enabled": true}}],
             "schedules": [{"schedule_only_with_changes": true, "start_hours": true}],
             "repository": [{"report_build_status": true}], "jobs": [{"timeout_in_minutes": true}]}
            """;

        var block = ResourceBlock(Render(Plan("azuredevops_build_definition", AzureDevOps, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("07:30");
        block.Should().NotContain("`60`");
        block.Should().NotContain("✅", "every boolean in the block tables is sensitive");
        block.Should().NotContain("❌", "every boolean in the block tables is sensitive");
        var rows = block.Split('\n').Where(line => line.StartsWith("| ", StringComparison.Ordinal)).ToList();
        rows.Should().Contain(row => row.StartsWith("| `(sensitive)` | - |", StringComparison.Ordinal), "the CI trigger's use_yaml is masked in place");
        rows.Should().Contain(row => row.StartsWith("| `(sensitive)` | - | `(sensitive)` |", StringComparison.Ordinal), "the pull request trigger's use_yaml and forks.enabled are masked in place");
        rows.Should().Contain(row => row.Contains("| `Mon` | `(sensitive)` | `(sensitive)` |", StringComparison.Ordinal), "schedule flag and start time are masked in place");
        rows.Should().Contain(row => row.Contains("| `(sensitive)` |", StringComparison.Ordinal) && row.Contains("a.yml", StringComparison.Ordinal), "the repository's report_build_status is masked in place");
        rows.Should().Contain(row => row.Contains("succeeded()", StringComparison.Ordinal) && row.Contains("(sensitive)", StringComparison.Ordinal), "the job timeout is masked in place");
    }

    /// <summary>
    /// Builds a plan with two resource changes.
    /// </summary>
    private static string TwoResourcePlan(string first, string second)
        => $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [{{first}}, {{second}}]
        }
        """;
}
