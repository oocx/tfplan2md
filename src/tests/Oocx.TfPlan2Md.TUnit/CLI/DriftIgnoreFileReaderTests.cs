using System.IO;
using System.Text;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Tests reading drift ignore rules files (I11, I13, I14).
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3).
/// </summary>
public class DriftIgnoreFileReaderTests
{
    /// <summary>
    /// The example rules file of the specification.
    /// </summary>
    internal const string SpecExample = """
        {
          "rules": [
            {
              "rule": "azuredevops_git_repository.size",
              "reason": "Repository size changes on every refresh."
            },
            {
              "rule": "azuredevops_build_definition.repository[*].branch_name",
              "reason": "azuredevops provider 1.16 trims the refs/heads/ prefix."
            },
            { "rule": "*.etag" }
          ]
        }
        """;

    private static string Write(string content, string? name = null, bool withBom = false)
    {
        var path = ProgramMainTests.GetTempPath(name ?? $"drift-ignore-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content, new UTF8Encoding(withBom));
        return path;
    }

    private static string ReadError(string content)
    {
        var path = Write(content);
        var read = () => DriftIgnoreFileReader.Read(path);
        var message = read.Should().Throw<DriftIgnoreFileException>().Which.Message;
        message.Should().StartWith($"Drift ignore file '{path}'");
        return message[$"Drift ignore file '{path}'".Length..];
    }

    [Test]
    public void Read_SpecExampleFile_ReturnsThreeRulesInOrder()
    {
        var rules = DriftIgnoreFileReader.Read(Write(SpecExample));

        rules.Select(rule => rule.Text).Should().Equal(
            "azuredevops_git_repository.size",
            "azuredevops_build_definition.repository[*].branch_name",
            "*.etag");
    }

    [Test]
    public void Read_EmptyRulesArray_ReturnsNoRules()
    {
        DriftIgnoreFileReader.Read(Write("{\"rules\": []}")).Should().BeEmpty();
    }

    [Test]
    public void Read_FileWithBom_Parses()
    {
        DriftIgnoreFileReader.Read(Write("{\"rules\": [{\"rule\": \"*.etag\"}]}", withBom: true))
            .Select(rule => rule.Text).Should().Equal("*.etag");
    }

    [Test]
    public void Read_MissingFile_ThrowsNotFound()
    {
        var path = ProgramMainTests.GetTempPath("drift-ignore-does-not-exist.json");
        var read = () => DriftIgnoreFileReader.Read(path);

        read.Should().Throw<DriftIgnoreFileException>().WithMessage($"Drift ignore file '{path}' was not found.");
    }

    [Test]
    public void Read_InvalidJson_ThrowsWithOneBasedLineAndPosition()
    {
        ReadError("{\n  \"rules\": [\n    { \"rule\": \"a.b\" }\n    { \"rule\": \"c.d\" }\n  ]\n}")
            .Should().StartWith(" is not valid JSON: line 4, position 5: ");
    }

    [Test]
    public void Read_TopLevelNotObject_Throws()
    {
        ReadError("[]").Should().Be(": the top level must be an object with a \"rules\" array.");
    }

    [Test]
    public void Read_RulesMissing_Throws()
    {
        ReadError("{}").Should().Be(": the top level is missing the required property \"rules\".");
    }

    [Test]
    public void Read_RulesNotArray_Throws()
    {
        ReadError("{\"rules\": {}}").Should().Be(": \"rules\" must be an array.");
    }

    [Test]
    public void Read_EntryNotObject_ThrowsWithIndex()
    {
        ReadError("{\"rules\": [{\"rule\": \"a.b\"}, \"c.d\"]}").Should().Be(": rules[1] must be an object.");
    }

    [Test]
    public void Read_RuleMissing_ThrowsWithIndex()
    {
        ReadError("{\"rules\": [{\"rule\": \"a.b\"}, {\"rule\": \"c.d\"}, {\"reason\": \"x\"}]}")
            .Should().Be(": rules[2] is missing the required property \"rule\".");
    }

    [Test]
    public void Read_RuleEmpty_ThrowsWithIndex()
    {
        ReadError("{\"rules\": [{\"rule\": \"\"}]}").Should().Be(": rules[0]: \"rule\" must not be empty.");
    }

    [Test]
    public void Read_RuleNotString_ThrowsWithIndex()
    {
        ReadError("{\"rules\": [{\"rule\": 3}]}").Should().Be(": rules[0]: \"rule\" must be a string.");
    }

    [Test]
    public void Read_ReasonNotString_ThrowsWithIndex()
    {
        ReadError("{\"rules\": [{\"rule\": \"a.b\", \"reason\": [\"x\"]}]}").Should().Be(": rules[0]: \"reason\" must be a string.");
    }

    [Test]
    public void Read_UnknownTopLevelProperty_Throws()
    {
        ReadError("{\"rules\": [], \"version\": 1}").Should().Be(": unknown property \"version\" at the top level; expected \"rules\".");
    }

    [Test]
    public void Read_UnknownEntryProperty_Throws()
    {
        ReadError("{\"rules\": [{\"rul\": \"a.b\"}]}").Should().Be(": rules[0] has unknown property \"rul\"; expected \"rule\" or \"reason\".");
    }

    [Test]
    public void Read_InvalidRuleInFile_ThrowsWithIndexAndForm()
    {
        ReadError("{\"rules\": [{\"rule\": \"a.b\"}, {\"rule\": \"azuredevops_git_repository\"}]}").Should().Be(
            ": rules[1]: invalid rule 'azuredevops_git_repository': expected <resource type>.<attribute path>, for example azuredevops_git_repository.size");
    }
}
