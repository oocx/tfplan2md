using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureDevOps;

/// <summary>
/// Secret-leak regression tests for Azure DevOps variable tables and variable summaries: <c>is_secret</c> and
/// <c>secret_value</c> on variable-group variables (D1), per-element sensitivity marks (D2) and sensitive variable names
/// in the summary (D3). A whole-set <c>"variable": true</c> mark keeps showing non-secret variables (Maintainer decision 2).
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
public class AzureDevOpsVariableSensitivityTests
{
    /// <summary>Provider name of the Azure DevOps provider.</summary>
    private const string AzdoProvider = "registry.terraform.io/microsoft/azuredevops";

    /// <summary>Masked placeholder for values and names with a Terraform sensitivity mark.</summary>
    private const string Sensitive = "`(sensitive)`";

    /// <summary>Masked placeholder for Azure DevOps secret variables.</summary>
    private const string Hidden = "`(sensitive / hidden)`";

    /// <summary>
    /// Verifies that a variable-group variable with <c>is_secret = true</c> never shows its <c>secret_value</c>, on
    /// create, update (added and modified secret) and delete, while non-secret variables of the whole-set-sensitive
    /// <c>variable</c> list stay visible.
    /// </summary>
    [Test]
    public void Build_VariableWithIsSecretAndSecretValue_DoesNotRenderSecretValue()
    {
        var markdown = RenderFile("azuredevops-variable-group-secret-value-plan.json");

        foreach (var name in new[] { "created", "updated", "deleted" })
        {
            var block = ResourceBlock(markdown, name);
            block.Should().NotContain("LEAK");
            block.Should().NotContain("secret_value");
            block.Should().NotContain("is_secret");
            block.Should().Contain(Hidden);
        }

        ResourceBlock(markdown, "created").Should().Contain("`plain-alpha`", "non-secret variables stay visible under a whole-set mark");
        ResourceBlock(markdown, "deleted").Should().Contain("`plain-alpha`", "non-secret variables stay visible under a whole-set mark");

        var updated = ResourceBlock(markdown, "updated");
        updated.Should().Contain("| ➕ | `api_key` | `(sensitive / hidden)` |");
        updated.Should().Contain("| 🔄 | `token` | `(sensitive / hidden)` |");
    }

    /// <summary>
    /// Verifies that a per-element sensitivity mark on a variable-group variable value masks that value on update and
    /// create, and that a large marked value is masked instead of being routed to an empty Large values section.
    /// </summary>
    [Test]
    public void Build_VariableValueMarkedSensitivePerElement_MasksValue()
    {
        var large = "LEAK_LARGE" + new string('x', 150);
        var before = VariableGroup(Variable("alpha", "plain-alpha"), Variable("dbpass", "LEAK_OLD"), Variable("big", "small"));
        var after = VariableGroup(Variable("alpha", "plain-alpha"), Variable("dbpass", "LEAK_NEW"), Variable("big", large));
        const string marks = """{"variable": [{}, {"value": true}, {"value": true}]}""";

        var update = Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], before, after, marks, marks));
        var create = Render(Plan("azuredevops_variable_group", AzdoProvider, ["create"], null, after, "false", marks));

        foreach (var markdown in new[] { update, create })
        {
            var block = ResourceBlock(markdown, "ex");
            block.Should().NotContain("LEAK");
            block.Should().Contain($"`dbpass` | {Sensitive}");
            block.Should().Contain($"`big` | {Sensitive}");
            block.Should().NotContain("see Large values");
        }

        ResourceBlock(update, "ex").Should().NotContain("plain-alpha", "unchanged variables are hidden on update");
        ResourceBlock(create, "ex").Should().Contain("`plain-alpha`");
    }

    /// <summary>
    /// Verifies that a per-element sensitivity mark on a build-definition variable value masks it, while the whole-set
    /// mark keeps non-secret variable values visible.
    /// </summary>
    [Test]
    public void Build_BuildDefinitionVariableValueMarkedSensitivePerElement_MasksValue()
    {
        var before = BuildDefinition(BuildVariable("ENV", "prod"), BuildVariable("DB_PASS", "LEAK_OLD"));
        var after = BuildDefinition(BuildVariable("ENV", "prod-new"), BuildVariable("DB_PASS", "LEAK_NEW"));
        const string marks = """{"variable": [{}, {"value": true}]}""";

        var block = ResourceBlock(
            Render(Plan("azuredevops_build_definition", AzdoProvider, ["update"], before, after, marks, marks)),
            "ex");

        block.Should().NotContain("LEAK");
        block.Should().Contain($"DB_PASS` | {Sensitive}");
        block.Should().Contain("ENV`", "the changed unmarked variable stays visible");
    }

    /// <summary>
    /// Verifies that a whole-set <c>"variable": true</c> mark on a build definition keeps showing the names and values of
    /// non-secret variables (Maintainer decision 2).
    /// </summary>
    [Test]
    public void Build_BuildDefinitionWholeSetSensitive_ShowsNonSecretVariables()
    {
        var after = BuildDefinition(BuildVariable("ENV", "prod-visible"));

        var block = ResourceBlock(
            Render(Plan("azuredevops_build_definition", AzdoProvider, ["create"], null, after, "false", """{"variable": true}""")),
            "ex");

        block.Should().Contain("ENV`");
        block.Should().Contain("prod-visible");
    }

    /// <summary>
    /// Verifies that a variable name with a per-element sensitivity mark appears in neither the summary nor the
    /// variables table of a build definition and a variable group.
    /// </summary>
    [Test]
    public void Build_VariableNameMarkedSensitive_SummaryDoesNotContainName()
    {
        const string marks = """{"variable": [{}, {"name": true}]}""";
        var bdBefore = BuildDefinition(BuildVariable("ENV", "prod"), BuildVariable("LEAKNAME_OLD", "x"));
        var bdAfter = BuildDefinition(BuildVariable("ENV", "prod"), BuildVariable("LEAKNAME_NEW", "y"));
        var vgBefore = VariableGroup(Variable("alpha", "a"), Variable("LEAKNAME_OLD", "x"));
        var vgAfter = VariableGroup(Variable("alpha", "a"), Variable("LEAKNAME_NEW", "y"));

        var buildDefinition = ResourceBlock(
            Render(Plan("azuredevops_build_definition", AzdoProvider, ["update"], bdBefore, bdAfter, marks, marks)),
            "ex");
        var variableGroup = ResourceBlock(
            Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], vgBefore, vgAfter, marks, marks)),
            "ex");

        foreach (var block in new[] { buildDefinition, variableGroup })
        {
            block.Should().NotContain("LEAKNAME");
            SummaryLine(block).Should().Contain("variable <code>(sensitive)</code>");
            block.Should().Contain($"| {Sensitive} |");
        }
    }

    /// <summary>
    /// Verifies that a name marked sensitive only in <c>before_sensitive</c> stays masked in the summary and the table
    /// when the variable keeps its name and changes its value (code review round 3, blocker 1).
    /// </summary>
    [Test]
    public void Build_VariableNameMarkedBeforeOnly_SummaryDoesNotContainName()
    {
        const string beforeMarks = """{"variable": [{}, {"name": true}]}""";
        var bdBefore = BuildDefinition(BuildVariable("ENV", "prod"), BuildVariable("LEAKNAME_KEPT", "x"));
        var bdAfter = BuildDefinition(BuildVariable("ENV", "prod"), BuildVariable("LEAKNAME_KEPT", "y"));
        var vgBefore = VariableGroup(Variable("alpha", "a"), Variable("LEAKNAME_KEPT", "x"));
        var vgAfter = VariableGroup(Variable("alpha", "a"), Variable("LEAKNAME_KEPT", "y"));

        var buildDefinition = ResourceBlock(
            Render(Plan("azuredevops_build_definition", AzdoProvider, ["update"], bdBefore, bdAfter, beforeMarks, "{}")),
            "ex");
        var variableGroup = ResourceBlock(
            Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], vgBefore, vgAfter, beforeMarks, "{}")),
            "ex");

        foreach (var block in new[] { buildDefinition, variableGroup })
        {
            block.Should().NotContain("LEAKNAME");
            block.Should().Contain("(sensitive)");
        }
    }

    /// <summary>
    /// Verifies that a whole-resource sensitivity mark (<c>true</c>) masks every variable name and value of an updated
    /// build definition and variable group, in the summary and the tables (code review round 3, blocker 1).
    /// </summary>
    [Test]
    public void Build_WholeResourceSensitive_MasksVariableNamesAndValues()
    {
        var bdBefore = BuildDefinition(BuildVariable("LEAKNAME_A", "LEAKVALUE_OLD"));
        var bdAfter = BuildDefinition(BuildVariable("LEAKNAME_A", "LEAKVALUE_NEW"), BuildVariable("LEAKNAME_B", "LEAKVALUE_B"));
        var vgBefore = VariableGroup(Variable("LEAKNAME_A", "LEAKVALUE_OLD"));
        var vgAfter = VariableGroup(Variable("LEAKNAME_A", "LEAKVALUE_NEW"), Variable("LEAKNAME_B", "LEAKVALUE_B"));

        var buildDefinition = ResourceBlock(
            Render(Plan("azuredevops_build_definition", AzdoProvider, ["update"], bdBefore, bdAfter, "true", "true")),
            "ex");
        var variableGroup = ResourceBlock(
            Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], vgBefore, vgAfter, "true", "true")),
            "ex");

        foreach (var block in new[] { buildDefinition, variableGroup })
        {
            block.Should().NotContain("LEAK");
            block.Should().Contain("#### Variables", "the variables table stays");
            block.Should().Contain("(sensitive)");
        }
    }

    /// <summary>
    /// Verifies that an unchanged variable whose value and name are marked only in <c>before_sensitive</c> stays masked
    /// under <c>--show-unchanged-values</c> (code review round 3, blocker 2).
    /// </summary>
    [Test]
    public void Build_UnchangedVariableMarkedBeforeOnly_ShowUnchangedValuesMasksValue()
    {
        const string beforeMarks = """{"variable": [{}, {"name": true, "value": true}]}""";
        var bdBefore = BuildDefinition(BuildVariable("ENV", "prod"), BuildVariable("LEAKNAME_SAME", "LEAKVALUE_SAME"));
        var bdAfter = BuildDefinition(BuildVariable("ENV", "prod-new"), BuildVariable("LEAKNAME_SAME", "LEAKVALUE_SAME"));
        var vgBefore = VariableGroup(Variable("alpha", "a"), Variable("LEAKNAME_SAME", "LEAKVALUE_SAME"));
        var vgAfter = VariableGroup(Variable("alpha", "b"), Variable("LEAKNAME_SAME", "LEAKVALUE_SAME"));

        var buildDefinition = ResourceBlock(
            Render(Plan("azuredevops_build_definition", AzdoProvider, ["update"], bdBefore, bdAfter, beforeMarks, "{}"), "--show-unchanged-values"),
            "ex");
        var variableGroup = ResourceBlock(
            Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], vgBefore, vgAfter, beforeMarks, "{}"), "--show-unchanged-values"),
            "ex");

        foreach (var block in new[] { buildDefinition, variableGroup })
        {
            block.Should().NotContain("LEAK");
            block.Should().Contain($"| {Sensitive} | {Sensitive} |", "the unchanged variable row is shown with masked name and value");
        }
    }

    /// <summary>
    /// Verifies that an uncolumned variable attribute marked on one side only is masked on both sides and does not turn
    /// an unchanged variable into a modified one (code review round 3, major 1).
    /// </summary>
    [Test]
    public void Build_ExtraAttributeMarkedOneSide_MasksBothSidesAndKeepsUnchanged()
    {
        const string beforeMarks = """{"variable": [{}, {"note": true}]}""";
        var before = VariableGroup(Variable("alpha", "a"), VariableWithNote("beta", "b", "LEAKNOTE"));
        var after = VariableGroup(Variable("alpha", "changed"), VariableWithNote("beta", "b", "LEAKNOTE"));

        var markdown = Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], before, after, beforeMarks, "{}"), "--show-unchanged-values");
        var block = ResourceBlock(markdown, "ex");

        block.Should().NotContain("LEAKNOTE");
        block.Split('\n').Should().Contain(line => line.Contains("`beta`", StringComparison.Ordinal) && line.StartsWith("| ⏺️", StringComparison.Ordinal), "the variable is unchanged");
    }

    /// <summary>
    /// Verifies that a change of an uncolumned variable attribute marked on both sides still shows the variable as
    /// modified, with the attribute masked (code review round 3, major 1).
    /// </summary>
    [Test]
    public void Build_ExtraAttributeMarkedBothSidesChanged_ShowsModifiedRow()
    {
        const string marks = """{"variable": [{}, {"note": true}]}""";
        var before = VariableGroup(Variable("alpha", "a"), VariableWithNote("beta", "b", "LEAKNOTE_OLD"));
        var after = VariableGroup(Variable("alpha", "a"), VariableWithNote("beta", "b", "LEAKNOTE_NEW"));

        var block = ResourceBlock(Render(Plan("azuredevops_variable_group", AzdoProvider, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAKNOTE");
        block.Split('\n').Should().Contain(line => line.Contains("`beta`", StringComparison.Ordinal) && line.StartsWith("| 🔄", StringComparison.Ordinal), "the variable changed");
    }

    /// <summary>
    /// Builds a variable-group variable JSON object with an uncolumned <c>note</c> attribute.
    /// </summary>
    private static string VariableWithNote(string name, string value, string note)
        => $$"""{"name": "{{name}}", "value": "{{value}}", "secret_value": "", "is_secret": false, "content_type": "", "enabled": false, "expires": "", "note": "{{note}}"}""";

    /// <summary>
    /// Builds a variable-group variable JSON object.
    /// </summary>
    private static string Variable(string name, string value)
        => $$"""{"name": "{{name}}", "value": "{{value}}", "secret_value": "", "is_secret": false, "content_type": "", "enabled": false, "expires": ""}""";

    /// <summary>
    /// Builds a variable-group state JSON object.
    /// </summary>
    private static string VariableGroup(params string[] variables)
        => $$"""{"name": "vg", "project_id": "p", "description": "", "allow_access": false, "key_vault": [], "variable": [{{string.Join(", ", variables)}}]}""";

    /// <summary>
    /// Builds a build-definition variable JSON object.
    /// </summary>
    private static string BuildVariable(string name, string value)
        => $$"""{"name": "{{name}}", "value": "{{value}}", "secret_value": "", "is_secret": false, "allow_override": true}""";

    /// <summary>
    /// Builds a build-definition state JSON object.
    /// </summary>
    private static string BuildDefinition(params string[] variables)
        => $$"""{"name": "bd", "path": "\\", "project_id": "p", "agent_pool_name": "Azure Pipelines", "ci_trigger": [], "repository": [{"repo_id": "r", "repo_type": "TfsGit", "yml_path": "a.yml", "branch_name": "main"}], "variable": [{{string.Join(", ", variables)}}]}""";
}
