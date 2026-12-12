using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Runs the complete command on JSON without <c>resource_changes</c>. Tests of the report builder alone missed that such
/// plans stopped working in 1.54.0.
/// Related feature: docs/features/170-reduce-binary-size/specification.md (Input without resource_changes).
/// </summary>
public class PlanWithoutResourceChangesTests
{
    /// <summary>The error for JSON that is not a plan.</summary>
    private const string NotAPlan = "Error: The input is not a Terraform plan: it has no 'resource_changes' and no other plan section. Create the input with 'terraform show -json <plan file>'.";

    /// <summary>The property that Terraform leaves out when no resource changes.</summary>
    private const string ResourceChanges = "resource_changes";

    /// <summary>The plan Terraform writes when nothing changes, reduced to its sections.</summary>
    private const string NoChangePlan = """
        {"format_version":"1.2","terraform_version":"1.14.0","planned_values":{"root_module":{}},"configuration":{"root_module":{}}}
        """;

    [Test]
    [Arguments("issue-113-user-reported-plan.json")]
    [Arguments("no-resource-changes-plan.json")]
    [Arguments("null-resource-changes-plan.json")]
    public async Task Run_PlanFileWithoutResourceChanges_EqualsPlanWithEmptyList(string fileName)
    {
        var report = await AssertEqualsPlanWithEmptyList(await File.ReadAllTextAsync(Path.Combine("TestData", fileName)));

        report.Should().Contain("## \U0001F4E4 Outputs");
    }

    [Test]
    public async Task Run_NoChangePlan_EqualsPlanWithEmptyList()
    {
        var report = await AssertEqualsPlanWithEmptyList(NoChangePlan);

        report.Should().Contain("No changes");
    }

    /// <summary>Each section that only a plan contains is enough on its own.</summary>
    [Test]
    [Arguments("\"planned_values\":{}")]
    [Arguments("\"PLANNED_VALUES\":{}")]
    [Arguments("\"planned_values\":null,\"planned_values\":1")]
    [Arguments("\"configuration\":{}")]
    [Arguments("\"output_changes\":{}")]
    [Arguments("\"resource_drift\":[]")]
    [Arguments("\"relevant_attributes\":[]")]
    [Arguments("\"prior_state\":{}")]
    [Arguments("\"action_invocations\":[]")]
    [Arguments("\"deferred_action_invocations\":[]")]
    [Arguments("\"applyable\":false")]
    [Arguments("\"complete\":false")]
    [Arguments("\"errored\":false")]
    public async Task Run_PlanWithOneSection_EqualsPlanWithEmptyList(string section)
    {
        await AssertEqualsPlanWithEmptyList($$"""{"format_version":"1.2","terraform_version":"1.14.0",{{section}}}""");
    }

    [Test]
    public async Task Run_ErroredPlanWithoutResourceChanges_ShowsWarning()
    {
        var report = await AssertEqualsPlanWithEmptyList(
            """{"format_version":"1.2","terraform_version":"1.14.0","planned_values":{"root_module":{}},"errored":true}""");

        report.Should().Contain("> [!CAUTION]").And.Contain("error");
    }

    /// <summary>JSON that is not a plan gives one clear error and leaves existing output files as they are.</summary>
    [Test]
    [Arguments("""{"format_version":"1.0","terraform_version":"1.14.0","values":{"root_module":{}}}""")]
    [Arguments("""{"version":4,"terraform_version":"1.14.0","serial":1,"lineage":"a","outputs":{},"resources":[]}""")]
    [Arguments("""{"format_version":"1.0","provider_schemas":{}}""")]
    [Arguments("""{"format_version":"1.0","valid":true,"error_count":0,"warning_count":0,"diagnostics":[]}""")]
    [Arguments("""{"name":"app","version":"1.0.0","dependencies":{}}""")]
    [Arguments("{}")]
    [Arguments("""{"format_version":"1.2","terraform_version":"1.14.0"}""")]
    [Arguments("""{"format_version":"1.2","terraform_version":"1.14.0","resource_changes":null,"planned_values":null,"configuration":null,"output_changes":null,"resource_drift":null,"relevant_attributes":null,"prior_state":null,"action_invocations":null,"deferred_action_invocations":null,"applyable":null,"complete":null,"errored":null}""")]
    [Arguments("""{"format_version":"1.2","terraform_version":"1.14.0","planned_values":{},"planned_values":null}""")]
    [Arguments("""{"format_version":"","terraform_version":"1.14.0","planned_values":{}}""")]
    [Arguments("""{"format_version":"1.2","terraform_version":"","planned_values":{}}""")]
    [Arguments("""{"format_version":"1.2","terraform_version":null,"planned_values":{}}""")]
    public async Task Run_NotAPlan_WritesErrorAndLeavesOutputFilesUntouched(string json)
    {
        using var directory = new TemporaryDirectory();
        var report = directory.Write("report.md", "old report");
        var guids = directory.Write("guids.json", "old guids");

        AssertNotAPlan(await CliProcess.RunAsync(["--output", report, "--unresolved-guids", guids, directory.Write("input.json", json)]));
        AssertNotAPlan(await CliProcess.RunAsync([], json));

        (await File.ReadAllTextAsync(report)).Should().Be("old report");
        (await File.ReadAllTextAsync(guids)).Should().Be("old guids");
    }

    /// <summary>A value of the wrong type is not a missing list.</summary>
    [Test]
    public async Task Run_ResourceChangesOfWrongType_WritesTypeError()
    {
        var result = await CliProcess.RunAsync([], """{"resource_changes":{}}""");

        result.ExitCode.Should().Be(1);
        result.StandardOutput.Should().BeEmpty();
        result.StandardError.Should().Contain("DeserializeUnableToConvertValue").And.Contain("Path: $.resource_changes |");
    }

    /// <summary>A change without actions could hide a real change, so it stays an error.</summary>
    [Test]
    public async Task Run_ResourceChangeWithoutActions_FailsWithoutReport()
    {
        var result = await CliProcess.RunAsync(
            [],
            """{"format_version":"1.2","terraform_version":"1.14.0","planned_values":{},"resource_changes":[{"address":"a.b","mode":"managed","type":"a","name":"b","provider_name":"p","change":{}}]}""");

        result.ExitCode.Should().Be(1);
        result.StandardOutput.Should().BeEmpty();
        result.StandardError.Should().NotBeEmpty();
    }

    /// <summary>
    /// Compares the report of a plan without a list, with the list <c>null</c> and with an empty list, read from a file
    /// and from standard input.
    /// </summary>
    /// <returns>The report.</returns>
    private static async Task<string> AssertEqualsPlanWithEmptyList(string json)
    {
        using var directory = new TemporaryDirectory();
        var missing = WithResourceChanges(json, string.Empty);
        var withEmptyList = WithResourceChanges(json, $"\"{ResourceChanges}\":[]");
        var withNull = WithResourceChanges(json, $"\"{ResourceChanges}\":null");

        var expected = await CliProcess.RunAsync(["--hide-metadata", directory.Write("empty.json", withEmptyList)]);
        expected.ExitCode.Should().Be(0);

        (await CliProcess.RunAsync(["--hide-metadata", directory.Write("missing.json", missing)])).Should().Be(expected);
        (await CliProcess.RunAsync(["--hide-metadata", directory.Write("null.json", withNull)])).Should().Be(expected);
        (await CliProcess.RunAsync(["--hide-metadata"], missing)).Should().Be(expected);
        return expected.StandardOutput;
    }

    /// <summary>Replaces the <c>resource_changes</c> property of a plan, without changing the rest of its text.</summary>
    private static string WithResourceChanges(string json, string property)
    {
        var trimmed = json.TrimEnd();
        if (trimmed.Contains($"\"{ResourceChanges}\"", StringComparison.Ordinal))
        {
            var plan = JsonNode.Parse(trimmed)!.AsObject();
            plan.Remove(ResourceChanges);
            trimmed = plan.ToJsonString();
        }

        return property.Length == 0 ? trimmed : $"{trimmed[..^1]},{property}}}";
    }

    /// <summary>Checks the error for input that is not a plan.</summary>
    private static void AssertNotAPlan(CliResult result)
    {
        result.StandardError.TrimEnd().Should().Be(NotAPlan);
        result.StandardOutput.Should().BeEmpty();
        result.ExitCode.Should().Be(1);
    }
}
