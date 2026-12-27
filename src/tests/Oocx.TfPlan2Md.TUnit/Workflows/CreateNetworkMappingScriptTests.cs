using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Workflows;

/// <summary>
/// Runs <c>scripts/create-network-mapping.cs</c> against a stub of the Azure CLI with recorded answers.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§7).
/// </summary>
[NotInParallel("create-network-mapping")]
public class CreateNetworkMappingScriptTests
{
    private const string Shop = "11111111-1111-4111-8111-111111111111";
    private const string Hub = "22222222-2222-4222-8222-222222222222";

    /// <summary>
    /// Answers like the Azure CLI: the rows of the queried table, 1,000 at most, in the order of their IDs.
    /// </summary>
    private const string StubAz = """
        #!/usr/bin/env python3
        import json, os, sys
        folder = os.path.dirname(os.path.abspath(__file__))
        args = sys.argv[1:]
        data = json.load(open(os.path.join(folder, "azure.json"), encoding="utf-8"))
        if args[:2] == ["account", "show"]:
            wanted = args[args.index("--subscription") + 1] if "--subscription" in args else None
            for s in data["accounts"]:
                if wanted in (None, s["id"], s["name"]):
                    print(json.dumps(s))
                    sys.exit(0)
            sys.exit("ERROR: Subscription '%s' not found." % wanted)
        body = json.load(open(args[args.index("--body") + 1][1:], encoding="utf-8"))
        query = body["query"]
        assert query.endswith("| order by id asc") and args[args.index("--url") + 1].startswith("/providers/Microsoft.ResourceGraph/resources?")
        if data.get("fail"):
            sys.exit("ERROR: (Forbidden) no access")
        kind = "subnets" if "mv-expand" in query else next(k for k in data["tables"] if "/" + k + "'" in query)
        rows = [r for r in data["tables"][kind] if "managedGroups" in data or "managementGroups" in body or r["id"].split("/")[2] in body["subscriptions"]]
        rows.sort(key=lambda r: r["id"])
        start = int(body["options"].get("$skipToken", "0"))
        top = min(body["options"]["$top"], 1000)
        answer = {"data": rows[start:start + top], "resultTruncated": "false"}
        if start + top < len(rows):
            answer["$skipToken"] = str(start + top)
        print(json.dumps(answer))
        """;

    /// <summary>
    /// Every kind of Azure resource gets the entry that the specification describes.
    /// </summary>
    [Test]
    public void Run_AllKinds_WritesOneEntryForEachAddress()
    {
        using var run = new ScriptRun();
        var sql = Id(Hub, "Microsoft.Sql/servers/sql-shop");
        var nic = Id(Shop, "Microsoft.Network/networkInterfaces/nic-");
        run.Table("virtualnetworks", Row(Id(Shop, "Microsoft.Network/virtualNetworks/vnet-shop"), ("ranges", Array("10.20.0.0/20", "fd00:20::/48")), ("subnets", 1)));
        run.Table("subnets", Row(Id(Shop, "Microsoft.Network/virtualNetworks/vnet-shop/subnets/snet-web"), ("range", "10.20.1.0/24"), ("ranges", null)));
        run.Table("privateendpoints", Row(Id(Shop, "Microsoft.Network/privateEndpoints/pe-sql"), ("automatic", sql)), Row(Id(Shop, "Microsoft.Network/privateEndpoints/pe-lost")));
        run.Table(
            "networkinterfaces",
            Row(nic + "vm", ("machine", Id(Shop, "Microsoft.Compute/virtualMachines/vm-web")), ("configurations", Configurations("10.20.1.4", "10.20.1.5"))),
            Row(nic + "pe", ("endpoint", Id(Shop, "Microsoft.Network/privateEndpoints/pe-sql")), ("configurations", Configurations("10.20.2.5"))),
            Row(nic + "lost", ("endpoint", Id(Shop, "Microsoft.Network/privateEndpoints/pe-lost")), ("configurations", Configurations("10.20.2.6"))),
            Row(nic + "free", ("configurations", Configurations("10.20.1.6"))));
        run.Table(
            "publicipaddresses",
            Row(Id(Shop, "Microsoft.Network/publicIPAddresses/pip-vm"), ("address", "203.0.113.1"), ("configuration", nic + "vm/ipConfigurations/one")),
            Row(Id(Shop, "Microsoft.Network/publicIPAddresses/pip-lb"), ("address", "203.0.113.2"), ("configuration", Id(Shop, "Microsoft.Network/loadBalancers/lb/frontendIPConfigurations/one"))),
            Row(Id(Shop, "Microsoft.Network/publicIPAddresses/pip-free"), ("address", "203.0.113.3")),
            Row(Id(Shop, "Microsoft.Network/publicIPAddresses/pip-off"), ("address", null)));
        run.Table("publicipprefixes", Row(Id(Shop, "Microsoft.Network/publicIPPrefixes/prefix"), ("range", "198.51.100.0/28")));
        run.Table("loadbalancers", Row(Id(Shop, "Microsoft.Network/loadBalancers/lb"), ("frontends", Configurations("10.20.1.7"))), Row(Id(Shop, "Microsoft.Network/azureFirewalls/afw"), ("configurations", Configurations("10.20.3.4")), ("hub", "10.99.0.4")));
        run.Table("service", Row(Id(Shop, "Microsoft.ApiManagement/service/apim"), ("publicAddresses", Array("203.0.113.9")), ("privateAddresses", null), ("locations", new JsonArray(new JsonObject { ["publicIPAddresses"] = Array("203.0.113.10"), ["privateIPAddresses"] = Array("10.20.4.4") }))));

        var output = run.Execute();

        run.Entries().Should().Equal(
            "10.20.0.0/20 vnet-shop",
            "10.20.1.0/24 snet-web",
            "10.20.1.4 vm-web",
            "10.20.1.5 vm-web",
            "10.20.1.6 nic-free",
            "10.20.1.7 lb",
            "10.20.2.5 sql-shop",
            "10.20.2.6 pe-lost",
            "10.20.3.4 afw",
            "10.20.4.4 apim",
            "10.99.0.4 afw",
            "198.51.100.0/28 prefix",
            "203.0.113.1 vm-web",
            "203.0.113.2 lb",
            "203.0.113.3 pip-free",
            "203.0.113.9 apim",
            "203.0.113.10 apim",
            "fd00:20::/48 vnet-shop");
        run.Json()["networks"]!.AsArray().Should().OnlyContain(entry => entry!["description"] == null, "only people write descriptions");
        output.Should().Contain("Shop Production: 17 added, 0 already in the file").And.Contain("Resources in other subscriptions: 1 added");
    }

    /// <summary>
    /// People own names, descriptions, unknown fields and entries without an ID. A run without news does not write.
    /// </summary>
    [Test]
    public void Run_ExistingFile_KeepsWhatPeopleWroteAndIsStable()
    {
        using var run = new ScriptRun();
        run.Table("subnets", Row(Subnet("snet-a"), ("range", "10.0.1.0/24")), Row(Subnet("snet-b"), ("range", "10.0.2.0/24")));
        File.WriteAllText(run.MappingPath, $$"""
            {"owner":"Netzwerkteam Köln","networks":[
            {"range":"203.0.113.7","name":"office","description":"VPN <Berlin>"},
            {"range":"10.0.1.0/24","name":"Web","description":"Web servers","resourceId":"{{Subnet("SNET-A").ToUpperInvariant()}}","ticket":4711}]}
            """);

        run.Execute().Should().Contain("Shop Production: 1 added, 1 already in the file");

        var first = File.ReadAllText(run.MappingPath);
        first.Should().Contain("Netzwerkteam Köln").And.Contain("VPN <Berlin>").And.Contain("4711");
        run.Entries().Should().Equal("203.0.113.7 office", "10.0.1.0/24 Web", "10.0.2.0/24 snet-b");

        run.Execute().Should().Contain("not changed");
        File.ReadAllText(run.MappingPath).Should().Be(first);
    }

    /// <summary>
    /// The same range in two networks is two entries.
    /// </summary>
    [Test]
    public void Run_EqualRangesInTwoSubscriptions_WritesBoth()
    {
        using var run = new ScriptRun();
        run.Table("subnets", Row(Subnet("snet-a"), ("range", "10.0.1.0/24")), Row(Subnet("snet-hub", Hub), ("range", "10.0.1.0/24")));

        var output = run.Execute("--subscription", "Shop Production", "--subscription", Hub, "--networks-only");

        run.Entries().Should().Equal("10.0.1.0/24 snet-a", "10.0.1.0/24 snet-hub");
        output.Should().Contain("Shop Production: 1 added").And.Contain("Hub: 1 added");
    }

    /// <summary>
    /// Resource Graph returns at most 1,000 rows, and a management group is read as a whole.
    /// </summary>
    [Test]
    public void Run_MoreThanOnePage_ReadsAllRows()
    {
        using var run = new ScriptRun();
        run.Table("subnets", Enumerable.Range(0, 2_345).Select(index => Row(Subnet($"snet-{index}"), ("range", $"10.{index / 256}.{index % 256}.0/24"))).ToArray());
        run.Table("subscriptions", new JsonObject { ["id"] = $"/subscriptions/{Shop}", ["name"] = "Shop Production", ["subscriptionId"] = Shop });

        run.Execute("--management-group", "mg-all", "--networks-only").Should().Contain("Shop Production: 2345 added");

        run.Entries().Distinct().Should().HaveCount(2_345);
    }

    /// <summary>
    /// Entries that Azure no longer returns are listed. Only --prune removes them, and never one with a description, one of
    /// a subscription that was not read, or a single address when only networks were read.
    /// </summary>
    [Test]
    public void Run_MissingResources_ListedAndRemovedOnlyOnRequest()
    {
        using var run = new ScriptRun();
        run.Table("subnets", Row(Subnet("snet-a"), ("range", "10.0.1.0/24")));
        var original = $$"""
            {"networks":[
            {"range":"10.0.7.0/24","name":"old","resourceId":"{{Subnet("old")}}"},
            {"range":"10.0.8.0/24","name":"described","description":"Do not lose this","resourceId":"{{Subnet("described")}}"},
            {"range":"10.0.9.0/24","name":"hub","resourceId":"{{Subnet("hub", Hub)}}"},
            {"range":"10.0.1.4","name":"vm-old","resourceId":"{{Id(Shop, "Microsoft.Compute/virtualMachines/vm-old")}}"},
            {"range":"10.0.6.0/24","name":"person"}]}
            """;
        File.WriteAllText(run.MappingPath, original);

        run.Execute().Should().Contain("They stay in the file").And.Contain("10.0.7.0/24 old").And.Contain("10.0.1.4 vm-old").And.NotContain("10.0.9.0/24");
        run.Entries().Should().HaveCount(6);

        run.Execute("--networks-only", "--prune").Should().Contain("Removed, because Azure did not return them").And.NotContain("vm-old");
        run.Entries().Should().Equal("10.0.8.0/24 described", "10.0.9.0/24 hub", "10.0.1.4 vm-old", "10.0.6.0/24 person", "10.0.1.0/24 snet-a");

        run.Execute("--prune");
        run.Entries().Should().Equal("10.0.8.0/24 described", "10.0.9.0/24 hub", "10.0.6.0/24 person", "10.0.1.0/24 snet-a");
    }

    /// <summary>
    /// An account without permission gets an empty answer, not an error. That must not empty the file.
    /// </summary>
    [Test]
    public void Run_MissingPermission_RemovesNothing()
    {
        using var run = new ScriptRun();
        var original = $$"""{"networks":[{"range":"10.0.7.0/24","name":"old","resourceId":"{{Subnet("old")}}"}]}""";
        File.WriteAllText(run.MappingPath, original);

        run.Execute("--prune").Should().Contain("may not read them").And.Contain("10.0.7.0/24 old");

        File.ReadAllText(run.MappingPath).Should().Be(original);
    }

    /// <summary>
    /// A failure of the Azure CLI, a damaged file and wrong arguments end the script without a change.
    /// </summary>
    [Test]
    public void Run_Errors_LeaveTheFileAsItIs()
    {
        using var run = new ScriptRun();
        run.Execute(1, "--subscription", "Unknown").Should().Contain("Subscription 'Unknown' not found");
        run.Execute(1, "--surprise").Should().Contain("Unknown argument: --surprise");
        run.Execute(1, "--subscription").Should().Contain("--subscription needs a value");
        run.Execute(1, "--subscription", "a", "--management-group", "b").Should().Contain("either");
        File.WriteAllText(run.MappingPath, "{\"networks\":[");
        run.Execute(1).Should().Contain("not valid JSON");
        File.WriteAllText(run.MappingPath, "{\"networks\":{}}");
        run.Execute(1).Should().Contain("is not a list");
        File.WriteAllText(run.MappingPath, "{}");
        run.Azure["fail"] = true;
        run.Execute(1).Should().Contain("no access");
        File.ReadAllText(run.MappingPath).Should().Be("{}");
    }

    private static string Id(string subscription, string resource)
    {
        var slash = resource.IndexOf('/', StringComparison.Ordinal);
        return $"/subscriptions/{subscription}/resourceGroups/rg/providers/{resource[..slash]}{resource[slash..]}";
    }

    private static string Subnet(string name, string subscription = Shop) => Id(subscription, "Microsoft.Network/virtualNetworks/vnet/subnets/" + name);

    private static JsonArray Array(params string[] values) => new(values.Select(value => (JsonNode)value).ToArray());

    private static JsonArray Configurations(params string[] addresses)
        => new(addresses.Select(address => (JsonNode)new JsonObject { ["name"] = "c", ["properties"] = new JsonObject { ["privateIPAddress"] = address } }).ToArray());

    private static JsonObject Row(string id, params (string Name, JsonNode? Value)[] values)
    {
        var row = new JsonObject { ["id"] = id };
        foreach (var (name, value) in values)
        {
            row[name] = value;
        }

        return row;
    }

    /// <summary>
    /// A folder with the stub, its answers and the mapping file.
    /// </summary>
    private sealed class ScriptRun : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), $"tfplan2md-names-{Guid.NewGuid():N}");

        internal ScriptRun()
        {
            Directory.CreateDirectory(_directory);
            var stub = Path.Combine(_directory, "az");
            File.WriteAllText(stub, StubAz.Replace("\r\n", "\n", StringComparison.Ordinal));
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(stub, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            var tables = new JsonObject();
            foreach (var table in new[] { "subnets", "virtualnetworks", "privateendpoints", "networkinterfaces", "publicipaddresses", "publicipprefixes", "loadbalancers", "service", "subscriptions" })
            {
                tables[table] = new JsonArray();
            }

            Azure = new JsonObject
            {
                ["accounts"] = new JsonArray(new JsonObject { ["id"] = Shop, ["name"] = "Shop Production" }, new JsonObject { ["id"] = Hub, ["name"] = "Hub" }),
                ["tables"] = tables,
            };
        }

        /// <summary>Gets what the stub answers.</summary>
        internal JsonObject Azure { get; }

        internal string MappingPath => Path.Combine(_directory, "networks.json");

        internal void Table(string name, params JsonObject[] rows) => Azure["tables"]![name] = new JsonArray(rows);

        internal JsonNode Json() => JsonNode.Parse(File.ReadAllText(MappingPath))!;

        internal List<string> Entries() => Json()["networks"]!.AsArray().Select(entry => $"{entry!["range"]} {entry["name"]}").ToList();

        internal string Execute(params string[] arguments) => Execute(0, arguments);

        internal string Execute(int expectedExitCode, params string[] arguments)
        {
            File.WriteAllText(Path.Combine(_directory, "azure.json"), Azure.ToJsonString());
            var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
            var startInfo = new ProcessStartInfo("dotnet", ["run", "--file", Path.Combine(repoRoot, "scripts", "create-network-mapping.cs"), "--", MappingPath, .. arguments])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = _directory,
            };
            startInfo.Environment["TFPLAN2MD_AZ"] = Path.Combine(_directory, "az");
            using var process = Process.Start(startInfo)!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(90_000).Should().BeTrue();
            process.ExitCode.Should().Be(expectedExitCode, output + error.Result);
            return output + error.Result;
        }

        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
