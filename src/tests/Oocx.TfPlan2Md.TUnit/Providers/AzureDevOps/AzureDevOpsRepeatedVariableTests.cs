using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureDevOps;

/// <summary>
/// Tests for variable groups and build definitions with several variables of one name, which ended the run before.
/// Related issue: docs/issues/174-json-text-leak-and-duplicate-variables/analysis.md.
/// </summary>
public class AzureDevOpsRepeatedVariableTests
{
    /// <summary>Resource type of a variable group.</summary>
    private const string Group = "azuredevops_variable_group";

    /// <summary>Resource type of a build definition.</summary>
    private const string Build = "azuredevops_build_definition";

    /// <summary>
    /// Verifies that the unchanged variable is paired with its equal, and that the old secret of the other one is hidden.
    /// </summary>
    /// <param name="type">The resource type.</param>
    [Test]
    [Arguments(Group)]
    [Arguments(Build)]
    public void Render_SecretAndPublicWithSameName_PairsEqualVariables(string type)
    {
        var block = Update(type, [Variable("dup", "LEAK_OLD", true), Variable("dup", "OPEN-x")], [Variable("dup", "OPEN-new"), Variable("dup", "OPEN-x")]);

        block.Should().NotContain("LEAK").And.NotContain("OPEN-x");
        Rows(block, "dup").Should().ContainSingle().Which.Should().Contain("🔄").And.Contain("(sensitive / hidden)").And.Contain("OPEN-new");
    }

    /// <summary>
    /// Verifies that variables that differ only in case each keep their own row.
    /// </summary>
    /// <param name="type">The resource type.</param>
    [Test]
    [Arguments(Group)]
    [Arguments(Build)]
    public void Render_NamesThatDifferInCase_PairsExactNames(string type)
    {
        var block = Update(type, [Variable("Dup", "upper-1"), Variable("dup", "lower-1")], [Variable("dup", "lower-2"), Variable("Dup", "upper-2")]);

        Rows(block, "Dup").Should().ContainSingle().Which.Should().Contain("upper-1").And.Contain("upper-2").And.NotContain("lower");
        Rows(block, "dup").Should().ContainSingle().Which.Should().Contain("lower-1").And.Contain("lower-2").And.NotContain("upper");
    }

    /// <summary>
    /// Verifies that one variable more or fewer of a name is an added or removed row.
    /// </summary>
    /// <param name="type">The resource type.</param>
    [Test]
    [Arguments(Group)]
    [Arguments(Build)]
    public void Render_NumberOfVariablesWithOneNameChanges_ShowsAddedOrRemovedRow(string type)
    {
        string[] one = [Variable("dup", "same")];
        string[] two = [Variable("dup", "extra"), Variable("dup", "same")];

        Rows(Update(type, one, two), "dup").Should().ContainSingle().Which.Should().Contain("➕").And.Contain("extra");
        Rows(Update(type, two, one), "dup").Should().ContainSingle().Which.Should().Contain("❌").And.Contain("extra");
    }

    /// <summary>
    /// Verifies that the summary line counts every variable of a list with a mark, like the table.
    /// </summary>
    /// <param name="type">The resource type.</param>
    [Test]
    [Arguments(Group)]
    [Arguments(Build)]
    public void Render_ListWithMark_SummaryNamesEveryChangedVariable(string type)
    {
        var block = Update(
            type,
            [Variable("dup", "a-1"), Variable("dup", "b-1")],
            [Variable("dup", "a-2"), Variable("dup", "b-2"), Variable("dup", "c")],
            """{"variable": true}""");

        var summary = SummaryLine(block);
        summary.Split("variable <code>dup</code>").Should().HaveCount(4, "two variables changed and one was added");
        summary.Should().Contain("➕");
        Rows(block, "dup").Should().HaveCount(3);
    }

    /// <summary>
    /// Verifies that unchanged variables with the same name each keep their row when unchanged values are shown.
    /// </summary>
    /// <param name="type">The resource type.</param>
    [Test]
    [Arguments(Group)]
    [Arguments(Build)]
    public void Render_ShowUnchangedValues_ShowsEveryVariable(string type)
    {
        string[] variables = [Variable("dup", "one"), Variable("dup", "two"), Variable("DUP", "three")];

        var block = Update(type, variables, [.. variables, Variable("new", "x")], "{}", "--show-unchanged-values");

        Rows(block, "dup").Should().HaveCount(2);
        Rows(block, "DUP").Should().ContainSingle();
    }

    /// <summary>
    /// Renders an update of the variables and returns the block of the resource.
    /// </summary>
    private static string Update(string type, string[] before, string[] after, string marks = "{}", params string[] extraArgs)
        => ResourceBlock(Render(Plan(type, "registry.terraform.io/microsoft/azuredevops", ["update"], State(before), State(after), marks, marks), extraArgs), "ex");

    /// <summary>
    /// Returns the table rows of the variables with exactly this name, without the markup of the differences and icons.
    /// </summary>
    private static List<string> Rows(string block, string name)
        => Regex.Replace(block, "<[^>]+>|🆔\u00a0", string.Empty, RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(7.5))
            .Split('\n')
            .Where(line => line.StartsWith('|') && line.Contains($"| `{name}` |", StringComparison.Ordinal))
            .ToList();

    /// <summary>
    /// Returns the state of a resource with variables.
    /// </summary>
    private static string State(string[] variables) => $$"""{"name": "example", "variable": [{{string.Join(", ", variables)}}]}""";

    /// <summary>
    /// Returns one variable.
    /// </summary>
    private static string Variable(string name, string value, bool isSecret = false)
        => $$"""{"name": "{{name}}", "value": "{{value}}", "is_secret": {{(isSecret ? "true" : "false")}}}""";
}
