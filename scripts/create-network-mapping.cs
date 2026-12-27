#!/usr/bin/env -S dotnet --
#:property RunAnalyzers=false
#:property PublishAot=false
// Reads the networks and IP addresses of Azure subscriptions into a network mapping file for tfplan2md.
//
// Usage (.NET 11 SDK and the Azure CLI, signed in with `az login`):
//   dotnet run scripts/create-network-mapping.cs -- <networks.json> [options]
//
//   (no option)                    Reads the active subscription.
//   --subscription <name or ID>    Reads this subscription. Can be repeated.
//   --management-group <ID>        Reads all subscriptions below it.
//   --networks-only                Only virtual networks and subnets, no single addresses.
//   --prune                        Removes entries that Azure no longer has. Use it with the same subscriptions
//                                  that the file was made with.
//
// The file belongs to people: the script adds entries, and never changes the name or the description of one that exists.
// It never touches an entry without "resourceId". Entries that Azure does not return are listed. Only --prune removes them,
// but never one with a description.
//
// Azure Resource Graph leaves out what the account may not read, and does not say so. The account needs the role Reader.
// tfplan2md itself never calls a network service; this script is the part that does, and only when you run it.
//
// The `az` executable is taken from the TFPLAN2MD_AZ environment variable, or from PATH.
//
// Related feature: docs/features/171-html-output/specification-network-names.md (§7).
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

const int MaximumSubnets = 2000;
const string Usage = "Usage: dotnet run create-network-mapping.cs -- <networks.json> [--subscription <name or ID>]... [--management-group <ID>] [--networks-only] [--prune]";

try
{
    return Run(args);
}
catch (ScriptException exception)
{
    Console.Error.WriteLine("Error: " + exception.Message);
    return 1;
}

int Run(string[] arguments)
{
    if (arguments.Contains("--help") || arguments.Contains("-h"))
    {
        Console.WriteLine(Usage);
        return 0;
    }

    var options = Options.Parse(arguments, Usage);

    // The file first: nobody wants to wait for Azure to learn about a missing comma.
    var file = MappingFile.Load(options.File);
    var azure = new Azure();
    var scope = azure.FindScope(options);
    var found = Read(azure, scope, options.NetworksOnly);
    var result = file.Update(found, scope, options);
    file.Save();
    Report(scope, found, result, options);
    return 0;
}

// Asks Azure for everything that has an address.
List<Found> Read(Azure azure, Scope scope, bool networksOnly)
{
    var found = new List<Found>();
    var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    void Add(string? range, string? id)
    {
        if (Range.Normalize(range) is { } normalized && !string.IsNullOrEmpty(id) && known.Add(Found.KeyOf(normalized, id)))
        {
            found.Add(new Found(range!.Trim(), id, Found.KeyOf(normalized, id)));
        }
    }

    foreach (var row in azure.Query(scope, "Resources | where type =~ 'microsoft.network/virtualnetworks' | project id, ranges = properties.addressSpace.addressPrefixes, subnets = array_length(properties.subnets)"))
    {
        Texts(row["ranges"]).ForEach(range => Add(range, Text(row["id"])));
        if (row["subnets"] is JsonValue count && count.TryGetValue(out int subnets) && subnets > MaximumSubnets)
        {
            Console.Error.WriteLine($"Warning: {Text(row["id"])} has more than {MaximumSubnets} subnets. Resource Graph returns only that many.");
        }
    }

    // Without a limit, mv-expand silently stops at 128 rows for each network.
    foreach (var row in azure.Query(scope, $"Resources | where type =~ 'microsoft.network/virtualnetworks' | mv-expand subnet = properties.subnets limit {MaximumSubnets} | project id = tostring(subnet.id), range = subnet.properties.addressPrefix, ranges = subnet.properties.addressPrefixes"))
    {
        Texts(row["ranges"]).Append(Text(row["range"])).ToList().ForEach(range => Add(range, Text(row["id"])));
    }

    if (networksOnly)
    {
        return found;
    }

    // The resource behind a private endpoint says more than the endpoint.
    var behind = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var row in azure.Query(scope, "Resources | where type =~ 'microsoft.network/privateendpoints' | project id, automatic = properties.privateLinkServiceConnections[0].properties.privateLinkServiceId, manual = properties.manualPrivateLinkServiceConnections[0].properties.privateLinkServiceId"))
    {
        if ((Text(row["automatic"]) ?? Text(row["manual"])) is { } target)
        {
            behind[Text(row["id"])!] = target;
        }
    }

    foreach (var row in azure.Query(scope, "Resources | where type =~ 'microsoft.network/networkinterfaces' | project id, machine = properties.virtualMachine.id, endpoint = properties.privateEndpoint.id, configurations = properties.ipConfigurations"))
    {
        var id = Text(row["id"])!;
        var endpoint = Text(row["endpoint"]);
        var owner = Text(row["machine"]) ?? (endpoint is null ? id : behind.GetValueOrDefault(endpoint, endpoint));
        behind[id] = owner;
        PrivateAddresses(row["configurations"]).ForEach(address => Add(address, owner));
    }

    foreach (var row in azure.Query(scope, "Resources | where type =~ 'microsoft.network/publicipaddresses' | project id, address = properties.ipAddress, configuration = properties.ipConfiguration.id, gateway = properties.natGateway.id"))
    {
        var user = Resource(Text(row["configuration"]) ?? Text(row["gateway"]));
        Add(Text(row["address"]), user is null ? Text(row["id"]) : behind.GetValueOrDefault(user, user));
    }

    foreach (var row in azure.Query(scope, "Resources | where type =~ 'microsoft.network/publicipprefixes' | project id, range = properties.ipPrefix"))
    {
        Add(Text(row["range"]), Text(row["id"]));
    }

    foreach (var row in azure.Query(scope, "Resources | where type in~ ('microsoft.network/loadbalancers', 'microsoft.network/applicationgateways', 'microsoft.network/azurefirewalls') | project id, frontends = properties.frontendIPConfigurations, configurations = properties.ipConfigurations, hub = properties.hubIPAddresses.privateIPAddress"))
    {
        PrivateAddresses(row["frontends"]).Concat(PrivateAddresses(row["configurations"])).Append(Text(row["hub"])).ToList().ForEach(address => Add(address, Text(row["id"])));
    }

    foreach (var row in azure.Query(scope, "Resources | where type =~ 'microsoft.apimanagement/service' | project id, publicAddresses = properties.publicIPAddresses, privateAddresses = properties.privateIPAddresses, locations = properties.additionalLocations"))
    {
        var addresses = Texts(row["publicAddresses"]).Concat(Texts(row["privateAddresses"]));
        foreach (var location in Items(row["locations"]))
        {
            addresses = addresses.Concat(Texts(location["publicIPAddresses"])).Concat(Texts(location["privateIPAddresses"]));
        }

        addresses.ToList().ForEach(address => Add(address, Text(row["id"])));
    }

    return found;
}

static void Report(Scope scope, List<Found> found, Result result, Options options)
{
    foreach (var subscription in scope.Subscriptions)
    {
        var all = found.Count(item => item.IsIn(subscription.Id));
        var added = result.Added.Count(item => item.IsIn(subscription.Id));
        Console.WriteLine($"{subscription.Name}: {added} added, {all - added} already in the file");
        if (all == 0)
        {
            Console.WriteLine("  Azure returned nothing. If the subscription has networks, the account may not read them (role Reader).");
        }
    }

    // The resource behind a private endpoint can be in a subscription that was not read.
    var others = found.Where(item => !scope.Contains(item.Id)).ToList();
    if (others.Count > 0)
    {
        var added = result.Added.Count(item => !scope.Contains(item.Id));
        Console.WriteLine($"Resources in other subscriptions: {added} added, {others.Count - added} already in the file");
    }

    WriteList("Removed, because Azure did not return them:", result.Removed);
    WriteList(options.Prune ? "Azure did not return these entries. They stay, because they have a description or nothing of their subscription was returned:" : "Azure did not return these entries. They stay in the file; --prune removes those without a description:", result.Missing);
    Console.WriteLine($"{options.File}: {result.Total} entries{(result.IsChanged ? string.Empty : ", not changed")}");

    static void WriteList(string title, List<string> lines)
    {
        if (lines.Count > 0)
        {
            Console.WriteLine(title);
            lines.ForEach(line => Console.WriteLine("  " + line));
        }
    }
}

static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) && text.Length > 0 ? text : null;

static IEnumerable<JsonNode> Items(JsonNode? node) => node is JsonArray array ? array.OfType<JsonNode>() : [];

static List<string> Texts(JsonNode? node) => Items(node).Select(Text).OfType<string>().ToList();

static List<string> PrivateAddresses(JsonNode? configurations)
    => Items(configurations).Select(configuration => Text(configuration["properties"]?["privateIPAddress"])).OfType<string>().ToList();

// Returns the resource that a part of it belongs to: a network interface for one of its IP configurations.
static string? Resource(string? id)
{
    var parts = id?.Split('/') ?? [];

    // "", subscriptions, ID, resourceGroups, name, providers, provider, type, name
    return parts.Length < 9 ? id : string.Join('/', parts.Take(9));
}

internal sealed class ScriptException(string message) : Exception(message);

internal sealed record Options(string File, List<string> Subscriptions, string? ManagementGroup, bool NetworksOnly, bool Prune)
{
    internal static Options Parse(string[] arguments, string usage)
    {
        string? file = null;
        string? managementGroup = null;
        var subscriptions = new List<string>();
        var (networksOnly, prune) = (false, false);
        for (var index = 0; index < arguments.Length; index++)
        {
            switch (arguments[index])
            {
                case "--subscription":
                    subscriptions.Add(Value());
                    break;
                case "--management-group":
                    managementGroup = Value();
                    break;
                case "--networks-only":
                    networksOnly = true;
                    break;
                case "--prune":
                    prune = true;
                    break;
                case var argument when argument.StartsWith('-') || file is not null:
                    throw new ScriptException($"Unknown argument: {argument}\n{usage}");
                case var argument:
                    file = argument;
                    break;
            }

            string Value() => ++index < arguments.Length && !arguments[index].StartsWith('-')
                ? arguments[index]
                : throw new ScriptException($"{arguments[index - 1]} needs a value.\n{usage}");
        }

        if (subscriptions.Count > 0 && managementGroup is not null)
        {
            throw new ScriptException("Use either --subscription or --management-group.");
        }

        return new Options(file ?? throw new ScriptException(usage), subscriptions, managementGroup, networksOnly, prune);
    }
}

internal sealed record Subscription(string Id, string Name);

internal sealed record Scope(List<Subscription> Subscriptions, string? ManagementGroup)
{
    internal bool Contains(string id) => Subscriptions.Exists(subscription => Ids.IsIn(id, subscription.Id));
}

internal static class Ids
{
    internal static bool IsIn(string id, string subscription) => id.StartsWith($"/subscriptions/{subscription}/", StringComparison.OrdinalIgnoreCase);

    internal static bool IsNetwork(string id)
        => id.Contains("/providers/Microsoft.Network/virtualNetworks/", StringComparison.OrdinalIgnoreCase);
}

// An address or a range that Azure returned, with the resource it belongs to.
internal sealed record Found(string Range, string Id, string Key)
{
    // Azure does not always write the same ID with the same capital letters, so keys are compared without them.
    internal static string KeyOf(string normalizedRange, string id) => normalizedRange + " " + id;

    internal bool IsIn(string subscription) => Ids.IsIn(Id, subscription);
}

internal static class Range
{
    // Returns one text for each range, however it is written, or null if the text is no range.
    internal static string? Normalize(string? text)
    {
        var parts = text?.Trim().Split('/') ?? [];
        if (parts.Length is not (1 or 2) || !IPAddress.TryParse(parts[0], out var address))
        {
            return null;
        }

        var bits = address.GetAddressBytes().Length * 8;
        if (parts.Length == 1)
        {
            return $"{address}/{bits}";
        }

        return int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length <= bits ? $"{address}/{length}" : null;
    }

    // Sorts by family, address and size.
    internal static string SortKey(string text)
    {
        var parts = Normalize(text)!.Split('/');
        var bytes = IPAddress.Parse(parts[0]).GetAddressBytes();
        return $"{bytes.Length:d2}{Convert.ToHexString(bytes)}{int.Parse(parts[1], CultureInfo.InvariantCulture):d3}";
    }
}

internal sealed record Result(List<Found> Added, List<string> Removed, List<string> Missing, int Total, bool IsChanged);

// The mapping file. Everything in it that the script does not know stays as it is.
internal sealed class MappingFile
{
    private readonly string _path;
    private readonly JsonObject _root;
    private readonly JsonArray _networks;
    private bool _isChanged;

    private MappingFile(string path, JsonObject root, bool isNew)
    {
        _path = path;
        _root = root;
        _isChanged = isNew;
        if (root["networks"] is null)
        {
            root["networks"] = new JsonArray();
        }

        _networks = root["networks"] as JsonArray ?? throw new ScriptException($"\"networks\" in {path} is not a list. The file was not changed.");
    }

    internal static MappingFile Load(string path)
    {
        if (!File.Exists(path))
        {
            return new MappingFile(path, [], isNew: true);
        }

        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) is JsonObject root
                ? new MappingFile(path, root, isNew: false)
                : throw new ScriptException($"{path} is not a JSON object. The file was not changed.");
        }
        catch (JsonException exception)
        {
            throw new ScriptException($"{path} is not valid JSON: {exception.Message} The file was not changed.");
        }
    }

    internal Result Update(List<Found> found, Scope scope, Options options)
    {
        var entries = _networks.OfType<JsonObject>().Select(entry => (Entry: entry, Range: Range.Normalize(Text(entry, "range")), Id: Text(entry, "resourceId")))
            .Where(item => item.Range is not null && item.Id is not null).ToList();
        var inFile = entries.Select(entry => Found.KeyOf(entry.Range!, entry.Id!)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var inAzure = found.Select(item => item.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var readable = scope.Subscriptions.FindAll(subscription => found.Exists(item => item.IsIn(subscription.Id)));
        var added = found.Where(item => !inFile.Contains(item.Key))
            .OrderBy(item => Range.SortKey(item.Range), StringComparer.Ordinal).ThenBy(item => item.Id, StringComparer.OrdinalIgnoreCase).ToList();
        var removed = new List<string>();
        var missing = new List<string>();
        foreach (var (entry, range, id) in entries)
        {
            // Nothing can be said about an entry that this run did not ask for.
            if (!scope.Contains(id!) || (options.NetworksOnly && !Ids.IsNetwork(id!)) || inAzure.Contains(Found.KeyOf(range!, id!)))
            {
                continue;
            }

            var line = $"{Text(entry, "range")} {Text(entry, "name")} ({id})";
            var isReadable = readable.Exists(subscription => Ids.IsIn(id!, subscription.Id));
            if (options.Prune && isReadable && string.IsNullOrWhiteSpace(Text(entry, "description")))
            {
                _networks.Remove(entry);
                removed.Add(line);
            }
            else
            {
                missing.Add(line);
            }
        }

        foreach (var item in added)
        {
            _networks.Add((JsonNode)new JsonObject { ["range"] = item.Range, ["name"] = item.Id.Split('/')[^1], ["resourceId"] = item.Id });
        }

        _isChanged = _isChanged || added.Count + removed.Count > 0;
        return new Result(added, removed, missing, _networks.Count, _isChanged);
    }

    internal void Save()
    {
        if (!_isChanged)
        {
            return;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            _root.WriteTo(writer);
        }

        try
        {
            File.WriteAllText(_path, Encoding.UTF8.GetString(stream.ToArray()) + "\n");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ScriptException($"Could not write {_path}: {exception.Message}");
        }
    }

    private static string? Text(JsonObject entry, string name) => entry[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}

// Calls the Azure CLI.
internal sealed class Azure
{
    private const string Url = "/providers/Microsoft.ResourceGraph/resources?api-version=2024-04-01";
    private const int PageSize = 1000;
    private readonly string _az = Environment.GetEnvironmentVariable("TFPLAN2MD_AZ") is { Length: > 0 } path ? path : FindInPath();

    // Finds the subscriptions to read.
    internal Scope FindScope(Options options)
    {
        if (options.ManagementGroup is { } group)
        {
            var rows = Query(new Scope([], group), "ResourceContainers | where type =~ 'microsoft.resources/subscriptions' | project id, name, subscriptionId");
            var below = rows.ConvertAll(row => new Subscription((string)row["subscriptionId"]!, (string)row["name"]!));
            return below.Count > 0 ? new Scope(below, group) : throw new ScriptException($"Azure returned no subscription below the management group {group}.");
        }

        var subscriptions = options.Subscriptions.Count == 0 ? [Show(null)] : options.Subscriptions.ConvertAll(Show);
        return new Scope(subscriptions.DistinctBy(subscription => subscription.Id).ToList(), null);
    }

    // Returns all rows of a query.
    internal List<JsonNode> Query(Scope scope, string query)
    {
        var rows = new List<JsonNode>();
        string? next = null;
        do
        {
            // Rows without a fixed order could be missing or appear twice at the end of a page.
            var body = new JsonObject
            {
                ["query"] = query + " | order by id asc",
                ["options"] = new JsonObject { ["$top"] = PageSize, ["resultFormat"] = "objectArray" },
            };
            if (next is not null)
            {
                body["options"]!["$skipToken"] = next;
            }

            if (scope.ManagementGroup is { } group)
            {
                body["managementGroups"] = new JsonArray(group);
            }
            else
            {
                body["subscriptions"] = new JsonArray([.. scope.Subscriptions.Select(subscription => (JsonNode)subscription.Id)]);
            }

            var answer = Post(body);
            rows.AddRange((answer["data"] as JsonArray ?? throw new ScriptException("The answer of Azure Resource Graph has no data.")).OfType<JsonNode>());
            next = answer["$skipToken"] is JsonValue token ? (string?)token : null;
            if (next is null && string.Equals(answer["resultTruncated"]?.ToString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                throw new ScriptException("Azure Resource Graph returned only a part of the result. The file was not changed.");
            }
        }
        while (!string.IsNullOrEmpty(next));
        return rows;
    }

    private static string FindInPath()
    {
        string[] names = OperatingSystem.IsWindows() ? ["az.cmd", "az.exe"] : ["az"];
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)
            .SelectMany(folder => names.Select(name => Path.Combine(folder, name)))
            .FirstOrDefault(File.Exists)
            ?? throw new ScriptException("The Azure CLI (az) was not found. Install it and run 'az login', or set TFPLAN2MD_AZ.");
    }

    private Subscription Show(string? subscription)
    {
        var answer = Call(["account", "show", "--output", "json", .. subscription is null ? Array.Empty<string>() : ["--subscription", subscription]]);
        return new Subscription((string)answer["id"]!, (string)answer["name"]!);
    }

    private JsonNode Post(JsonObject body)
    {
        // A file, because the quotes of a query do not survive every shell between here and the Azure CLI.
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, body.ToString());
            return Call(["rest", "--method", "post", "--url", Url, "--body", "@" + file, "--output", "json"]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private JsonNode Call(string[] arguments)
    {
        var start = new ProcessStartInfo(_az, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        try
        {
            using var process = Process.Start(start)!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0
                ? JsonNode.Parse(output) ?? throw new ScriptException("The Azure CLI returned nothing.")
                : throw new ScriptException($"The Azure CLI failed. The file was not changed.\n{error.Result.Trim()}");
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new ScriptException($"Could not start the Azure CLI ({_az}): {exception.Message}");
        }
        catch (JsonException exception)
        {
            throw new ScriptException($"The answer of the Azure CLI is not JSON: {exception.Message}");
        }
    }
}
