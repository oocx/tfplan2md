using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Workflows;

/// <summary>
/// Tests <c>scripts/lookup-unresolved-guids.py</c> with a stub <c>az</c> (through <c>TFPLAN2MD_AZ</c>), so no network
/// call is made. Returns early, like the Docker tests, when <c>python3</c> is not installed.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 7).
/// </summary>
public class LookupUnresolvedGuidsScriptTests
{
    private const string UserId = "11111111-1111-4111-8111-111111111111";
    private const string GroupId = "22222222-2222-4222-8222-222222222222";
    private const string ServicePrincipalId = "33333333-3333-4333-8333-333333333333";
    private const string ClientId = "44444444-4444-4444-8444-444444444444";
    private const string MissingId = "55555555-5555-4555-8555-555555555555";

    /// <summary>
    /// A stub Azure CLI: getByIds returns three objects, applications(appId=...) knows one client ID.
    /// </summary>
    private const string StubAz = $$"""
        #!/usr/bin/env python3
        import json, sys
        args = sys.argv[1:]
        url = args[args.index("--url") + 1]
        objects = {
            "{{UserId}}": {"@odata.type": "#microsoft.graph.user", "displayName": "Graph User Name"},
            "{{GroupId}}": {"@odata.type": "#microsoft.graph.group", "displayName": "Platform Team"},
            "{{ServicePrincipalId}}": {"@odata.type": "#microsoft.graph.servicePrincipal", "displayName": "Deploy Pipeline"},
        }
        if url.endswith("/directoryObjects/getByIds"):
            ids = json.loads(args[args.index("--body") + 1])["ids"]
            print(json.dumps({"value": [dict(id=i, **objects[i]) for i in ids if i in objects]}))
        elif "applications(appId='{{ClientId}}')" in url:
            print(json.dumps({"id": "99999999-9999-4999-8999-999999999999", "displayName": "HR Portal"}))
        else:
            sys.exit(1)
        """;

    [Test]
    public void Run_FoundObjects_AddedToSectionsWithoutOverwriting()
    {
        using var run = new ScriptRun([UserId, GroupId, ServicePrincipalId]);
        File.WriteAllText(run.MappingPath, $$"""{"users":{"{{UserId}}":"Existing Name"},"groups":[{"id":"{{GroupId.ToUpperInvariant()}}","displayName":"Kept Group"}]}""");

        if (!run.Execute(out _))
        {
            return;
        }

        var mapping = JsonNode.Parse(File.ReadAllText(run.MappingPath))!;
        mapping["users"]![UserId]!.GetValue<string>().Should().Be("Existing Name", "existing entries are never overwritten");
        mapping["groups"]!.AsArray().Count.Should().Be(1, "the group exists already (case-insensitive)");
        mapping["servicePrincipals"]![ServicePrincipalId]!.GetValue<string>().Should().Be("Deploy Pipeline");
    }

    [Test]
    public void Run_MissingMappingFile_CreatesIt()
    {
        using var run = new ScriptRun([GroupId]);

        if (!run.Execute(out _))
        {
            return;
        }

        JsonNode.Parse(File.ReadAllText(run.MappingPath))!["groups"]![GroupId]!.GetValue<string>().Should().Be("Platform Team");
    }

    [Test]
    public void Run_NotFoundIds_Reported()
    {
        using var run = new ScriptRun([UserId, MissingId]);

        if (!run.Execute(out var output))
        {
            return;
        }

        output.Should().Contain("Not found:").And.Contain(MissingId);
        output.Should().NotContain($"  {UserId}");
    }

    [Test]
    public void Run_RemainingIdsTriedAsClientIds_AddedToApplications()
    {
        using var run = new ScriptRun([ClientId]);

        if (!run.Execute(out _))
        {
            return;
        }

        JsonNode.Parse(File.ReadAllText(run.MappingPath))!["applications"]![ClientId]!.GetValue<string>().Should().Be("HR Portal");
    }

    /// <summary>
    /// Verifies that a flat-format mapping file is refused: adding sections would make tfplan2md ignore its entries.
    /// </summary>
    [Test]
    public void Run_FlatMappingFile_RefusedAndUnchanged()
    {
        using var run = new ScriptRun([GroupId]);
        var flat = $$"""{"{{UserId}}":"Jane Doe"}""";
        File.WriteAllText(run.MappingPath, flat);

        if (!run.Execute(out var output, expectedExitCode: 1))
        {
            return;
        }

        output.Should().Contain("flat format");
        File.ReadAllText(run.MappingPath).Should().Be(flat);
    }

    /// <summary>
    /// Verifies that a value that is not a GUID never reaches a Microsoft Graph URL.
    /// </summary>
    [Test]
    public void Run_ValueThatIsNoGuid_SkippedWithoutLookup()
    {
        using var run = new ScriptRun([$"x')/owners?a=('{ClientId}", GroupId]);

        if (!run.Execute(out var output))
        {
            return;
        }

        output.Should().Contain("Added 1 of 1 IDs").And.Contain("Skipped 1 value that is not a GUID");
    }

    /// <summary>
    /// A temporary directory with an unresolved GUIDs file, a stub az and a mapping file path.
    /// </summary>
    private sealed class ScriptRun : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}");

        internal ScriptRun(string[] ids)
        {
            Directory.CreateDirectory(_directory);
            var entries = new JsonArray();
            foreach (var id in ids)
            {
                entries.Add(new JsonObject { ["id"] = id, ["paths"] = new JsonArray("azurerm_example.x: owner") });
            }

            File.WriteAllText(UnresolvedPath, new JsonObject { ["unresolved"] = entries }.ToJsonString());
            File.WriteAllText(StubPath, StubAz.Replace("\r\n", "\n", StringComparison.Ordinal));
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(StubPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        internal string MappingPath => Path.Combine(_directory, "principals.json");

        private string UnresolvedPath => Path.Combine(_directory, "unresolved.json");

        private string StubPath => Path.Combine(_directory, "az");

        /// <summary>
        /// Runs the script; returns <see langword="false"/> when python3 is unavailable. The output includes the error
        /// text when the script is expected to fail.
        /// </summary>
        internal bool Execute(out string output, int expectedExitCode = 0)
        {
            var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
            var script = Path.Combine(repoRoot, "scripts", "lookup-unresolved-guids.py");
            var startInfo = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true };
            startInfo.ArgumentList.Add("-I");
            startInfo.ArgumentList.Add(script);
            startInfo.ArgumentList.Add(UnresolvedPath);
            startInfo.ArgumentList.Add(MappingPath);
            startInfo.Environment["TFPLAN2MD_AZ"] = StubPath;

            Process? process;
            try
            {
                process = Process.Start(startInfo);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                output = string.Empty;
                return false;
            }

            using (process)
            {
                output = process!.StandardOutput.ReadToEnd();
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit(30_000).Should().BeTrue();
                process.ExitCode.Should().Be(expectedExitCode, error);
                output += expectedExitCode == 0 ? string.Empty : error;
            }

            return true;
        }

        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
