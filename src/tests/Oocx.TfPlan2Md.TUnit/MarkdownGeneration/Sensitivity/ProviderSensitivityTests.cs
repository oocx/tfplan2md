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
    /// Verifies that sensitive AzApi metadata (type, name, parent_id, location) is not printed raw.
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
    /// Verifies that NSG security rules with a sensitive attribute are not printed raw in the security rules table, and
    /// that the change stays visible as a masked attribute row.
    /// </summary>
    [Test]
    public void Render_NsgSecurityRuleSensitive_DoesNotRenderRuleValues()
    {
        const string before = """{"name": "nsg", "location": "westeurope", "resource_group_name": "rg", "security_rule": [{"name": "allow-db", "priority": 100, "direction": "Inbound", "access": "Allow", "protocol": "Tcp", "source_address_prefix": "10.9.9.1/32", "source_port_range": "*", "destination_address_prefix": "*", "destination_port_range": "1433", "description": "LEAK_DESC_OLD"}]}""";
        const string after = """{"name": "nsg", "location": "westeurope", "resource_group_name": "rg", "security_rule": [{"name": "allow-db", "priority": 100, "direction": "Inbound", "access": "Allow", "protocol": "Tcp", "source_address_prefix": "10.9.9.2/32", "source_port_range": "*", "destination_address_prefix": "*", "destination_port_range": "1433", "description": "LEAK_DESC_NEW"}]}""";
        const string marks = """{"security_rule": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_network_security_group", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("10.9.9");
        block.Should().Contain("security_rule");
        block.Should().Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a route-table route with a sensitive next hop is not printed in the parent's routes table.
    /// </summary>
    [Test]
    public void Render_RouteTableInlineRouteSensitive_DoesNotRenderRouteValues()
    {
        const string after = """{"name": "rt", "location": "westeurope", "resource_group_name": "rg", "route": [{"name": "LEAK_ROUTE", "address_prefix": "10.77.0.0/16", "next_hop_type": "VirtualAppliance", "next_hop_in_ip_address": "10.77.1.4"}]}""";
        const string marks = """{"route": [{"name": true, "address_prefix": true, "next_hop_in_ip_address": true}]}""";

        var block = ResourceBlock(Render(Plan("azurerm_route_table", AzureRm, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("10.77");
    }

    /// <summary>
    /// Verifies that a role assignment with a sensitive principal and description does not print them.
    /// </summary>
    [Test]
    public void Render_RoleAssignmentPrincipalSensitive_DoesNotRenderValues()
    {
        const string after = """{"scope": "/subscriptions/12345678-1234-1234-1234-123456789012", "role_definition_name": "Reader", "principal_id": "99999999-8888-7777-6666-555555555555", "principal_type": "User", "description": "LEAK_DESCRIPTION"}""";
        const string marks = """{"principal_id": true, "description": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_role_assignment", AzureRm, ["create"], null, after, "false", marks)), "ex");

        block.Should().NotContain("LEAK");
        block.Should().NotContain("99999999-8888");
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
}
