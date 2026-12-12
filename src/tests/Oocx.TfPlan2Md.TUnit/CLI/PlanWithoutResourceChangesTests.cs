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
    public void Run_PlanFileWithoutResourceChanges_EqualsPlanWithEmptyList(string fileName)
    {
        var report = AssertEqualsPlanWithEmptyList(File.ReadAllText(Path.Combine("TestData", fileName)));

        report.Should().Contain("## \U0001F4E4\u00A0Outputs");
    }

    [Test]
    public void Run_NoChangePlan_EqualsPlanWithEmptyList()
    {
        var report = AssertEqualsPlanWithEmptyList(NoChangePlan);

        report.Should().Contain("No changes");
    }

    /// <summary>
    /// Standard input needs a process of its own. It only replaces the source of the text, so one plan is enough.
    /// </summary>
    [Test]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    [Arguments("")]
    [Arguments("\"resource_changes\":null")]
    [Arguments("\"resource_changes\":[]")]
    public async Task Run_NoChangePlanFromStandardInput_EqualsPlanFileWithEmptyList(string property, CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        var expected = InProcessCli.CreateReport(directory, directory.Write("empty.json", WithResourceChanges(NoChangePlan, $"\"{ResourceChanges}\":[]")));

        var result = await CliProcess.RunAsync(InProcessCli.ReportOptions, WithResourceChanges(NoChangePlan, property), cancellationToken);

        result.Should().Be(new CliResult(0, expected + Environment.NewLine, string.Empty));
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
    public void Run_PlanWithOneSection_EqualsPlanWithEmptyList(string section)
    {
        AssertEqualsPlanWithEmptyList($$"""{"format_version":"1.2","terraform_version":"1.14.0",{{section}}}""");
    }

    [Test]
    public void Run_ErroredPlanWithoutResourceChanges_ShowsWarning()
    {
        var report = AssertEqualsPlanWithEmptyList(
            """{"format_version":"1.2","terraform_version":"1.14.0","planned_values":{"root_module":{}},"errored":true}""");

        report.Should().Contain("**Plan errored**");
    }

    /// <summary>JSON that is not a plan gives one clear error and leaves existing output files as they are.</summary>
    [Test]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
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
    public async Task Run_NotAPlan_WritesErrorAndLeavesOutputFilesUntouched(string json, CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        var report = directory.Write("report.md", "old report");
        var guids = directory.Write("guids.json", "old guids");

        AssertNotAPlan(await CliProcess.RunAsync(["--output", report, "--unresolved-guids", guids, directory.Write("input.json", json)], null, cancellationToken));

        (await File.ReadAllTextAsync(report, cancellationToken)).Should().Be("old report");
        (await File.ReadAllTextAsync(guids, cancellationToken)).Should().Be("old guids");
    }

    /// <summary>Standard input gives the same error as a file.</summary>
    [Test]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    [Arguments("""{"version":4,"terraform_version":"1.14.0","serial":1,"lineage":"a","outputs":{},"resources":[]}""")]
    [Arguments("""{"format_version":"1.2","terraform_version":"1.14.0","resource_changes":null,"planned_values":null}""")]
    public async Task Run_NotAPlanFromStandardInput_WritesError(string json, CancellationToken cancellationToken)
    {
        AssertNotAPlan(await CliProcess.RunAsync([], json, cancellationToken));
    }

    /// <summary>A value of the wrong type is not a missing list.</summary>
    [Test]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    public async Task Run_ResourceChangesOfWrongType_WritesTypeError(CancellationToken cancellationToken)
    {
        var result = await CliProcess.RunAsync([], """{"resource_changes":{}}""", cancellationToken);

        result.ExitCode.Should().Be(1);
        result.StandardOutput.Should().BeEmpty();
        result.StandardError.Should().Contain("DeserializeUnableToConvertValue").And.Contain("Path: $.resource_changes |");
    }

    /// <summary>A change without actions could hide a real change, so it stays an error.</summary>
    [Test]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    public async Task Run_ResourceChangeWithoutActions_FailsWithoutReport(CancellationToken cancellationToken)
    {
        var result = await CliProcess.RunAsync(
            [],
            """{"format_version":"1.2","terraform_version":"1.14.0","planned_values":{},"resource_changes":[{"address":"a.b","mode":"managed","type":"a","name":"b","provider_name":"p","change":{}}]}""",
            cancellationToken);

        result.ExitCode.Should().Be(1);
        result.StandardOutput.Should().BeEmpty();
        result.StandardError.Should().NotBeEmpty();
    }

    /// <summary>
    /// Compares the report of a plan file without a list, with the list <c>null</c> and with an empty list.
    /// </summary>
    /// <returns>The report.</returns>
    private static string AssertEqualsPlanWithEmptyList(string json)
    {
        using var directory = new TemporaryDirectory();

        var expected = InProcessCli.CreateReport(directory, directory.Write("empty.json", WithResourceChanges(json, $"\"{ResourceChanges}\":[]")));

        InProcessCli.CreateReport(directory, directory.Write("missing.json", WithResourceChanges(json, string.Empty))).Should().Be(expected);
        InProcessCli.CreateReport(directory, directory.Write("null.json", WithResourceChanges(json, $"\"{ResourceChanges}\":null"))).Should().Be(expected);
        return expected;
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
