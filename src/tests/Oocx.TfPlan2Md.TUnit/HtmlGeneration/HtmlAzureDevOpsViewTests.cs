using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Behaviour of the Azure DevOps HTML views that the snapshots do not cover.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.4).
/// </summary>
public class HtmlAzureDevOpsViewTests
{
    /// <summary>A plain value that is long enough to be shown below the table.</summary>
    private static readonly string LargeValue = new('x', 200);

    /// <summary>
    /// A large plain variable that takes the position a secret variable had before does not stop the report: the generic
    /// secret rule reads positions, the variable table reads names.
    /// </summary>
    [Test]
    public void ReorderedLargeVariable_IsShown()
    {
        var html = Render(
            "azuredevops_variable_group",
            """
            "actions": ["update"],
            "before": { "name": "vg", "variable": [
              { "name": "secret", "value": "SENTINEL-171-hidden", "is_secret": true },
              { "name": "plain", "value": "short", "is_secret": false } ] },
            "after": { "name": "vg", "variable": [
              { "name": "plain", "value": "LARGE", "is_secret": false },
              { "name": "secret", "value": "SENTINEL-171-hidden", "is_secret": true } ] }
            """.Replace("LARGE", LargeValue, StringComparison.Ordinal));

        html.Should().Contain(LargeValue).And.NotContain("SENTINEL-171");
    }

    /// <summary>
    /// Verifies that each variable has its own row when a name occurs more than once, also in another case, and that only
    /// the secret one is hidden (docs/issues/174-json-text-leak-and-duplicate-variables).
    /// </summary>
    [Test]
    public void VariablesWithTheSameName_HaveTheirOwnRows()
    {
        foreach (var type in new[] { "azuredevops_variable_group", "azuredevops_build_definition" })
        {
            var html = Render(
                type,
                """
                "actions": ["update"],
                "before": { "name": "vg", "variable": [
                  { "name": "dup", "value": "SENTINEL-174-old", "is_secret": true },
                  { "name": "DUP", "value": "OPEN-174-old", "is_secret": false } ] },
                "after": { "name": "vg", "variable": [
                  { "name": "dup", "value": "SENTINEL-174-new", "is_secret": true },
                  { "name": "DUP", "value": "OPEN-174-new", "is_secret": false },
                  { "name": "dup", "value": "OPEN-174-added", "is_secret": false } ] },
                "before_sensitive": {}, "after_sensitive": {}
                """);

            html.Should().NotContain("SENTINEL-174", because: type)
                .And.Contain("OPEN-174-old", because: type).And.Contain("OPEN-174-new", because: type).And.Contain("OPEN-174-added", because: type);
            html[html.IndexOf("<article", StringComparison.Ordinal)..].Split("<th scope=\"row\">").Should().HaveCount(4, because: "each of the three variables has a row");
        }
    }

    /// <summary>
    /// Verifies that a value that is known only after apply is not shown as removed or missing when the name of its variable
    /// occurs more than once, whether or not another variable of that name is secret (review #15).
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="secret">Whether the other variable is secret.</param>
    /// <param name="isUpdate">Whether the resource is updated instead of created.</param>
    [Test]
    [MatrixDataSource]
    public void UnknownValueOfRepeatedName_IsNotShownAsRemoved(
        [Matrix("azuredevops_variable_group", "azuredevops_build_definition")] string type,
        [Matrix(true, false)] bool secret,
        [Matrix(true, false)] bool isUpdate)
    {
        var flag = secret ? "true" : "false";
        var before = $$"""{ "name": "vg", "variable": [ { "name": "dup", "value": "SENTINEL-15", "is_secret": {{flag}} }, { "name": "dup", "value": "OPEN-15-old", "is_secret": false } ] }""";
        var html = Render(
            type,
            $$"""
            "actions": ["{{(isUpdate ? "update" : "create")}}"],
            "before": {{(isUpdate ? before : "null")}},
            "after": { "name": "vg", "variable": [
              { "name": "dup", "value": "SENTINEL-15", "is_secret": {{flag}} },
              { "name": "dup", "is_secret": false } ] },
            "after_unknown": { "variable": [ {}, { "value": true } ] },
            "before_sensitive": {}, "after_sensitive": {}
            """);

        var article = html[html.IndexOf("<article", StringComparison.Ordinal)..];
        if (secret)
        {
            article.Should().NotContain("SENTINEL-15");
        }

        if (!isUpdate)
        {
            // A new resource lists no unknown values, so the variables keep their own table.
            article.Should().Contain("dup").And.NotContain("variable[", because: "no variable is left to the generic table");
            return;
        }

        article.Should().Contain("variable[1].value", because: "the generic table shows which variable has the unknown value")
            .And.NotContain("<del>OPEN-15-old</del></td>");
        if (!secret)
        {
            article.Should().Contain("known after apply");
        }
    }

    /// <summary>
    /// Verifies that a large value of a repeated name is shown once, in the variables table (review #15).
    /// </summary>
    [Test]
    public void LargeValueOfRepeatedName_IsShownOnce()
    {
        var large = string.Join("\\n", Enumerable.Range(1, 12).Select(line => $"LARGE-15-{line:00}"));
        var html = Render(
            "azuredevops_variable_group",
            $$"""
            "actions": ["create"], "before": null,
            "after": { "name": "vg", "variable": [
              { "name": "dup", "value": "{{large}}", "is_secret": false },
              { "name": "dup", "value": "small", "is_secret": false } ] },
            "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {}
            """);

        html.Split("LARGE-15-12").Should().HaveCount(2, because: "the value is in the report once");
    }

    /// <summary>
    /// Verifies that each side of a variable follows its own secret flag when the names are known only after apply, so
    /// that the variables are matched by position (review #14).
    /// </summary>
    [Test]
    public void VariableMatchedByPosition_HidesOnlyTheSecretSide()
    {
        foreach (var type in new[] { "azuredevops_variable_group", "azuredevops_build_definition" })
        {
            var html = Render(
                type,
                """
                "actions": ["update"],
                "before": { "name": "vg", "variable": [
                  { "name": "a", "value": "SENTINEL-171-opened", "is_secret": true },
                  { "name": "b", "value": "OPEN-171-closed", "is_secret": false },
                  { "name": "c", "value": "SENTINEL-171-flagged", "is_secret": false } ] },
                "after": { "name": "vg", "variable": [
                  { "value": "OPEN-171-opened", "is_secret": false },
                  { "value": "SENTINEL-171-closed", "is_secret": true },
                  { "value": "SENTINEL-171-flagged", "is_secret": true } ] },
                "after_unknown": { "variable": [ { "name": true }, { "name": true }, { "name": true } ] },
                "before_sensitive": {}, "after_sensitive": {}
                """);

            html.Should().NotContain("SENTINEL-171", because: type)
                .And.Contain("OPEN-171-opened", because: type).And.Contain("OPEN-171-closed", because: type);
        }
    }

    /// <summary>
    /// Verifies that a public variable whose value is known only after apply says so when Terraform marks the whole
    /// list sensitive (review #14).
    /// </summary>
    [Test]
    public void UnknownVariableUnderListMark_ShowsKnownAfterApply()
    {
        foreach (var type in new[] { "azuredevops_variable_group", "azuredevops_build_definition" })
        {
            var html = Render(
                type,
                """
                "actions": ["update"],
                "before": { "name": "vg", "variable": [ { "name": "url", "value": "OPEN-171-old", "is_secret": false } ] },
                "after": { "name": "vg", "variable": [ { "name": "url", "is_secret": false } ] },
                "after_unknown": { "variable": [ { "value": true } ] },
                "before_sensitive": { "variable": true }, "after_sensitive": { "variable": true }
                """);

            html.Should().Contain("OPEN-171-old").And.Contain("known after apply", because: type);
        }
    }

    /// <summary>
    /// Each side of a variable follows its own secret flag: an old public value and a new one stay visible, a secret value
    /// is hidden, also where the old state still shows it without the flag. A mark on the whole list is ignored.
    /// </summary>
    [Test]
    [Arguments("{}", "{}")]
    [Arguments("""{"variable":true}""", "{}")]
    [Arguments("{}", """{"variable":true}""")]
    public void VariableThatChangesItsSecretFlag_HidesOnlyTheSecretSide(string beforeSensitive, string afterSensitive)
    {
        foreach (var type in new[] { "azuredevops_variable_group", "azuredevops_build_definition" })
        {
            var html = Render(
                type,
                """
                "actions": ["update"],
                "before": { "name": "vg", "variable": [
                  { "name": "opened", "value": "SENTINEL-171-opened", "is_secret": true },
                  { "name": "closed", "value": "OPEN-171-closed", "is_secret": false },
                  { "name": "flagged", "value": "SENTINEL-171-flagged", "is_secret": false },
                  { "name": "large", "value": "SENTINEL-171-large", "is_secret": true } ] },
                "after": { "name": "vg", "variable": [
                  { "name": "opened", "value": "OPEN-171-opened", "is_secret": false },
                  { "name": "closed", "value": "SENTINEL-171-closed", "is_secret": true },
                  { "name": "flagged", "value": "SENTINEL-171-flagged", "is_secret": true },
                  { "name": "large", "value": "LARGE", "is_secret": false } ] },
                """.Replace("LARGE", LargeValue, StringComparison.Ordinal)
                + $"\"before_sensitive\": {beforeSensitive}, \"after_sensitive\": {afterSensitive}");

            html.Should().NotContain("SENTINEL-171")
                .And.Contain("OPEN-171-opened").And.Contain("OPEN-171-closed").And.Contain(LargeValue, because: type);
        }
    }

    /// <summary>A rotated secret of a build definition variable stays visible as a change, with both values hidden.</summary>
    [Test]
    public void RotatedBuildVariableSecret_StaysVisible()
    {
        var html = Render(
            "azuredevops_build_definition",
            """
            "actions": ["update"],
            "before": { "name": "ci", "variable": [ { "name": "rotated_token", "is_secret": true, "secret_value": "SENTINEL-171-old" } ] },
            "after": { "name": "ci", "variable": [ { "name": "rotated_token", "is_secret": true, "secret_value": "SENTINEL-171-new" } ] },
            "before_sensitive": { "variable": [ { "secret_value": true } ] },
            "after_sensitive": { "variable": [ { "secret_value": true } ] }
            """);

        html.Should().Contain("rotated_token").And.Contain("<del").And.Contain("<ins").And.NotContain("SENTINEL-171");
    }

    /// <summary>
    /// A membership resource whose members are known only after apply does not report the previous members as removed.
    /// </summary>
    [Test]
    public void MembershipWithUnknownMembers_ReportsNoRemovalOnTheGroup()
    {
        var json = """
            { "format_version": "1.2", "terraform_version": "1.14.0", "resource_changes": [
              { "address": "azuredevops_group.team", "mode": "managed", "type": "azuredevops_group", "name": "team",
                "provider_name": "registry.terraform.io/microsoft/azuredevops", "change": { "actions": ["no-op"],
                "before": { "descriptor": "aadgp.team", "display_name": "Team" },
                "after": { "descriptor": "aadgp.team", "display_name": "Team" }, "after_unknown": {} } },
              { "address": "azuredevops_group_membership.team", "mode": "managed", "type": "azuredevops_group_membership", "name": "team",
                "provider_name": "registry.terraform.io/microsoft/azuredevops", "change": { "actions": ["update"],
                "before": { "group": "aadgp.team", "members": ["aadgp.previous"] },
                "after": { "group": "aadgp.team" }, "after_unknown": { "members": true } } }
            ] }
            """;

        var html = HtmlTestSupport.Render(new TerraformPlanParser().Parse(json), mappingPath: null).Html;

        html.Should().Contain("aadgp.previous").And.NotContain("aria-label=\"removed\"");
    }

    /// <summary>The jobs of a created pipeline are facts, one group per job.</summary>
    [Test]
    public void CreatedBuildDefinition_ShowsItsJobsAsFacts()
    {
        var html = Render(
            "azuredevops_build_definition",
            """
            "actions": ["create"], "before": null,
            "after": { "name": "ci", "jobs": [
              { "name": "Build", "ref_name": "build", "condition": "succeeded()", "job_timeout_in_minutes": 60 },
              { "name": "Test", "ref_name": "test", "condition": "always()", "job_timeout_in_minutes": 30 } ] }
            """);

        html.Should().Contain("class=\"block-facts\"")
            .And.Contain("succeeded()").And.Contain("always()")
            .And.NotContain("jobs[0]", because: "the facts claim the job rows");
    }

    /// <summary>A user entitlement's summary line names the user, the license type and the licensing source.</summary>
    [Test]
    public void UserEntitlementSummary_ShowsUserLicenseAndSource()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "azuredevops-user-entitlement-plan.json")));

        var html = HtmlTestSupport.Render(plan, mappingPath: null).Html;

        var start = html.IndexOf("<code>alice</code></h4>", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0);
        html[start..html.IndexOf("</summary>", start, StringComparison.Ordinal)]
            .Should().Contain("alice@example.com").And.Contain("express").And.Contain("msdn");
    }

    private static string Render(string type, string change)
    {
        var json = $$"""{ "format_version": "1.2", "terraform_version": "1.14.0", "resource_changes": [ { "address": "{{type}}.example", "mode": "managed", "type": "{{type}}", "name": "example", "provider_name": "registry.terraform.io/microsoft/azuredevops", "change": { {{change}} } } ] }""";
        return HtmlTestSupport.Render(new TerraformPlanParser().Parse(json), mappingPath: null).Html;
    }
}
