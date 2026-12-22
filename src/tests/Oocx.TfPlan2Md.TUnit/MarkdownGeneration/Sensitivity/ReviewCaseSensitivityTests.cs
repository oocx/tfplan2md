using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Regression tests for the leaks that the code review found: values that move and change at once, rename, change their
/// attribute, or cross an empty value or a missing state.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class ReviewCaseSensitivityTests
{
    /// <summary>
    /// Verifies that a plan under <c>TestData/Sensitivity/</c> shows no sensitive value and still shows the change.
    /// </summary>
    /// <param name="planName">The file name without extension.</param>
    /// <param name="expected">Text that shows that the change is still in the report.</param>
    [Test]
    [Arguments("UnnamedBlockThatMovedAndChanged", "items[1].token")]
    [Arguments("RenamedMarkedVariable", "NEW")]
    [Arguments("RenamedSecretVariable", "NEW")]
    [Arguments("SecurityRuleWithPluralField", "Source Addresses")]
    [Arguments("RemovedConditionVersion", "ABAC version (sensitive)")]
    [Arguments("ChangedConditionVersion", "ABAC version (sensitive) → (sensitive)")]
    [Arguments("DriftBeforeRecreate", "Drift Detected")]
    [Arguments("ManagedChildInDrift", "managed resource has")]
    public void Render_ReviewCase_HidesValueAndShowsChange(string planName, string expected)
    {
        var planJson = File.ReadAllText(Path.Combine("TestData", "Sensitivity", $"{planName}.json"));

        var markdown = Render(planJson, "--drift", "all");

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain(expected).And.Contain("(sensitive)");
        Render(planJson, "--drift", "all", "--show-sensitive").Should().Contain("LEAK");
    }

    /// <summary>
    /// Verifies that a flag that is marked in a renamed block is hidden under the new name.
    /// </summary>
    [Test]
    public void ObjectList_RenamedElementWithMarkedFlag_HidesFlag()
    {
        var markdown = Render(Plan(
            "foo_thing",
            "registry.terraform.io/acme/foo",
            ["update"],
            """{"items":[{"name":"old","enabled":true}]}""",
            """{"items":[{"name":"new","enabled":true}]}""",
            """{"items":[{"enabled":true}]}""",
            "{}"));

        markdown.Should().NotContain("true`");
        markdown.Should().Contain("old").And.Contain("new").And.Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a large secret variable of a build definition is not shown under "Large values".
    /// </summary>
    [Test]
    public void BuildDefinition_LargeSecretVariable_IsNotInLargeValues()
    {
        var after = $$"""{"name":"pipeline","variable":[{"name":"BIG","value":"LEAK_{{new string('x', 300)}}","is_secret":true},{"name":"OTHER","value":"PLAIN_{{new string('y', 300)}}","is_secret":false}]}""";

        var markdown = Render(Plan("azuredevops_build_definition", "registry.terraform.io/microsoft/azuredevops", ["create"], null, after, "false", "{}"));

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("BIG").And.Contain("PLAIN_");
    }
}
