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
    [Arguments("UnnamedBlockThatMovedAndChanged", "OPEN-new")]
    [Arguments("RenamedMarkedVariable", "NEW")]
    [Arguments("RenamedSecretVariable", "NEW")]
    [Arguments("SecurityRuleWithPluralField", "`OPEN`")]
    [Arguments("ChangedConditionVersion", "ABAC version (sensitive) → (sensitive)")]
    [Arguments("DriftOfParentWithNewSecretChild", "route[0].name")]
    [Arguments("DriftBeforeRecreate", "Drift Detected")]
    [Arguments("ManagedChildInDrift", "managed resource has <code>OPEN</code>")]
    [Arguments("RulesThatDifferInCase", "OPEN-new")]
    [Arguments("MixedTuple", "items[1].label")]
    [Arguments("RenamedVariableWithSecretValue", "NEW")]
    [Arguments("DriftOfRestoredBlock", "credentials.token")]
    [Arguments("MarkOnlyInPriorState", "Drift Detected")]
    [Arguments("InlineRouteBecomesResource", "`OPEN`")]
    [Arguments("InlineRouteBecomesMarkedResource", "route attribute")]
    [Arguments("PlainTupleBecomesMixed", "input.items[1].label")]
    [Arguments("SecretTakesOverVariable", "PUBLIC")]
    [Arguments("InlineRouteBecomesResourceWithSecretName", "route attribute")]
    [Arguments("ResourceWithPublicNameBecomesInlineRoute", "azurerm_route.r")]
    [Arguments("ManagedChildWithSecretNameInDrift", "drift matches managed")]
    [Arguments("ManagedChildWithSecretNameDiffersInDrift", "differs from managed")]
    [Arguments("ManagedChildWithSecretValueInDrift", "<code>OPEN-0</code> → <code>(sensitive)</code>")]
    [Arguments("ManagedMemberWithSecretIdInDrift", "azuread_group_member.r")]
    [Arguments("InlineMemberBecomesResource", "members attribute")]
    [Arguments("BuildSecretTakesOverVariable", "PUBLIC")]
    [Arguments("SecretCopyInBlockWithSameNameRemoved", "input.items[1].token")]
    [Arguments("SecretBlockCopyRemoved", "input.items[1].token")]
    public void Render_ReviewCase_HidesValueAndShowsChange(string planName, string expected)
    {
        var planJson = File.ReadAllText(Path.Combine("TestData", "Sensitivity", $"{planName}.json"));

        var markdown = Render(planJson, "--drift", "all");

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain(expected).And.Contain("(sensitive)");
        Render(planJson, "--drift", "all", "--show-sensitive").Should().Contain("LEAK");
    }

    /// <summary>
    /// Verifies that a public value stays visible when another block with the same name has a secret that does not change.
    /// </summary>
    [Test]
    public void ObjectList_BlocksWithSameName_KeepsPublicValue()
    {
        var markdown = Render(File.ReadAllText(Path.Combine("TestData", "Sensitivity", "BlocksWithSameName.json")));

        markdown.Should().NotContain("LEAK");
        Rows(markdown, "input.items[1].token").Should().ContainSingle().Which.Should().Contain("public-before").And.Contain("public-after");
    }

    /// <summary>
    /// Verifies that a build definition shows a variable of which only <c>secret_value</c> changes, without the value, and no
    /// row for a secret variable that stays the same.
    /// </summary>
    [Test]
    public void BuildDefinition_OnlySecretValueChanges_ShowsChangedVariable()
    {
        var markdown = Render(File.ReadAllText(Path.Combine("TestData", "Sensitivity", "BuildDefinitionSecretRotation.json")));

        markdown.Should().NotContain("LEAK").And.NotContain("SAME");
        Rows(markdown, "KEY").Should().ContainSingle().Which.Should().Contain("🔄").And.Contain("(sensitive / hidden)");
    }

    /// <summary>
    /// Returns the table rows that contain a text.
    /// </summary>
    private static List<string> Rows(string markdown, string text)
        => markdown.Split('\n').Where(line => line.StartsWith('|') && line.Contains(text, StringComparison.Ordinal)).ToList();

    /// <summary>
    /// Verifies that a flag that is marked in a renamed block is hidden under the new name.
    /// </summary>
    /// <param name="newSize">The size after the change, which can change together with the name.</param>
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public void ObjectList_RenamedElementWithMarkedFlag_HidesOnlyMarkedSide(int newSize)
    {
        var markdown = Render(Plan(
            "foo_thing",
            "registry.terraform.io/acme/foo",
            ["update"],
            """{"items":[{"name":"old","enabled":true,"size":1}]}""",
            $$"""{"items":[{"name":"new","enabled":true,"size":{{newSize}}}]}""",
            """{"items":[{"enabled":true}]}""",
            "{}"));

        var rows = Rows(markdown, "enabled");
        rows.Should().Contain(row => row.Contains("`(sensitive)` | `(sensitive)`", StringComparison.Ordinal));
        rows.Should().Contain(row => row.Contains("| - |", StringComparison.Ordinal) && row.Contains("true`", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that a public description that mentions the placeholder does not hide the description of the resource that
    /// replaces the block.
    /// </summary>
    [Test]
    public void ChildRows_PublicTextMentionsPlaceholder_KeepsBothDescriptions()
    {
        const string rule = """{"name":"web","priority":100,"direction":"Inbound","access":"Allow","protocol":"Tcp","description":"DESCRIPTION","network_security_group_name":"nsg"}""";
        var inline = rule.Replace("DESCRIPTION", "handles (sensitive) traffic", StringComparison.Ordinal);
        var separate = rule.Replace("DESCRIPTION", "public replacement", StringComparison.Ordinal);
        const string provider = "registry.terraform.io/hashicorp/azurerm";

        var markdown = Render($$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            { "address": "azurerm_network_security_group.nsg", "mode": "managed", "type": "azurerm_network_security_group", "name": "nsg", "provider_name": "{{provider}}",
              "change": { "actions": ["update"], "before": {"name":"nsg","security_rule":[{{inline}}]}, "after": {"name":"nsg","security_rule":[]}, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {} } },
            { "address": "azurerm_network_security_rule.web", "mode": "managed", "type": "azurerm_network_security_rule", "name": "web", "provider_name": "{{provider}}",
              "change": { "actions": ["create"], "before": null, "after": {{separate}}, "after_unknown": {}, "before_sensitive": false, "after_sensitive": {} } }
          ]
        }
        """);

        markdown.Should().Contain("handles (sensitive) traffic").And.Contain("public replacement");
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
