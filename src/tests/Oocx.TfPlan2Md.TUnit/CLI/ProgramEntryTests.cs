using System;
using System.IO;
using System.Threading.Tasks;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// End-to-end tests for the <c>--unresolved-guids</c> option.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision U3).
/// </summary>
[NotInParallel("CLI")]
public class ProgramEntryTests
{
    private static readonly string Plan = Path.Combine("TestData", "identity-resolution-plan.json");
    private static readonly string Principals = Path.Combine("TestData", "identity-resolution-principals.json");

    [Test]
    public async Task Run_WithUnresolvedGuids_ReportByteIdentical()
    {
        var directory = CreateDirectory();
        try
        {
            var withFile = Path.Combine(directory, "with.md");
            var without = Path.Combine(directory, "without.md");
            var unresolved = Path.Combine(directory, "unresolved.json");

            (await ProgramMainTests.RunMainAsync([Plan, "--hide-metadata", "--principal-mapping", Principals, "--output", withFile, "--unresolved-guids", unresolved])).ExitCode.Should().Be(0);
            (await ProgramMainTests.RunMainAsync([Plan, "--hide-metadata", "--principal-mapping", Principals, "--output", without])).ExitCode.Should().Be(0);

            File.ReadAllText(withFile).Should().Be(File.ReadAllText(without), "the option never changes the report");
            File.ReadAllText(unresolved).Should().Contain("\"id\": \"aaaaaaaa-0000-4000-8000-00000000c0de\"")
                .And.Contain("module.ca.msgraph_resource.conditional_access_policies[\\\"require_phish_resistant_admins\\\"]: body.conditions.users.includeRoles");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Run_WithNoResolveGuids_SameUnresolvedFile()
    {
        var directory = CreateDirectory();
        try
        {
            var resolved = Path.Combine(directory, "resolved.json");
            var legacy = Path.Combine(directory, "legacy.json");

            await ProgramMainTests.RunMainAsync([Plan, "--principal-mapping", Principals, "--output", Path.Combine(directory, "a.md"), "--unresolved-guids", resolved]);
            await ProgramMainTests.RunMainAsync([Plan, "--principal-mapping", Principals, "--output", Path.Combine(directory, "b.md"), "--unresolved-guids", legacy, "--no-resolve-guids"]);

            File.ReadAllText(legacy).Should().Be(File.ReadAllText(resolved));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Run_UnwritableUnresolvedGuidsPath_NonZeroExitAndMessage()
    {
        var directory = CreateDirectory();
        try
        {
            var path = Path.Combine(directory, "missing", "unresolved.json");

            var (exitCode, _, stdErr) = await ProgramMainTests.RunMainAsync([Plan, "--output", Path.Combine(directory, "r.md"), "--unresolved-guids", path]);

            exitCode.Should().NotBe(0);
            stdErr.Should().Contain("Cannot write unresolved GUIDs file").And.Contain(path);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
