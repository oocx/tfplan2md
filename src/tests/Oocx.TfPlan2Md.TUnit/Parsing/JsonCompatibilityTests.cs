using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Tests.CLI;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Parsing;

/// <summary>
/// Compares how plans and principal mapping files are accepted and rejected with the results recorded from 1.54.1.
/// Related feature: docs/features/170-reduce-binary-size/specification.md (Accepted and rejected input, Error messages).
/// </summary>
public class JsonCompatibilityTests
{
    /// <summary>A plan whose report shows the name of one mapped principal.</summary>
    private const string MappingPlan = """
        {"format_version":"1.2","terraform_version":"1.14.0","resource_changes":[{"address":"azurerm_role_assignment.a","mode":"managed","type":"azurerm_role_assignment","name":"a","provider_name":"registry.terraform.io/hashicorp/azurerm","change":{"actions":["create"],"before":null,"after":{"principal_id":"11111111-1111-1111-1111-111111111111","role_definition_name":"Reader","scope":"/subscriptions/a"}}}]}
        """;

    /// <summary>Path, line and byte position of the exception equal the recorded ones.</summary>
    [Test]
    [MethodDataSource(typeof(JsonCompatibilityCase), nameof(JsonCompatibilityCase.Plans))]
    public void Parse_CompatibilityCase_MatchesRecordedResult(JsonCompatibilityCase testCase)
    {
        // A file is read without its byte order mark.
        var json = testCase.Input.TrimStart('\uFEFF');
        var parse = () => new TerraformPlanParser().Parse(json);

        if (testCase.StandardError.StartsWith("Error: ", StringComparison.Ordinal))
        {
            var exception = parse.Should().Throw<TerraformPlanParseException>().Which;
            AssertPosition(exception.InnerException as JsonException, testCase);
        }
        else
        {
            parse.Should().NotThrow();
        }
    }

    /// <summary>The command prints the recorded message, or the report of the equivalent input.</summary>
    [Test]
    [MethodDataSource(typeof(JsonCompatibilityCase), nameof(JsonCompatibilityCase.Plans))]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    public async Task Run_CompatibilityCase_WritesRecordedResult(JsonCompatibilityCase testCase, CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();

        var result = await CliProcess.RunAsync([.. InProcessCli.ReportOptions, directory.Write("plan.json", testCase.Input)], null, cancellationToken);

        result.StandardError.TrimEnd().Should().Be(testCase.StandardError.TrimEnd());
        result.ExitCode.Should().Be(testCase.ExitCode);
        if (testCase.ExitCode != 0)
        {
            result.StandardOutput.Should().BeEmpty();
        }

        if (testCase.EquivalentTo is not null)
        {
            var expected = InProcessCli.CreateReport(directory, directory.Write("equivalent.json", testCase.EquivalentTo));
            result.StandardOutput.Should().Be(expected + Environment.NewLine);
        }
    }

    /// <summary>Path, line and byte position of a mapping file exception equal the recorded ones.</summary>
    [Test]
    [MethodDataSource(typeof(JsonCompatibilityCase), nameof(JsonCompatibilityCase.Mappings))]
    public void TryParse_MappingCompatibilityCase_MatchesRecordedResult(JsonCompatibilityCase testCase)
    {
        var content = testCase.Input.TrimStart('\uFEFF');
        AzureMappingFileResult? result = null;
        JsonException? exception = null;
        try
        {
            result = AzureMappingFileParser.TryParse(content, null);
        }
        catch (JsonException ex)
        {
            exception = ex;
        }
        catch (NullReferenceException)
        {
            testCase.StandardError.Should().EndWith("Arg_NullReferenceException");
            return;
        }

        AssertPosition(exception, testCase);
        (result is null).Should().Be(testCase.StandardError.Length > 0);
    }

    /// <summary>The command prints the recorded warning and debug details for a mapping file.</summary>
    [Test]
    [MethodDataSource(typeof(JsonCompatibilityCase), nameof(JsonCompatibilityCase.Mappings))]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    public async Task Run_MappingCompatibilityCase_WritesRecordedWarningAndDebugDetails(JsonCompatibilityCase testCase, CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        var plan = directory.Write("plan.json", MappingPlan);
        var mapping = directory.Write("mapping.json", testCase.Input);

        var result = await CliProcess.RunAsync([.. InProcessCli.ReportOptions, "--debug", "-p", mapping, plan], null, cancellationToken);

        result.ExitCode.Should().Be(0);
        result.StandardError.TrimEnd().Replace(mapping, "mapping.json", StringComparison.Ordinal).Should().Be(testCase.StandardError.TrimEnd());
        var output = result.StandardOutput.Replace(mapping, "mapping.json", StringComparison.Ordinal);
        foreach (var line in testCase.DebugDetails!)
        {
            output.Should().Contain(line);
        }

        if (testCase.EquivalentTo is not null)
        {
            var equivalent = directory.Write("equivalent.json", testCase.EquivalentTo);
            var expected = InProcessCli.CreateReport(directory, "--debug", "-p", equivalent, plan);
            output.Should().Be(expected.Replace(equivalent, "mapping.json", StringComparison.Ordinal) + Environment.NewLine);
        }
    }

    /// <summary>Compares the position of an exception with the recorded one.</summary>
    private static void AssertPosition(JsonException? exception, JsonCompatibilityCase testCase)
    {
        if (testCase.GetRecordedPosition() is { } expected)
        {
            exception.Should().NotBeNull();
            (exception!.Path!, exception.LineNumber!.Value, exception.BytePositionInLine!.Value).Should().Be(expected);
        }
    }
}
