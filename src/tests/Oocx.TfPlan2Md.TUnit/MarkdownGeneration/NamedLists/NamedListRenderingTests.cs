using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.NamedLists;

/// <summary>
/// Rendering tests for element groups of name-matched lists in generic attribute tables (G4–G9).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 6).
/// </summary>
public class NamedListRenderingTests
{
    private const string Indent = "&emsp;&emsp;";

    private static string Listeners(params string[] elements) => "{\"http_listener\":[" + string.Join(',', elements) + "]}";

    private static string L1(string name, string protocol = "Http", string host = "a.example.com")
        => $"{{\"name\":\"{name}\",\"protocol\":\"{protocol}\",\"host_name\":\"{host}\"}}";

    /// <summary>Returns the lines of the resource's attribute table.</summary>
    private static string Table(string markdown)
        => string.Join('\n', markdown.Split('\n')
            .SkipWhile(line => !line.StartsWith("| Attribute |", StringComparison.Ordinal))
            .TakeWhile(line => line.StartsWith('|')));

    private static string RenderUpdate(string before, string after, ReportModelBuilderOptions? options = null)
        => Render(Res(["update"], before, after), options);

    [Test]
    public void Render_ElementInsertedInMiddle_ShowsOnlyAddedGroup()
    {
        var markdown = RenderUpdate(
            Listeners(L1("a"), L1("c"), L1("d")),
            Listeners(L1("a"), L1("b", host: "b.example.com"), L1("c"), L1("d")));

        var table = Table(markdown);
        table.Should().Contain("| ➕\u00A0**http_listener** `b` |  |  |");
        table.Should().Contain($"| {Indent}host_name | - | `b.example.com` |");
        table.Should().NotContain("`a`").And.NotContain("`c`").And.NotContain("`d`");
        table.Should().NotContain("[1]").And.NotContain("[2]");
    }

    [Test]
    public void Render_ElementRemovedFromMiddle_ShowsOnlyRemovedGroup()
    {
        var table = Table(RenderUpdate(Listeners(L1("a"), L1("b"), L1("c")), Listeners(L1("a"), L1("c"))));

        table.Should().Contain("| ❌\u00A0**http_listener** `b` |  |  |");
        table.Should().Contain($"| {Indent}protocol | `Http` | - |");
        table.Should().NotContain("`a`").And.NotContain("`c`");
    }

    [Test]
    public void Render_ChangedElement_HeaderThenChangedRowsWithRelativeNames()
    {
        var table = Table(RenderUpdate(Listeners(L1("a"), L1("b")), Listeners(L1("a"), L1("b", protocol: "Https"))));

        var lines = table.Split('\n');
        var header = Array.IndexOf(lines, "| 🔄\u00A0**http_listener** `b` |  |  |");
        header.Should().BeGreaterThan(0);
        lines[header + 1].Should().Be($"| {Indent}protocol | `Http` | `Https` |");
        table.Should().NotContain("host_name");
    }

    [Test]
    public void Render_ChangedElement_NameRowNotRepeated()
    {
        var table = Table(RenderUpdate(Listeners(L1("a")), Listeners(L1("a"), L1("b"))));

        table.Should().NotContain($"{Indent}name |");
    }

    [Test]
    public void Render_AddedElement_ShowsAllNonNullAttributesWithDashBefore()
    {
        var table = Table(RenderUpdate(Listeners(), Listeners(L1("b"))));

        table.Should().Contain($"| {Indent}host_name | - | `a.example.com` |");
        table.Should().Contain($"| {Indent}protocol | - | `Http` |");
    }

    [Test]
    public void Render_RemovedElement_ShowsAllNonNullAttributesWithDashAfter()
    {
        var table = Table(RenderUpdate(Listeners(L1("b")), Listeners()));

        table.Should().Contain($"| {Indent}host_name | `a.example.com` | - |");
        table.Should().Contain($"| {Indent}protocol | `Http` | - |");
    }

    [Test]
    public void Render_UnchangedElement_HiddenByDefault()
    {
        var table = Table(RenderUpdate(Listeners(L1("a")), Listeners(L1("a"), L1("b"))));

        table.Should().NotContain("`a`");
        table.Should().NotContain("⏺️");
    }

    [Test]
    public void Render_ShowUnchangedValues_UnchangedElementWithMarkerAndAllRows()
    {
        var table = Table(RenderUpdate(Listeners(L1("a")), Listeners(L1("a"), L1("b")), new ReportModelBuilderOptions(ShowUnchangedValues: true)));

        table.Should().Contain("| ⏺️\u00A0**http_listener** `a` |  |  |");
        table.Should().Contain($"| {Indent}protocol | `Http` | `Http` |");
    }

    [Test]
    public void Render_ShowUnchangedValues_ChangedElementIncludesUnchangedRows()
    {
        var table = Table(RenderUpdate(Listeners(L1("a")), Listeners(L1("a", protocol: "Https")), new ReportModelBuilderOptions(ShowUnchangedValues: true)));

        table.Should().Contain("| 🔄\u00A0**http_listener** `a` |  |  |");
        table.Should().Contain($"| {Indent}host_name | `a.example.com` | `a.example.com` |");
        table.Should().Contain($"| {Indent}protocol | `Http` | `Https` |");
    }

    [Test]
    public void Render_NestedElements_HeadersIndentedOneLevelDeeper()
    {
        var table = Table(RenderUpdate(
            """{"c":[{"name":"C1","priority":1,"rule":[{"name":"r1","p":"TCP"}]}]}""",
            """{"c":[{"name":"C1","priority":1,"rule":[{"name":"r0","p":"UDP"},{"name":"r1","p":"TCP"}]}]}"""));

        table.Should().Contain("| 🔄\u00A0**c** `C1` |  |  |");
        table.Should().Contain($"| {Indent}➕\u00A0**rule** `r0` |  |  |");
        table.Should().Contain($"| {Indent}{Indent}p | - | `UDP` |");
    }

    [Test]
    public void Render_ParentWithOnlyNestedChanges_ContainsOnlyNestedGroup()
    {
        var table = Table(RenderUpdate(
            """{"c":[{"name":"C1","priority":1,"rule":[{"name":"r1","p":"TCP"},{"name":"r2","p":"TCP"}]}]}""",
            """{"c":[{"name":"C1","priority":1,"rule":[{"name":"r1","p":"UDP"},{"name":"r2","p":"TCP"}]}]}"""));

        table.Should().Contain("| 🔄\u00A0**c** `C1` |  |  |");
        table.Should().NotContain("priority");
        table.Should().NotContain("`r2`");
        table.Should().Contain($"| {Indent}🔄\u00A0**rule** `r1` |  |  |");
    }

    [Test]
    public void Render_NonQualifyingNestedList_IndexedRowsInsideParentGroupInNaturalOrder()
    {
        var conditions = string.Join(',', Enumerable.Range(0, 11).Select(i => $"{{\"op\":\"o{i}\"}}"));
        var table = Table(RenderUpdate(
            """{"custom_rules":[{"name":"r","priority":1}]}""",
            $$"""{"custom_rules":[{"name":"r","priority":1,"match":[{{conditions}}]}]}"""));

        var lines = table.Split('\n').ToList();
        lines.Should().Contain("| 🔄\u00A0**custom_rules** `r` |  |  |");
        var second = lines.IndexOf($"| {Indent}match[2].op | - | `o2` |");
        var tenth = lines.IndexOf($"| {Indent}match[10].op | - | `o10` |");
        second.Should().BeGreaterThan(0);
        tenth.Should().BeGreaterThan(second);
    }

    [Test]
    public void Render_RenamedElement_ShowsRemovedAndAddedGroups()
    {
        var table = Table(RenderUpdate(Listeners(L1("old")), Listeners(L1("new"))));

        table.Should().Contain("| ❌\u00A0**http_listener** `old` |  |  |");
        table.Should().Contain("| ➕\u00A0**http_listener** `new` |  |  |");
    }

    [Test]
    public void Render_Create_GroupHeadersWithoutMarkers()
    {
        var table = Table(Render(Res(["create"], null, Listeners(L1("a")))));

        table.Should().Contain("| **http_listener** `a` |  |");
        table.Should().Contain($"| {Indent}protocol | `Http` |");
        table.Should().NotContain("➕\u00A0**");
    }

    [Test]
    public void Render_Delete_GroupHeadersWithoutMarkers()
    {
        var table = Table(Render(Res(["delete"], Listeners(L1("a")), null)));

        table.Should().Contain("| **http_listener** `a` |  |");
        table.Should().NotContain("❌\u00A0**");
    }

    [Test]
    public void Render_OrderOnlyChange_ShowsOrderChangedRowAndNoElementGroups()
    {
        var table = Table(RenderUpdate(Listeners(L1("a"), L1("b")), Listeners(L1("b"), L1("a"))));

        table.Should().Contain("| http_listener | `a`<br>`b` | `b`<br>`a`<br>🔀\u00A0order changed |");
        table.Should().NotContain("**http_listener**");
    }

    [Test]
    public void Render_ElementAttributeFormatting_MatchesIndexedRowFormatting()
    {
        const string id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Network/applicationGatewayWebApplicationFirewallPolicies/wafpol-argocd";
        const string azurerm = "registry.terraform.io/hashicorp/azurerm";
        static string Plan(string extra, string? policy)
            => $$"""{"http_listener":[{"name":"x","protocol":"Https"{{(policy is null ? "" : $",\"firewall_policy_id\":\"{policy}\"")}}}{{extra}}]}""";

        // The duplicate names make the second list keep indexed rows; the value cell must be the same in both.
        var named = Table(Render(Res(["update"], Plan(string.Empty, null), Plan(string.Empty, id), type: "azurerm_application_gateway", provider: azurerm)));
        var indexed = Table(Render(Res(["update"], Plan(",{\"name\":\"d\"},{\"name\":\"d\"}", null), Plan(",{\"name\":\"d\"},{\"name\":\"d\"}", id), type: "azurerm_application_gateway", provider: azurerm)));

        static string ValueCells(string table, string rowStart)
        {
            var row = table.Split('\n').Single(line => line.StartsWith(rowStart, StringComparison.Ordinal));
            return row[rowStart.Length..];
        }

        var namedCells = ValueCells(named, $"| {Indent}firewall_policy_id |");
        namedCells.Should().Be(ValueCells(indexed, "| http_listener[0].firewall_policy_id |"));
        namedCells.Should().Contain("wafpol-argocd").And.NotContain("/subscriptions/");
    }

    [Test]
    public void Render_SensitiveName_ListIndexedAndNameNeverRendered()
    {
        var markdown = Render(Res(
            ["update"],
            """{"l":[{"name":"secret-name","v":1}]}""",
            """{"l":[{"name":"secret-name","v":2}]}""",
            afterSensitive: """{"l":[{"name":true}]}"""));

        markdown.Should().NotContain("secret-name");
        markdown.Should().Contain("l[0].v");
    }

    [Test]
    public void Render_LargeValueInElement_HeadingUsesKeyedPath()
    {
        var large = string.Join("\\n", Enumerable.Range(0, 30).Select(i => $"line {i} with some text"));
        var markdown = RenderUpdate(
            Listeners(L1("a")),
            Listeners($"{{\"name\":\"a\",\"protocol\":\"Http\",\"host_name\":\"a.example.com\",\"script\":\"{large}\"}}"));

        markdown.Should().Contain("##### **http_listener[\"a\"].script:**");
        markdown.Should().Contain("Large values: http_listener&#91;&#34;a&#34;&#93;.script (");
        Table(markdown).Should().Contain("| 🔄\u00A0**http_listener** `a` |  |  |");
    }

    [Test]
    public void Render_NameWithPipeBacktickAngleBracketsAndLinkSyntax_TableHeadingAndSummaryIntact()
    {
        const string name = "a|b`c<b>](x)*.[\\\"";
        var markdown = RenderUpdate(
            """{"l":[{"name":"keep","v":1}]}""",
            $$"""{"l":[{"name":"keep","v":1},{"name":"{{name}}","v":2}]}""");

        var header = Table(markdown).Split('\n').Single(line => line.StartsWith("| ➕", StringComparison.Ordinal));
        header.Should().Be("| ➕\u00A0**l** `a\\|b\\`c<b>](x)*.[\"` |  |  |");
        markdown.Should().Contain("1\u00A0🔧\u00A0➕\u00A0l <code>a&#124;b`c&lt;b&gt;](x)*.[\"</code></summary>");
    }

    [Test]
    public void Render_ResourceWithoutNamedLists_OutputIdenticalToIndexedRendering()
    {
        const string before = """{"l":[{"v":1},{"v":2}],"tags":{"a":"b"}}""";
        const string after = """{"l":[{"v":1},{"v":3}],"tags":{"a":"c"}}""";

        var table = Table(RenderUpdate(before, after));

        table.Should().Be(
            "| Attribute | Before | After |\n| ----------- | -------- | ------- |\n| l[1].v | `2` | `3` |\n| tags.a | `b` | `c` |");
    }

    [Test]
    public void Render_SameNameInTwoLists_GroupedPerList()
    {
        var table = Table(RenderUpdate("""{"a":[],"b":[]}""", """{"a":[{"name":"x","v":1}],"b":[{"name":"x","v":2}]}"""));

        table.Should().Contain("| ➕\u00A0**a** `x` |  |  |");
        table.Should().Contain("| ➕\u00A0**b** `x` |  |  |");
    }

    [Test]
    public void Render_ElementWithOnlyName_HeaderOnlyGroup()
    {
        var table = Table(RenderUpdate("""{"l":[]}""", """{"l":[{"name":"x"}]}"""));

        table.Split('\n').Should().Equal(
            "| Attribute | Before | After |",
            "| ----------- | -------- | ------- |",
            "| ➕\u00A0**l** `x` |  |  |");
    }

    [Test]
    public void Render_NestedPropertyVsDottedLiteralKey_RendersRealChangeWithoutCasingNote()
    {
        var (_, markdown) = RenderWithCliDefaults(PlanJson([Res(
            ["update"],
            """{"a":{"b":"old"},"a.b":"stable"}""",
            """{"a":{"b":"new"},"a.b":"stable"}""")]));

        markdown.Should().Contain("| a.b | `old` | `new` |");
        markdown.Should().NotContain("filtered changes");
    }

    [Test]
    public void Render_ComputedDottedTag_ShowsKnownAfterApply()
    {
        var table = Table(RenderUpdate(
            """{"tags":{"kubernetes.io/app":"v1"}}""",
            """{"tags":{"kubernetes.io/app":null}}""",
            options: null));

        // Ensure computed tag via after_unknown renders (known after apply) rather than '-'
        var computed = Table(Render(Res(
            ["update"],
            """{"tags":{"kubernetes.io/app":"v1"}}""",
            """{"tags":{"kubernetes.io/app":null}}""",
            afterUnknown: """{"tags":{"kubernetes.io/app":true}}""")));

        computed.Should().Contain("| tags[\"kubernetes.io/app\"] | `v1` | `(known after apply)` |");
        table.Should().Contain("| tags[\"kubernetes.io/app\"] | `v1` | - |");
    }

    [Test]
    public void Render_JsonValueKindChanges_RendersDisambiguatedRows()
    {
        var table = Table(RenderUpdate(
            """{"bool_to_str":true,"str_to_bool":"false","num_to_str":42,"str_to_num":"7","null_to_str":null}""",
            """{"bool_to_str":"true","str_to_bool":false,"num_to_str":"42","str_to_num":7,"null_to_str":"null"}"""));

        table.Should().Contain("| bool_to_str | `✅\u00A0true` | `\"true\"` |");
        table.Should().Contain("| str_to_bool | `\"false\"` | `❌\u00A0false` |");
        table.Should().Contain("| num_to_str | `42` | `\"42\"` |");
        table.Should().Contain("| str_to_num | `\"7\"` | `7` |");
        table.Should().Contain("| null_to_str | - | `\"null\"` |");
    }
}
