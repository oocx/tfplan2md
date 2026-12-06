using System.IO;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// End-to-end tests for <c>--drift-ignore</c> and <c>--drift-ignore-file</c> (I10, I11, I12, I14).
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
/// </summary>
[NotInParallel("CLI")]
public class DriftIgnoreProgramTests
{
    /// <summary>
    /// A plan whose drift every rule of the specification's example file matches.
    /// </summary>
    internal static string DriftPlan() => PlanJson(
        [],
        [
            Res(["update"], "{\"size\":10}", "{\"size\":20}", "azuredevops_git_repository.api", "azuredevops_git_repository"),
            Res(["update"], "{\"repository\":[{\"branch_name\":\"refs/heads/main\"}]}", "{\"repository\":[{\"branch_name\":\"main\"}]}",
                "azuredevops_build_definition.ci", "azuredevops_build_definition"),
            Res(["update"], "{\"etag\":\"1\",\"tags\":{\"cost_center\":\"a\"}}", "{\"etag\":\"2\",\"tags\":{\"cost_center\":\"b\"}}",
                "azurerm_storage_account.main", "azurerm_storage_account")
        ]);

    private static string WriteTemp(string name, string content)
    {
        var path = ProgramMainTests.GetTempPath(name);
        File.WriteAllText(path, content);
        return path;
    }

    private static string OutputPath(string name)
    {
        var path = ProgramMainTests.GetTempPath(name);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return path;
    }

    [Test]
    public async Task Main_WithInvalidDriftIgnoreRule_ReturnsErrorAndWritesNoOutputFile()
    {
        var plan = WriteTemp("drift-ignore-invalid-rule-plan.json", DriftPlan());
        var output = OutputPath("drift-ignore-invalid-rule.md");

        var result = await ProgramMainTests.RunMainAsync([plan, "--drift-ignore", "azuredevops_git_repository", "--output", output]);

        result.ExitCode.Should().NotBe(0);
        result.StdErr.Should().Contain("Invalid --drift-ignore rule 'azuredevops_git_repository': expected <resource type>.<attribute path>");
        File.Exists(output).Should().BeFalse();
    }

    [Test]
    public async Task Main_WithMissingDriftIgnoreFile_ReturnsErrorAndWritesNoOutputFile()
    {
        var plan = WriteTemp("drift-ignore-missing-file-plan.json", DriftPlan());
        var output = OutputPath("drift-ignore-missing-file.md");

        var result = await ProgramMainTests.RunMainAsync([plan, "--drift-ignore-file", "no-such-drift-ignore.json", "--output", output]);

        result.ExitCode.Should().NotBe(0);
        result.StdErr.Should().Contain("Error: Drift ignore file 'no-such-drift-ignore.json' was not found.");
        File.Exists(output).Should().BeFalse();
    }

    [Test]
    public async Task Main_WithInvalidDriftIgnoreFile_ReturnsErrorAndWritesNoOutputFile()
    {
        var plan = WriteTemp("drift-ignore-invalid-file-plan.json", DriftPlan());
        var rules = WriteTemp("drift-ignore-invalid-file.json", "{\"rules\": [{\"rul\": \"a.b\"}]}");
        var output = OutputPath("drift-ignore-invalid-file.md");

        var result = await ProgramMainTests.RunMainAsync([plan, "--drift-ignore-file", rules, "--output", output]);

        result.ExitCode.Should().NotBe(0);
        result.StdErr.Should().Contain($"Error: Drift ignore file '{rules}': rules[0] has unknown property \"rul\"");
        File.Exists(output).Should().BeFalse();
    }

    [Test]
    public async Task Main_WithDriftIgnoreFile_MatchesEquivalentDriftIgnoreOptions()
    {
        var plan = WriteTemp("drift-ignore-equivalence-plan.json", DriftPlan());
        var rules = WriteTemp("drift-ignore-equivalence-rules.json", DriftIgnoreFileReaderTests.SpecExample);
        var fromFile = OutputPath("drift-ignore-from-file.md");
        var fromOptions = OutputPath("drift-ignore-from-options.md");

        var fileResult = await ProgramMainTests.RunMainAsync([plan, "--hide-metadata", "--drift-ignore-file", rules, "--output", fromFile]);
        var optionResult = await ProgramMainTests.RunMainAsync([
            plan, "--hide-metadata",
            "--drift-ignore", "azuredevops_git_repository.size",
            "--drift-ignore", "azuredevops_build_definition.repository[*].branch_name",
            "--drift-ignore", "*.etag",
            "--output", fromOptions]);

        fileResult.ExitCode.Should().Be(0);
        optionResult.ExitCode.Should().Be(0);
        var markdown = await File.ReadAllTextAsync(fromFile);
        markdown.Should().Be(await File.ReadAllTextAsync(fromOptions));
        markdown.Should().NotContain("<code>size</code>").And.NotContain("branch_name</code>:").And.NotContain("<code>etag</code>:");
        markdown.Should().Contain("<code>tags.cost_center</code>");
    }

    [Test]
    public void CreateDriftIgnoreRules_CliAndFileRules_CombinesInSpecOrder()
    {
        var first = WriteTemp("drift-ignore-order-1.json", "{\"rules\": [{\"rule\": \"b.y\"}, {\"rule\": \"*.etag\"}]}");
        var second = WriteTemp("drift-ignore-order-2.json", "{\"rules\": [{\"rule\": \"c.z\"}, {\"rule\": \"b.y\"}]}");
        var options = CliParser.Parse(["--drift-ignore-file", first, "--drift-ignore", "*.etag", "--drift-ignore-file", second, "--drift-ignore", "a.x", "plan.json"]);

        var rules = new CompositionRoot(options).CreateDriftIgnoreRules();

        rules.Rules.Select(rule => rule.Text).Should().Equal("*.etag", "a.x", "b.y", "c.z");
    }
}
