using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting.Networks;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Reporting.Networks;

/// <summary>
/// Tests which name an address gets.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§1, §4, §8).
/// </summary>
public class NetworkNamesTests
{
    private const string Shop = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg/providers/Microsoft.Network/virtualNetworks/vnet-shop";
    private const string Hub = "/subscriptions/22222222-2222-4222-8222-222222222222/resourceGroups/rg/providers/Microsoft.Network/virtualNetworks/vnet-hub";

    /// <summary>
    /// The smallest network counts, an address is always written in one of several forms, and some never get a name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="expected">The text next to it, or <c>null</c>.</param>
    [Test]
    [Arguments("10.0.1.0/24", "web")]
    [Arguments("10.0.1.77/24", "web")]
    [Arguments("10.0.1.4", "vm")]
    [Arguments("10.0.1.4/32", "vm")]
    [Arguments("10.0.1.5", "in web")]
    [Arguments("10.0.1.0/25", "in web")]
    [Arguments("10.0.2.0/24", "in net")]
    [Arguments("10.0.0.0/8", null)]
    [Arguments("10.1.0.0/16", null)]
    [Arguments("0.0.0.0/0", null)]
    [Arguments("::/0", null)]
    [Arguments("*", null)]
    [Arguments("Internet", null)]
    [Arguments("10.0.1.4-10.0.1.9", null)]
    [Arguments("fd00:1::/64", "six")]
    [Arguments("fd00:1::5", "in six")]
    [Arguments("fd00:1::7", "host")]
    [Arguments("fd00:1:0:0:0:0:0:7/128", "host")]
    [Arguments("fd00:2::1", null)]
    public void Find_Address_ReturnsSmallestNetwork(string address, string? expected)
    {
        var names = FromFile("""
            { "range": "10.0.0.0/16", "name": "net" }, { "range": "10.0.1.0/24", "name": "web" }, { "range": "10.0.1.4", "name": "vm" },
            { "range": "fd00:1::/64", "name": "six" }, { "range": "FD00:1::7/128", "name": "host" }
            """);

        names.Find(address)?.Text.Should().Be(expected);
        (names.Find(address) is null).Should().Be(expected is null);
    }

    /// <summary>
    /// Several networks with the same range are all named, and equal names get the network around them.
    /// </summary>
    [Test]
    public void Find_SeveralNetworks_NamesAll()
    {
        FromFile("""{ "range": "10.0.0.0/24", "name": "a" }, { "range": "10.0.0.0/24", "name": "b" }""").Find("10.0.0.0/24")!.Text.Should().Be("a or b");
        FromFile("""{ "range": "10.0.0.0/24", "name": "a" }, { "range": "10.0.0.0/24", "name": "b" }, { "range": "10.0.0.0/24", "name": "c" }""")
            .Find("10.0.0.9")!.Text.Should().Be("in a or b and 1 other");
        FromFile("""{ "range": "10.0.0.0/24", "name": "a" }, { "range": "10.0.0.0/24", "name": "b" }, { "range": "10.0.0.0/24", "name": "c" }, { "range": "10.0.0.0/24", "name": "d" }""")
            .Find("10.0.0.9")!.Text.Should().Be("in a or b and 2 others");
        FromFile($$"""{ "range": "10.0.0.0/24", "resourceId": "{{Shop}}/subnets/default" }, { "range": "10.0.0.0/24", "resourceId": "{{Hub}}/subnets/default" }""")
            .Find("10.0.0.0/24")!.Text.Should().Be("vnet-shop/default or vnet-hub/default");
        FromFile($$"""{ "range": "10.0.0.0/24", "resourceId": "{{Shop}}/subnets/default" }, { "range": "10.0.1.0/24", "resourceId": "{{Hub}}/subnets/default", "name": "tools" }""")
            .Find("10.0.0.0/24")!.Text.Should().Be("default", "a name that a person chose is not the same name");
    }

    /// <summary>
    /// A name from the file stays with its resource in the plan; an ID of another resource adds a second name.
    /// </summary>
    [Test]
    public void Find_FileAndPlan_JoinedIfTheyMeanTheSame()
    {
        var web = Planned("10.0.0.0/24", "snet-web", NetworkChange.Changed) with { ResourceId = Shop + "/subnets/snet-web" };
        Text("""{ "range": "10.0.0.0/24", "name": "Web" }""", web).Should().Be("Web");
        Text($$"""{ "range": "10.0.0.0/24", "name": "Web", "resourceId": "{{Shop.ToUpperInvariant()}}/subnets/SNET-WEB" }""", web).Should().Be("Web");
        Text($$"""{ "range": "10.0.0.0/24", "name": "other", "resourceId": "{{Hub}}/subnets/other" }""", web).Should().Be("snet-web or other");
        Text($$"""{ "range": "10.0.0.0/24", "name": "Web", "resourceId": "{{Shop}}/subnets/snet-web" }""", web with { ResourceId = null })
            .Should().Be("Web", "a new subnet has no ID yet, but the same names");
        Text("""{ "range": "10.0.0.0/24", "name": "a" }, { "range": "10.0.0.0/24", "name": "b" }""", web).Should().Be("snet-web or a and 1 other");

        string Text(string entries, NamedNetwork planned) => FromFile(entries, planned).Find("10.0.0.0/24")!.Text;
    }

    /// <summary>
    /// The script names an address after the resource behind it, the plan after the resource that has it.
    /// </summary>
    [Test]
    public void Find_RelatedResource_IsOneName()
    {
        const string Machine = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/vm";
        var nic = new NamedNetwork(AddressRange.TryParseAny("10.0.0.4")!, "nic") { Resource = new NetworkResource("Network Interface", ["nic"]), Owner = "azurerm_network_interface.a", OwnName = "nic", Change = NetworkChange.None };
        var entry = $$"""{ "range": "10.0.0.4", "resourceId": "{{Machine}}" }""";

        FromFile(entry, nic with { Related = [Machine] }).Find("10.0.0.4")!.Text.Should().Be("vm");
        FromFile(entry, nic).Find("10.0.0.4")!.Text.Should().Be("nic or vm", "private addresses can exist twice");
        FromFile(entry.Replace("10.0.0.4", "8.8.4.4", StringComparison.Ordinal), nic with { Range = AddressRange.TryParseAny("8.8.4.4")! })
            .Find("8.8.4.4")!.Text.Should().Be("vm", "a public address exists only once");
    }

    /// <summary>
    /// An entry belongs to the resource with its ID, even if another one with the same public address comes first in the plan
    /// or in the file.
    /// </summary>
    [Test]
    public void Find_PublicAddressMovesToNewResource_EntryStaysWithItsResource()
    {
        const string Old = "/subscriptions/s/resourceGroups/rg/providers/Microsoft.Network/publicIPAddresses/pip-old";
        var added = new NamedNetwork(AddressRange.TryParseAny("8.8.4.4")!, "pip-new") { Resource = new NetworkResource("Public IP Address", ["pip-new"]), Owner = "azurerm_public_ip.new", OwnName = "pip-new", Change = NetworkChange.Added };
        var removed = added with { Name = "pip-old", OwnName = "pip-old", Resource = new NetworkResource("Public IP Address", ["pip-old"]), Owner = "azurerm_public_ip.old", ResourceId = Old, Change = NetworkChange.Removed };
        var entry = $$"""{ "range": "8.8.4.4", "name": "gateway", "resourceId": "{{Old}}" }""";

        FromFile(entry, added, removed).Find("8.8.4.4")!.Text.Should().Be("pip-new, before: gateway");
        FromFile("""{ "range": "8.8.4.4", "name": "other", "resourceId": "/x/providers/Microsoft.Compute/virtualMachines/vm" },""" + entry, removed)
            .Find("8.8.4.4")!.Networks.Single(network => network.ResourceId == Old).Name.Should().Be("gateway");
    }

    /// <summary>
    /// The text says what the plan does with a network that has the range no longer.
    /// </summary>
    [Test]
    public void Find_NetworkThatGoes_SaysSo()
    {
        FromFile(string.Empty, Planned("10.0.0.0/24", "old", NetworkChange.Removed)).Find("10.0.0.0/24")!.Text.Should().Be("old, removed");
        FromFile(string.Empty, Planned("10.0.0.0/24", "old", NetworkChange.Removed)).Find("10.0.0.1")!.Text.Should().Be("in old, removed");
        FromFile(string.Empty, Planned("10.0.0.0/24", "app", NetworkChange.Left)).Find("10.0.0.0/24")!.Text.Should().Be("app, before");
        FromFile(string.Empty, Planned("10.0.0.0/24", "old", NetworkChange.Removed), Planned("10.0.0.0/24", "new", NetworkChange.Added))
            .Find("10.0.0.0/24")!.Text.Should().Be("new, before: old");
        FromFile(string.Empty, Planned("10.0.0.0/24", "same", NetworkChange.Removed), Planned("10.0.0.0/24", "same", NetworkChange.Added) with { Owner = "azurerm_subnet.moved" })
            .Find("10.0.0.0/24")!.Text.Should().Be("same");
    }

    /// <summary>
    /// A card does not repeat its own name, but an address in it still shows the network around it.
    /// </summary>
    [Test]
    public void Find_InOwnCard_LeavesOutOwnName()
    {
        var subnet = Planned("10.0.0.0/24", "web", NetworkChange.None);
        var nic = Planned("10.0.0.4", "nic", NetworkChange.None) with { IsNetwork = false };
        var names = FromFile(string.Empty, subnet, nic);

        names.Find("10.0.0.0/24", new HashSet<string> { subnet.Owner! }).Should().BeNull();
        names.Find("10.0.0.4", new HashSet<string> { subnet.Owner! })!.Text.Should().Be("nic");
        names.Find("10.0.0.4", new HashSet<string> { nic.Owner! })!.Text.Should().Be("in web");
        FromFile("""{ "range": "10.0.0.0/24", "name": "Web servers" }""", subnet).Find("10.0.0.0/24", new HashSet<string> { subnet.Owner! })!.Text.Should().Be("Web servers");
    }

    /// <summary>
    /// Compares the search with a plain calculation over all entries, on random networks.
    /// </summary>
    [Test]
    public void Find_RandomNetworks_SameAsPlainSearch()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var isIpv6 = seed % 3 == 0;
            var networks = Enumerable.Range(0, random.Next(1, 40)).Select(index => (Range: Next(), Name: $"n{index}")).ToList();
            var names = FromFile(string.Join(',', networks.Select(network => $$"""{ "range": "{{network.Range}}", "name": "{{network.Name}}" }""")));
            for (var count = 0; count < 60; count++)
            {
                var address = Next();
                var around = networks.Where(network => network.Range.PrefixLength <= address.PrefixLength && network.Range.Contains(address.BaseAddress)).ToList();
                var length = around.Count == 0 ? -1 : around.Max(network => network.Range.PrefixLength);
                var expected = around.Where(network => network.Range.PrefixLength == length).Select(network => network.Name);
                var found = names.Find(address.ToString());

                (found?.Networks.Select(network => network.Name) ?? []).Should().BeEquivalentTo(expected, $"seed {seed}, {address}");
                (found?.Text.StartsWith("in ", StringComparison.Ordinal) ?? false).Should().Be(length >= 0 && length != address.PrefixLength);
                (found?.Around.Count ?? 0).Should().Be(around.Count(network => network.Range.PrefixLength < length));

                var inside = networks.Where(network => network.Range.PrefixLength > address.PrefixLength && address.Contains(network.Range.BaseAddress)).ToList();
                var widest = inside.Where(network => !inside.Exists(other => other.Range.PrefixLength < network.Range.PrefixLength && other.Range.Contains(network.Range.BaseAddress)));
                names.Inside(address.ToString()).Select(network => network.Name).Should().BeEquivalentTo(widest.Select(network => network.Name), $"seed {seed}, {address}");
            }

            // Few different addresses, so that networks often contain each other.
            IPNetwork Next()
            {
                var bytes = isIpv6 ? new byte[16] : new byte[4];
                bytes[0] = isIpv6 ? (byte)0xfd : (byte)10;
                bytes[1] = (byte)random.Next(2);
                bytes[2] = (byte)(random.Next(4) << 6);
                bytes[3] = (byte)random.Next(4);
                var length = random.Next(8, 33);
                var bits = new System.Numerics.BigInteger(bytes, isUnsigned: true, isBigEndian: true);
                var shift = (bytes.Length * 8) - length;
                var masked = ((bits >> shift) << shift).ToByteArray(isUnsigned: true, isBigEndian: true);
                return new IPNetwork(new IPAddress([.. new byte[bytes.Length - masked.Length], .. masked]), length);
            }
        }
    }

    /// <summary>
    /// A text for each kind of resource is made from its ID.
    /// </summary>
    /// <param name="resource">The part of the ID after the resource group.</param>
    /// <param name="expected">The text.</param>
    [Test]
    [Arguments("Microsoft.Compute/virtualMachines/vm-1", "Virtual Machine vm-1 in subscription Shop")]
    [Arguments("Microsoft.ApiManagement/service/foo", "API Management foo in subscription Shop")]
    [Arguments("microsoft.network/VIRTUALNETWORKS/v/Subnets/s", "Subnet v/s in subscription Shop")]
    [Arguments("Microsoft.Network/networkInterfaces/nic", "Network Interface nic in subscription Shop")]
    [Arguments("Microsoft.Network/publicIPAddresses/pip", "Public IP Address pip in subscription Shop")]
    [Arguments("Microsoft.Network/bastionHosts/b", "Bastion Host b in subscription Shop")]
    [Arguments("Contoso.Things/policies/p", "Policy p in subscription Shop")]
    [Arguments("Microsoft.Compute/virtualMachines", null)]
    public void Read_ResourceId_DescribesResource(string resource, string? expected)
    {
        var entities = new AzureEntityMapper([new MappingEntry("33333333-3333-4333-8333-333333333333", "Shop")], [], []);

        NetworkResourceIds.Read("/subscriptions/33333333-3333-4333-8333-333333333333/resourceGroups/rg/providers/" + resource, entities)?.Text.Should().Be(expected);
        NetworkResourceIds.Read("/subscriptions/unknown/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/vm", entities)!.Text.Should().Be("Virtual Machine vm");
    }

    /// <summary>
    /// A damaged entry is named with its position, and all others count.
    /// </summary>
    [Test]
    public void Parse_DamagedEntries_OnlyThoseAreIgnored()
    {
        var problems = new List<string>();
        var entries = NetworkMappingFile.Parse(
            """
            { "comment": "ours", "networks": [
              7, { "name": "a" }, { "range": "10.0.0.300", "name": "a" }, { "range": "0.0.0.0/0", "name": "all" }, { "range": "10.0.0.1" }, { "range": 5, "name": "a" },
              { "range": " 10.0.0.2 ", "name": "good\u0000\n name\u202e", "owner": "x" }, { "range": "10.0.0.3", "resourceId": "arn:aws:ec2/i-1" }
            ] }
            """,
            entities: null,
            problems)!;

        entries.Select(entry => entry.Name).Should().Equal("good name", "arn:aws:ec2/i-1");
        entries[1].Resource.Should().BeNull();
        problems.Should().Equal(
            "Entry 1 is ignored: it is not an object.",
            "Entry 2 is ignored: it has no \"range\".",
            "Entry 3 is ignored: \"10.0.0.300\" is not an address or a range.",
            "Entry 4 is ignored: \"0.0.0.0/0\" contains all addresses.",
            "Entry 5 is ignored: it has neither \"name\" nor \"resourceId\".",
            "Entry 6 is ignored: it has no \"range\".");
    }

    /// <summary>
    /// A file that cannot be read gives a warning, never an error.
    /// </summary>
    /// <param name="content">The content, or <c>null</c> for no file.</param>
    /// <param name="warning">A part of the warning.</param>
    [Test]
    [Arguments(null, "File not found")]
    [Arguments("", "does not contain any JSON tokens")]
    [Arguments("{ \"networks\": [", "Expected")]
    [Arguments("[]", "no list \"networks\"")]
    [Arguments("{ \"networks\": {} }", "no list \"networks\"")]
    public void Load_UnusableFile_Warns(string? content, string warning)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tfplan2md-{Guid.NewGuid():N}.json");
        try
        {
            if (content is not null)
            {
                File.WriteAllText(path, content);
            }

            using var warnings = new StringWriter();
            NetworkMappingFile.Load(path, entities: null, warnings).Should().BeEmpty();
            warnings.ToString().Should().StartWith($"Warning: Could not read network mapping file '{path}'").And.Contain(warning);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A file full of damaged entries does not flood the log.
    /// </summary>
    [Test]
    public void Load_ManyDamagedEntries_CountsTheRest()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{ \"networks\": [" + string.Join(',', Enumerable.Repeat("{}", 25)) + "] }");
            using var warnings = new StringWriter();
            NetworkMappingFile.Load(path, entities: null, warnings).Should().BeEmpty();
            warnings.ToString().Trim().Split('\n').Should().HaveCount(11).And.Subject.Last().Should().Contain("15 more entries are ignored");
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static NamedNetwork Planned(string range, string name, NetworkChange change) => new(AddressRange.TryParseAny(range)!, name)
    {
        Resource = new NetworkResource(NetworkResourceIds.Subnet, ["vnet-shop", name]),
        Owner = "azurerm_subnet." + name,
        OwnName = name,
        Change = change,
        IsNetwork = true,
    };

    private static NetworkNames FromFile(string entries, params NamedNetwork[] planned)
    {
        var problems = new List<string>();
        var names = NetworkNames.Create(NetworkMappingFile.Parse($$"""{ "networks": [{{entries}}] }""", entities: null, problems)!, planned);
        problems.Should().BeEmpty();
        return names;
    }
}
