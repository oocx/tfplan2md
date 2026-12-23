using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Regression tests for values that are marked sensitive in one state and turn up elsewhere in the other state. Every
/// test also checks that the change itself stays visible.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class MovedValueSensitivityTests
{
    /// <summary>Provider name of the AzureRM provider.</summary>
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";

    /// <summary>Provider name of a provider without views of its own.</summary>
    private const string Generic = "registry.terraform.io/acme/foo";

    /// <summary>Provider name of the Azure DevOps provider.</summary>
    private const string AzureDevOps = "registry.terraform.io/microsoft/azuredevops";

    /// <summary>
    /// Verifies that a security rule that moves keeps its description hidden, while its port change stays visible.
    /// </summary>
    /// <param name="markedBefore">Whether the description is marked before or after the change.</param>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void NetworkSecurityGroup_MovedRule_HidesDescription(bool markedBefore)
    {
        const string first = """{"name":"allow-web","priority":100,"direction":"Inbound","access":"Allow","protocol":"Tcp","source_port_range":"*","destination_port_range":"PORT","source_address_prefix":"*","destination_address_prefix":"*","description":"LEAK_RULE"}""";
        const string second = """{"name":"allow-ssh","priority":110,"direction":"Inbound","access":"Allow","protocol":"Tcp","source_port_range":"*","destination_port_range":"22","source_address_prefix":"*","destination_address_prefix":"*","description":"public text"}""";
        var original = $$"""{"name":"nsg","security_rule":[{{first.Replace("PORT", "443", StringComparison.Ordinal)}},{{second}}]}""";
        var moved = $$"""{"name":"nsg","security_rule":[{{second}},{{first.Replace("PORT", "8443", StringComparison.Ordinal)}}]}""";

        var markdown = RenderMoved("azurerm_network_security_group", AzureRm, original, moved, """{"security_rule":[{"description":true},{}]}""", markedBefore);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("allow-web").And.Contain("8443").And.Contain("(sensitive)").And.Contain("OPEN_RULE");
    }

    /// <summary>
    /// Verifies that an application rule that moves keeps its hidden field hidden.
    /// </summary>
    [Test]
    public void FirewallPolicy_MovedApplicationRule_HidesDescription()
    {
        const string first = """{"name":"web","description":"LEAK_APP","source_addresses":["10.0.0.1"],"destination_fqdns":["FQDN"],"protocols":[{"port":443,"type":"Https"}]}""";
        const string second = """{"name":"other","description":"public","source_addresses":["10.0.0.2"],"destination_fqdns":["b.example"],"protocols":[{"port":443,"type":"Https"}]}""";
        var before = $$"""{"name":"rcg","priority":100,"application_rule_collection":[{"name":"apps","priority":100,"action":"Allow","rule":[{{first.Replace("FQDN", "a.example", StringComparison.Ordinal)}},{{second}}]}]}""";
        var after = $$"""{"name":"rcg","priority":100,"application_rule_collection":[{"name":"apps","priority":100,"action":"Allow","rule":[{{second}},{{first.Replace("FQDN", "c.example", StringComparison.Ordinal)}}]}]}""";

        var markdown = RenderMoved(
            "azurerm_firewall_policy_rule_collection_group",
            AzureRm,
            before,
            after,
            """{"application_rule_collection":[{"rule":[{"description":true},{}]}]}""",
            markedBefore: true);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("c.example").And.Contain("(sensitive)").And.Contain("OPEN_APP");
    }

    /// <summary>
    /// Verifies that a renamed list element does not show the value that was hidden under its old name.
    /// </summary>
    [Test]
    public void ObjectList_RenamedElement_HidesValue()
    {
        var markdown = RenderMoved(
            "foo_thing",
            Generic,
            """{"rules":[{"name":"old","token":"LEAK_RENAMED"},{"name":"stays","token":"public"}]}""",
            """{"rules":[{"name":"stays","token":"public"},{"name":"new","token":"LEAK_RENAMED"}]}""",
            """{"rules":[{"token":true},{}]}""",
            markedBefore: true);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("old").And.Contain("new").And.Contain("(sensitive)").And.Contain("OPEN_RENAMED");
    }

    /// <summary>
    /// Verifies that the entries of a text list keep the marks of their own state when they move, as the Maintainer
    /// decided for feature 148 (docs/features/148-compact-collection-diffs/specification.md, rule 3).
    /// </summary>
    [Test]
    public void TextList_MovedEntryMarkedInBothStates_HidesValueAndShowsOrder()
    {
        var markdown = Render(Plan(
            "foo_thing",
            Generic,
            ["update"],
            """{"items":["LEAK_ITEM","public-item"]}""",
            """{"items":["added-item","public-item","LEAK_ITEM"]}""",
            """{"items":[true,false]}""",
            """{"items":[false,false,true]}"""));

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("added-item").And.Contain("public-item").And.Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a value that only has the same text as a hidden one, and never moved, stays visible.
    /// </summary>
    [Test]
    public void ObjectList_EqualValueInOtherElement_StaysVisible()
    {
        var markdown = Render(Plan(
            "foo_thing",
            Generic,
            ["update"],
            """{"rules":[{"name":"a","token":"same-text","size":1},{"name":"b","token":"same-text","size":1}]}""",
            """{"rules":[{"name":"a","token":"same-text","size":2},{"name":"b","token":"same-text","size":2}]}""",
            """{"rules":[{"token":true},{}]}""",
            """{"rules":[{"token":true},{}]}"""), "--show-unchanged-values");

        markdown.Should().Contain("same-text").And.Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a hidden variable of a variable group stays hidden when the variables change their order, and that a
    /// variable that is no secret stays visible (docs/issues/167-rendering-fixes/analysis.md, D2).
    /// </summary>
    [Test]
    public void VariableGroup_MovedMarkedVariable_HidesValueAndKeepsOtherVariables()
    {
        var markdown = RenderMoved(
            "azuredevops_variable_group",
            AzureDevOps,
            """{"name":"vg","variable":[{"name":"A","value":"LEAK_VAR","is_secret":false,"content_type":"x"},{"name":"B","value":"public-text","is_secret":false}]}""",
            """{"name":"vg","variable":[{"name":"B","value":"public-text","is_secret":false,"content_type":"z"},{"name":"A","value":"LEAK_VAR","is_secret":false,"content_type":"y"}]}""",
            """{"variable":[{"value":true},{}]}""",
            markedBefore: true);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("public-text").And.Contain("(sensitive)").And.Contain("OPEN_VAR");
    }

    /// <summary>
    /// Verifies that a large secret variable is hidden in the table and in the large value sections alike, and that a large
    /// variable that is no secret keeps its section.
    /// </summary>
    /// <param name="secretBefore">Whether the variable is a secret before or after the change.</param>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void VariableGroup_LargeSecretVariable_IsNotInLargeValues(bool secretBefore)
    {
        var secret = $"LEAK_{new string('x', 300)}";
        var plain = $"PLAIN_{new string('y', 300)}";
        string State(string suffix, bool isSecret)
            => $$"""{"name":"vg","variable":[{"name":"BIG","value":"{{(isSecret ? secret : plain)}}{{suffix}}","is_secret":{{(isSecret ? "true" : "false")}}},{"name":"OTHER","value":"{{plain}}{{suffix}}","is_secret":false}]}""";

        var markdown = Render(Plan("azuredevops_variable_group", AzureDevOps, ["update"], State("1", secretBefore), State("2", !secretBefore), "{}", "{}"));

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("Large values").And.Contain("PLAIN_").And.Contain("BIG");
    }

    /// <summary>
    /// Verifies that the condition version of a role assignment is hidden when it is marked before or after the change.
    /// </summary>
    /// <param name="markedBefore">Whether the version is marked before or after the change.</param>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void RoleAssignment_ConditionVersionMarkedInOneState_HidesOnlyThatSide(bool markedBefore)
    {
        const string state = """{"scope":"/subscriptions/00000000-0000-0000-0000-000000000000","role_definition_name":"Reader","principal_id":"11111111-1111-1111-1111-111111111111","condition":"@Resource[Microsoft.Storage/storageAccounts/blobServices/containers:name] StringEquals 'NAME'","condition_version":"VERSION"}""";
        var before = state.Replace("NAME", "logs", StringComparison.Ordinal).Replace("VERSION", markedBefore ? "LEAK_OLD" : "OPEN_OLD", StringComparison.Ordinal);
        var after = state.Replace("NAME", "data", StringComparison.Ordinal).Replace("VERSION", markedBefore ? "OPEN_NEW" : "LEAK_NEW", StringComparison.Ordinal);
        const string marks = """{"condition_version":true}""";

        var markdown = Render(Plan("azurerm_role_assignment", AzureRm, ["update"], before, after, markedBefore ? marks : "{}", markedBefore ? "{}" : marks));

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain(markedBefore ? "**Condition (ABAC version (sensitive) → vOPEN\\_NEW):**" : "**Condition (ABAC vOPEN\\_OLD → (sensitive)):**").And.Contain("data");
    }

    /// <summary>
    /// Verifies that a condition that is sensitive in one state shows the text of the other state.
    /// </summary>
    /// <param name="markedBefore">Whether the before state has the mark.</param>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void RoleAssignment_ConditionMarkedInOneState_ShowsOtherSide(bool markedBefore)
    {
        string State(bool marked) => $$"""{"scope":"/subscriptions/00000000-0000-0000-0000-000000000000","role_definition_name":"Reader","principal_id":"p","condition":"@Resource[a] StringEquals '{{(marked ? "LEAK" : "OPEN")}}'","condition_version":"2.0"}""";
        const string marks = """{"condition":true}""";

        var markdown = Render(Plan("azurerm_role_assignment", AzureRm, ["update"], State(markedBefore), State(!markedBefore), markedBefore ? marks : "{}", markedBefore ? "{}" : marks));

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("OPEN").And.Contain(markedBefore ? "(sensitive) → " : " → (sensitive)");
    }

    /// <summary>
    /// Verifies that the IDs in a sensitive condition are not listed, neither in the section nor in the debug output.
    /// </summary>
    /// <param name="markedBefore">Whether the before state has the mark.</param>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void RoleAssignment_ConditionMarkedInOneState_HidesItsIds(bool markedBefore)
    {
        const string secretId = "7b93efb6-c293-44a7-a598-2cc53a884eee";
        const string openId = "2a2b9908-6ea1-4ae2-8e65-a410df84e7d1";
        string State(string id) => $$"""{"scope":"/subscriptions/00000000-0000-0000-0000-000000000000","role_definition_name":"Reader","principal_id":"p","condition":"@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {{{id}}}","condition_version":"2.0"}""";
        const string marks = """{"condition":true}""";

        var markdown = Render(
            Plan("azurerm_role_assignment", AzureRm, ["update"], State(markedBefore ? secretId : openId), State(markedBefore ? openId : secretId), markedBefore ? marks : "{}", markedBefore ? "{}" : marks),
            "--debug");

        markdown.Should().NotContain(secretId).And.Contain(openId);
    }

    /// <summary>
    /// Verifies that an empty list without a mark is visible when the other side is sensitive as a whole.
    /// </summary>
    [Test]
    public void TextList_EmptyWithoutMark_IsVisible()
        => Render(Plan("foo_thing", Generic, ["update"], """{"items":["LEAK"]}""", """{"items":[]}""", """{"items":true}""", "{}"))
            .Should().Contain("| items | `(sensitive)` | `[]` |");

    /// <summary>
    /// Verifies that an API Management named value is hidden only in the state in which it is a secret.
    /// </summary>
    /// <param name="secretBefore">Whether the value is a secret before the change, or after it.</param>
    /// <param name="publicValue">The value in the other state.</param>
    /// <param name="isVisible">Whether the other value is visible.</param>
    [Test]
    [Arguments(true, "OPEN", true)]
    [Arguments(false, "OPEN", true)]
    [Arguments(false, "LEAK", false)]
    public void ApimNamedValue_SecretInOneState_ShowsOtherSide(bool secretBefore, string publicValue, bool isVisible)
    {
        string State(bool secret) => $$"""{"name":"n","display_name":"n","secret":{{(secret ? "true" : "false")}},"value":"{{(secret ? "LEAK" : publicValue)}}"}""";
        const string marks = """{"value":true}""";

        var markdown = Render(Plan("azurerm_api_management_named_value", AzureRm, ["update"], State(secretBefore), State(!secretBefore), marks, marks), "--show-unchanged-values");

        markdown.Should().NotContain("LEAK").And.Contain("(sensitive)");
        markdown.Contains("OPEN", StringComparison.Ordinal).Should().Be(isVisible);
    }

    /// <summary>
    /// Verifies that each attribute shows the state without a mark, in the generic, the AzApi and the Microsoft Graph view.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="provider">The provider.</param>
    /// <param name="state">The state, with <c>VALUE</c> for the value.</param>
    /// <param name="marks">The marks.</param>
    /// <param name="markedBefore">Whether the before state has the mark.</param>
    [Test]
    [MethodDataSource(nameof(OneSidedCases))]
    public void Update_MarkedInOneState_ShowsOtherSide(string type, string provider, string state, string marks, bool markedBefore)
    {
        var secret = state.Replace("VALUE", "LEAK", StringComparison.Ordinal);
        var open = state.Replace("VALUE", "OPEN", StringComparison.Ordinal);

        var markdown = Render(Plan(type, provider, ["update"], markedBefore ? secret : open, markedBefore ? open : secret, markedBefore ? marks : "{}", markedBefore ? "{}" : marks));

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("OPEN").And.Contain("(sensitive)");
    }

    /// <summary>
    /// Returns the cases of <see cref="Update_MarkedInOneState_ShowsOtherSide"/>.
    /// </summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<(string Type, string Provider, string State, string Marks, bool MarkedBefore)> OneSidedCases()
    {
        foreach (var markedBefore in new[] { true, false })
        {
            yield return ("foo_thing", Generic, """{"token":"VALUE"}""", """{"token":true}""", markedBefore);
            yield return ("foo_thing", Generic, """{"items":["x","VALUE"]}""", """{"items":true}""", markedBefore);
            yield return ("foo_thing", Generic, """{"nested":{"token":"VALUE"}}""", """{"nested":true}""", markedBefore);
            yield return ("azapi_resource", "registry.terraform.io/azure/azapi", """{"type":"Microsoft.Foo/bars@2024-01-01","name":"n","body":{"properties":{"token":"VALUE"}}}""", """{"body":{"properties":{"token":true}}}""", markedBefore);
            yield return ("azapi_resource", "registry.terraform.io/azure/azapi", """{"type":"Microsoft.Foo/bars@2024-01-01","name":"n","body":{"properties":{"token":"VALUE"}}}""", """{"body":true}""", markedBefore);
            yield return ("msgraph_resource", "registry.terraform.io/microsoft/msgraph", """{"url":"groups","api_version":"VALUE","body":{"displayName":"d"}}""", """{"api_version":true}""", markedBefore);
            yield return ("azuredevops_variable_group", AzureDevOps, """{"name":"vg","variable":[{"name":"A","value":"v","content_type":"VALUE"}]}""", """{"variable":[{"content_type":true}]}""", markedBefore);
            yield return ("azuredevops_variable_group", AzureDevOps, """{"name":"vg","variable":[{"name":"A","value":"v","note":"VALUE"}]}""", """{"variable":[{"note":true}]}""", markedBefore);
            yield return ("azuredevops_build_definition", AzureDevOps, """{"name":"b","variable":[{"name":"A","value":"VALUE"}]}""", """{"variable":[{"value":true}]}""", markedBefore);
            yield return ("azurerm_firewall_policy_rule_collection_group", AzureRm, """{"name":"g","priority":100,"application_rule_collection":[{"name":"c","priority":1,"action":"Allow","rule":[{"name":"r","web_categories":["VALUE"]}]}]}""", """{"application_rule_collection":[{"rule":[{"web_categories":true}]}]}""", markedBefore);
        }
    }

    /// <summary>
    /// Renders an update whose value is marked in one state only.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="provider">The provider name.</param>
    /// <param name="marked">The state that has the marks.</param>
    /// <param name="other">The state without marks.</param>
    /// <param name="marks">The marks.</param>
    /// <param name="markedBefore">Whether the marks belong to the state before the change.</param>
    /// <returns>The report.</returns>
    private static string RenderMoved(string type, string provider, string marked, string other, string marks, bool markedBefore)
    {
        // The state without marks has another value, which is public.
        other = other.Replace("LEAK", "OPEN", StringComparison.Ordinal);
        var (before, after) = markedBefore ? (marked, other) : (other, marked);
        return Render(Plan(type, provider, ["update"], before, after, markedBefore ? marks : "{}", markedBefore ? "{}" : marks));
    }
}
