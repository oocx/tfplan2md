using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the output size budget (R8): the comprehensive demo stays within 450 KB and a 1,000-resource plan within
/// 7,500,000 bytes. PR Artifacts displayed 5 MB; a larger report was not tried.
/// Related feature: docs/features/171-html-output/specification.md (R8).
/// </summary>
public class HtmlOutputSizeTests
{
    /// <summary>The demo budget in bytes.</summary>
    private const int DemoBudget = 450_000;

    /// <summary>The budget for a plan with 1,000 resources in bytes.</summary>
    private const int LargePlanBudget = 7_500_000;

    [Test]
    public void ComprehensiveDemo_StaysWithin450KB()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(DemoPaths.DemoPlanPath));
        var sarif = Path.Combine(DemoPaths.RepositoryRoot, "examples", "static-analysis", "*.sarif");

        var html = HtmlTestSupport.Render(plan, DemoPaths.DemoPrincipalsPath, "--code-analysis-results", sarif).Html;

        Encoding.UTF8.GetByteCount(html).Should().BeLessThanOrEqualTo(DemoBudget);
    }

    [Test]
    public void ThousandResourcePlan_StaysWithinItsBudget()
    {
        var plan = new TerraformPlanParser().Parse(LargePlan(1_000));

        var (model, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        model.ModuleChanges.Sum(module => module.Changes.Count).Should().BeGreaterThanOrEqualTo(1_000, because: "every generated resource changes");
        Encoding.UTF8.GetByteCount(html).Should().BeLessThanOrEqualTo(LargePlanBudget);
    }

    /// <summary>
    /// Builds a plan with <paramref name="count"/> changed resources in ten modules: storage accounts created with tags,
    /// virtual machines updated in place (with a changed multiline script), network security groups with rule blocks replaced, role assignments created and
    /// key vaults destroyed.
    /// </summary>
    /// <param name="count">The number of resources.</param>
    /// <returns>The plan JSON.</returns>
    internal static string LargePlan(int count)
    {
        var changes = new JsonArray();
        for (var index = 0; index < count; index++)
        {
            var module = "module.m" + (index % 10).ToString(CultureInfo.InvariantCulture);
            var name = "r" + index.ToString(CultureInfo.InvariantCulture);
            changes.Add((index % 20) switch
            {
                < 8 => Change(module, "azurerm_storage_account", name, ["create"], null, StorageAccount(name, "Hot")),
                < 14 => Change(module, "azurerm_linux_virtual_machine", name, ["update"], VirtualMachine(name, "Standard_B2s"), VirtualMachine(name, "Standard_D4s_v5")),
                < 17 => Change(module, "azurerm_network_security_group", name, ["delete", "create"], SecurityGroup(name, 80), SecurityGroup(name, 443)),
                < 19 => Change(module, "azurerm_role_assignment", name, ["create"], null, RoleAssignment(index)),
                _ => Change(module, "azurerm_key_vault", name, ["delete"], KeyVault(name), null),
            });
        }

        return new JsonObject
        {
            ["format_version"] = "1.2",
            ["terraform_version"] = "1.14.0",
            ["resource_changes"] = changes,
        }.ToJsonString();
    }

    private static JsonObject Change(string module, string type, string name, string[] actions, JsonObject? before, JsonObject? after)
    {
        var actionArray = new JsonArray();
        foreach (var action in actions)
        {
            actionArray.Add(action);
        }

        return new JsonObject
        {
            ["address"] = $"{module}.{type}.{name}",
            ["module_address"] = module,
            ["mode"] = "managed",
            ["type"] = type,
            ["name"] = name,
            ["provider_name"] = "registry.terraform.io/hashicorp/azurerm",
            ["change"] = new JsonObject
            {
                ["actions"] = actionArray,
                ["before"] = before,
                ["after"] = after,
                ["after_unknown"] = after is null ? null : new JsonObject { ["id"] = true },
                ["before_sensitive"] = Sensitivity(before),
                ["after_sensitive"] = Sensitivity(after),
            },
        };
    }

    private static JsonNode Sensitivity(JsonObject? state) => state is null ? JsonValue.Create(false) : new JsonObject();

    private static JsonObject Tags(string name) => new()
    {
        ["environment"] = "production",
        ["owner"] = "platform-team",
        ["cost_center"] = "cc-" + name,
    };

    private static JsonObject StorageAccount(string name, string tier) => new()
    {
        ["name"] = "st" + name + "prod",
        ["resource_group_name"] = "rg-" + name,
        ["location"] = "westeurope",
        ["account_tier"] = "Standard",
        ["account_replication_type"] = "GRS",
        ["access_tier"] = tier,
        ["min_tls_version"] = "TLS1_2",
        ["https_traffic_only_enabled"] = true,
        ["public_network_access_enabled"] = false,
        ["tags"] = Tags(name),
    };

    private static JsonObject VirtualMachine(string name, string size) => new()
    {
        ["id"] = $"/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg-{name}/providers/Microsoft.Compute/virtualMachines/vm-{name}",
        ["name"] = "vm-" + name,
        ["resource_group_name"] = "rg-" + name,
        ["location"] = "westeurope",
        ["size"] = size,
        ["admin_username"] = "azureuser",
        ["computer_name"] = "vm-" + name,
        ["disable_password_authentication"] = true,
        ["custom_script"] = CustomScript(name, size),
        ["tags"] = Tags(name),
    };

    /// <summary>
    /// Builds a 40-line script with two lines that name the size, so an update changes a multiline large value: the
    /// line diff, the word highlight and the hover preview all count towards the budget.
    /// </summary>
    private static string CustomScript(string name, string size)
        => string.Join('\n', Enumerable.Range(0, 40).Select(line => line % 20 == 5
            ? $"echo 'configure {name} for size {size} with extended diagnostics, monitoring and log forwarding'"
            : $"echo 'step {line.ToString(CultureInfo.InvariantCulture)} of the provisioning script for {name}: install packages and apply settings'"));

    private static JsonObject SecurityGroup(string name, int port)
    {
        var rules = new JsonArray();
        for (var rule = 0; rule < 4; rule++)
        {
            rules.Add(new JsonObject
            {
                ["name"] = "rule-" + rule.ToString(CultureInfo.InvariantCulture),
                ["priority"] = 100 + rule,
                ["direction"] = "Inbound",
                ["access"] = "Allow",
                ["protocol"] = "Tcp",
                ["source_port_range"] = "*",
                ["destination_port_range"] = (port + rule).ToString(CultureInfo.InvariantCulture),
                ["source_address_prefix"] = "10.0.0.0/16",
                ["destination_address_prefix"] = "*",
            });
        }

        return new JsonObject
        {
            ["name"] = "nsg-" + name,
            ["resource_group_name"] = "rg-" + name,
            ["location"] = "westeurope",
            ["security_rule"] = rules,
        };
    }

    private static JsonObject RoleAssignment(int index) => new()
    {
        ["scope"] = "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg-r" + index.ToString(CultureInfo.InvariantCulture),
        ["role_definition_name"] = "Reader",
        ["principal_id"] = "00000000-0000-0000-0000-" + index.ToString("D12", CultureInfo.InvariantCulture),
        ["principal_type"] = "User",
    };

    private static JsonObject KeyVault(string name) => new()
    {
        ["name"] = "kv-" + name,
        ["resource_group_name"] = "rg-" + name,
        ["location"] = "westeurope",
        ["sku_name"] = "standard",
        ["soft_delete_retention_days"] = 90,
        ["tags"] = Tags(name),
    };
}
