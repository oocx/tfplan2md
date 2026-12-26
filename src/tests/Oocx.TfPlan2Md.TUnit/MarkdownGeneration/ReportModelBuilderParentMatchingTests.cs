using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Children in the right one of several parents with the same name. A name is unique only within a resource group, and
/// that only within a subscription.
/// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
/// </summary>
public class ReportModelBuilderParentMatchingTests
{
    private const string Network = "azurerm_virtual_network";
    private const string Subnet = "azurerm_subnet";

    [Test]
    [Arguments("azurerm_virtual_network", "azurerm_subnet", "virtual_network_name")]
    [Arguments("azurerm_route_table", "azurerm_route", "route_table_name")]
    [Arguments("azurerm_network_security_group", "azurerm_network_security_rule", "network_security_group_name")]
    [Arguments("azurerm_dns_zone", "azurerm_dns_a_record", "zone_name")]
    [Arguments("azurerm_private_dns_zone", "azurerm_private_dns_cname_record", "zone_name")]
    public void EqualNames_InDifferentResourceGroups_KeepTheirOwnChildren(string parentType, string childType, string reference)
    {
        var parents = Parents(
            Create($"{parentType}.blue", Parent("rg-blue")),
            Create($"{parentType}.green", Parent("rg-green")),
            Create($"{childType}.green", Child("RG-Green", reference)),
            Create($"{childType}.blue", Child("rg-blue", reference)));

        parents.Should().Equal($"{childType}.green in {parentType}.green", $"{childType}.blue in {parentType}.blue");
    }

    [Test]
    public void ChildOfAnotherResourceGroup_KeepsItsOwnCard()
        => Parents(Create(Network + ".blue", Parent("rg-blue")), Create(Subnet + ".a", Child("rg-other"))).Should().Equal("azurerm_subnet.a alone");

    /// <summary>
    /// The only network with the name is most likely the right one, as before.
    /// </summary>
    [Test]
    public void UnknownResourceGroup_OfTheOnlyNetworkWithTheName_IsMerged()
        => Parents(Create(Network + ".blue", Parent("rg-blue")), Create(Subnet + ".a", """{"name": "c", "virtual_network_name": "same"}""", """{"resource_group_name": true}"""))
            .Should().Equal("azurerm_subnet.a in azurerm_virtual_network.blue");

    [Test]
    public void NoProofForOneOfTwoNetworks_LeavesTheSubnetAlone()
        => Parents(
                Create(Network + ".blue", Parent("rg-blue")),
                Create(Network + ".green", Parent("rg-green")),
                Create(Subnet + ".a", """{"name": "c", "virtual_network_name": "same"}""", """{"resource_group_name": true}"""))
            .Should().Equal("azurerm_subnet.a alone");

    [Test]
    public void Reference_DecidesBetweenEqualNetworks()
    {
        JsonObject[] changes =
        [
            Create(Network + ".dev", Parent("rg")),
            Create(Network + ".prod", Parent("rg")),
            Create(Subnet + ".a", Child("rg")),
        ];

        Parents(changes, (Subnet + ".a", "virtual_network_name", Network + ".prod.name")).Should().Equal("azurerm_subnet.a in azurerm_virtual_network.prod");
        Parents(changes.Select(change => (JsonObject)change.DeepClone()).ToArray()).Should().Equal("azurerm_subnet.a alone");
    }

    [Test]
    public void Module_DecidesBetweenEqualNetworks()
        => Parents(
                Create("module.dev.azurerm_virtual_network.this", Parent("rg")),
                Create("module.prod.azurerm_virtual_network.this", Parent("rg")),
                Create("module.prod.azurerm_subnet.this", Child("rg")))
            .Should().Equal("module.prod.azurerm_subnet.this in module.prod.azurerm_virtual_network.this");

    [Test]
    public void Ids_DecideBetweenSubscriptions()
        => Parents(
                Update(Network + ".dev", Parent("rg", Id("1"))),
                Update(Network + ".prod", Parent("rg", Id("2"))),
                Update(Subnet + ".prod", Child("rg", id: Id("2").ToUpperInvariant() + "/subnets/c")),
                Update(Subnet + ".other", Child("rg", id: Id("3") + "/subnets/c")))
            .Should().Equal("azurerm_subnet.prod in azurerm_virtual_network.prod", "azurerm_subnet.other alone");

    /// <summary>
    /// A network that moves to another address without a <c>moved</c> block is destroyed and created with the same name.
    /// </summary>
    [Test]
    public void DestroyedAndCreatedNetwork_KeepTheirOwnSubnets()
        => Parents(
                Create(Network + ".current", Parent("rg")),
                Delete(Network + ".old", Parent("rg")),
                Delete(Subnet + ".old", Child("rg")),
                Create(Subnet + ".current", Child("rg")))
            .Should().Equal("azurerm_subnet.old in azurerm_virtual_network.old", "azurerm_subnet.current in azurerm_virtual_network.current");

    /// <summary>
    /// The place of a card must not say whether a sensitive resource group equals another one.
    /// </summary>
    [Test]
    [Arguments("rg-blue")]
    [Arguments("rg-green")]
    [Arguments("rg-other")]
    public void SensitiveResourceGroup_DoesNotDecide(string group)
    {
        const string marks = """{"resource_group_name": true}""";
        var subnet = InsightPlans.Change(Subnet + ".a", "create", null, Child(group), afterSensitive: marks);

        Parents(Create(Network + ".blue", Parent("rg-blue")), (JsonObject)subnet.DeepClone()).Should().Equal("azurerm_subnet.a in azurerm_virtual_network.blue");
        Parents(Create(Network + ".blue", Parent("rg-blue")), Create(Network + ".green", Parent("rg-green")), subnet).Should().Equal("azurerm_subnet.a alone");
    }

    /// <summary>
    /// The place of a card must not say whether a sensitive name equals another one. Only a reference or an ID does.
    /// </summary>
    /// <param name="name">The sensitive name.</param>
    [Test]
    [Arguments("same")]
    [Arguments("other")]
    public void SensitiveName_DoesNotDecide(string name)
    {
        const string marks = """{"name": true}""";
        var hidden = InsightPlans.Change(Network + ".hidden", "create", null, Parent("rg").Replace("same", name, StringComparison.Ordinal), afterSensitive: marks);
        var subnet = Create(Subnet + ".a", Child("rg"));

        Parents((JsonObject)hidden.DeepClone(), (JsonObject)subnet.DeepClone()).Should().Equal("azurerm_subnet.a alone");
        Parents(Create(Network + ".blue", Parent("rg")), (JsonObject)hidden.DeepClone(), (JsonObject)subnet.DeepClone()).Should().Equal("azurerm_subnet.a alone");
        Parents(Create(Network + ".blue", Parent("rg-blue")), (JsonObject)hidden.DeepClone(), Create(Subnet + ".a", Child("rg-blue"))).Should().Equal("azurerm_subnet.a in azurerm_virtual_network.blue");
    }

    /// <summary>
    /// The same for the name that the subnet refers to.
    /// </summary>
    /// <param name="name">The sensitive name.</param>
    [Test]
    [Arguments("same")]
    [Arguments("other")]
    public void SensitiveNameOfTheNetworkOfASubnet_DoesNotDecide(string name)
    {
        var subnet = InsightPlans.Change(Subnet + ".a", "create", null, Child("rg").Replace("same", name, StringComparison.Ordinal), afterSensitive: """{"virtual_network_name": true}""");

        Parents(Create(Network + ".blue", Parent("rg")), subnet).Should().Equal("azurerm_subnet.a alone");
    }

    /// <summary>
    /// The configuration proves the network, whatever the sensitive name is.
    /// </summary>
    /// <param name="name">The sensitive name.</param>
    [Test]
    [Arguments("same")]
    [Arguments("other")]
    public void SensitiveNames_WithAReference_AreMerged(string name)
    {
        JsonObject[] changes =
        [
            InsightPlans.Change(Network + ".blue", "create", null, Parent("rg").Replace("same", name, StringComparison.Ordinal), afterSensitive: """{"name": true}"""),
            Create(Network + ".green", Parent("rg")),
            InsightPlans.Change(Subnet + ".a", "create", null, Child("rg"), afterSensitive: """{"virtual_network_name": true}"""),
        ];

        Parents(changes, (Subnet + ".a", "virtual_network_name", Network + ".blue.name")).Should().Equal("azurerm_subnet.a in azurerm_virtual_network.blue");
    }

    [Test]
    public void UnexpectedValues_NeverEndTheRun()
        => Parents(
                Create(Network + ".blue", """{"name": "same", "resource_group_name": 5, "id": []}"""),
                Create(Network + ".green", """{"name": "same", "resource_group_name": null, "id": "/"}"""),
                Create(Subnet + ".a", """{"virtual_network_name": "same", "resource_group_name": {}, "id": "x"}"""))
            .Should().Equal("azurerm_subnet.a alone");

    private static string Parent(string group, string id = "") => $$"""{"id": "{{id}}", "name": "same", "resource_group_name": "{{group}}"}""";

    private static string Child(string group, string reference = "virtual_network_name", string id = "")
        => $$"""{"id": "{{id}}", "name": "c", "resource_group_name": "{{group}}", "{{reference}}": "same"}""";

    private static string Id(string subscription) => $"/subscriptions/{subscription}/resourceGroups/rg/providers/Microsoft.Network/virtualNetworks/same";

    private static JsonObject Create(string address, string state, string unknown = "{}") => InsightPlans.Change(address, "create", null, state, unknown);

    private static JsonObject Delete(string address, string state) => InsightPlans.Change(address, "delete", state, null);

    private static JsonObject Update(string address, string state) => InsightPlans.Change(address, "update", state, state.Replace("\"name\"", "\"tags\": {\"a\": \"b\"}, \"name\"", StringComparison.Ordinal));

    private static List<string> Parents(params JsonObject[] changes) => Parents(changes, []);

    /// <summary>Says for each child, in the order of the plan, which card has it.</summary>
    private static List<string> Parents(JsonObject[] changes, params (string Address, string Attribute, string Reference)[] references)
    {
        var order = changes.Select(change => (string)change["address"]!).ToList();
        var model = HtmlTestSupport.Render(InsightPlans.Parse(changes, references), mappingPath: null).Model;
        return model.Changes.SelectMany(card => Lines(card)).OrderBy(line => order.IndexOf(line.Split(' ')[0])).ToList();
    }

    private static IEnumerable<string> Lines(ResourceChangeModel card)
        => card.Type is "azurerm_subnet"
            ? [card.Address + " alone"]
            : card.MergedChildResources.Select(child => $"{child.Address} in {card.Address}");
}
