using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Secret-leak regression tests for JSON text (<c>jsonencode</c>) in any attribute. When a plan marks such a text, only
/// the values in it that stay the same are secrets of the new state: they are hidden in the old text, and the rest of the
/// old text stays visible.
/// Related feature: docs/features/171-html-output/decisions.md (Handoff, 2026-12-25, JSON text).
/// </summary>
public class JsonTextSensitivityTests
{
    /// <summary>Provider without special views.</summary>
    private const string Generic = "registry.terraform.io/example/custom";

    /// <summary>Provider name of the AzApi provider.</summary>
    private const string AzApi = "registry.terraform.io/azure/azapi";

    /// <summary>The text before the change. Every value named LEAK is the same afterwards.</summary>
    private const string Old = """{"password":"LEAK_SAME","pin":4711.0,"nested":{"token":"LEAK_<NESTED>"},"items":[{"key":"LEAK_ITEM","size":"OPEN_ITEM"}],"size":"OPEN_OLD","note":""}""";

    /// <summary>The text after the change.</summary>
    private const string New = """{"items":[{"key":"other","size":"LEAK_B"},{"key":"LEAK_ITEM","size":"LEAK_C"}],"password":"LEAK_SAME","pin":4711,"nested":{"token":"LEAK_\u003cNESTED\u003e"},"size":"LEAK_NEW","note":""}""";

    /// <summary>
    /// Returns the places in which a plan can have JSON text: resource type, provider, state with the placeholder TEXT, and
    /// the marks of the new state.
    /// </summary>
    /// <returns>The places.</returns>
    public static IEnumerable<(string Type, string Provider, string State, string Marks)> Places()
    {
        yield return ("custom_thing", Generic, """{"name": "a", "policy": TEXT}""", """{"policy": true}""");
        yield return ("custom_thing", Generic, """{"name": "a", "block": [{"name": "b", "policy": TEXT}]}""", """{"block": [{"policy": true}]}""");
        yield return ("custom_thing", Generic, """{"name": "a", "block": [{"name": "b", "policy": TEXT}]}""", """{"block": true}""");
        yield return ("custom_thing", Generic, """{"name": "a", "settings": {"app": TEXT}}""", """{"settings": {"app": true}}""");
        yield return ("custom_thing", Generic, """{"name": "a", "documents": [TEXT]}""", """{"documents": [true]}""");
        yield return ("azapi_resource", AzApi, """{"type": "Microsoft.Test/things@2024-01-01", "name": "a", "body": {"properties": {"config": TEXT}}}""", """{"body": {"properties": {"config": true}}}""");
        yield return ("azapi_resource", AzApi, """{"type": "Microsoft.Test/things@2024-01-01", "name": "a", "body": {"properties": {"config": TEXT}}}""", """{"body": true}""");
    }

    /// <summary>
    /// Verifies the old text in every place, for updates and replacements.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="provider">The provider.</param>
    /// <param name="state">The state with a placeholder for the text.</param>
    /// <param name="marks">The marks of the new state.</param>
    [Test]
    [MethodDataSource(nameof(Places))]
    public void MarkAdded_HidesOnlyUnchangedValuesInTheOldText(string type, string provider, string state, string marks)
    {
        foreach (var actions in new[] { new[] { "update" }, ["delete", "create"] })
        {
            var plan = Plan(type, provider, actions, With(state, Old), With(state, New), "{}", marks);

            foreach (var report in Reports(plan))
            {
                report.Should().NotContain("LEAK").And.NotContain("4711").And.Contain("OPEN_OLD").And.Contain("OPEN_ITEM");
            }
        }
    }

    /// <summary>
    /// Verifies JSON text inside JSON text, also in an AzApi body that is a text itself.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="provider">The provider.</param>
    /// <param name="attribute">The attribute with the outer text.</param>
    [Test]
    [Arguments("custom_thing", Generic, "policy")]
    [Arguments("azapi_resource", AzApi, "body")]
    public void TextInText_MarkAdded_HidesOnlyUnchangedValues(string type, string provider, string attribute)
    {
        var state = $$"""{"type": "Microsoft.Test/things@2024-01-01", "name": "a", "{{attribute}}": TEXT}""";
        var before = With(state, $$$"""{"properties":{"config":{{{Text(Old)}}},"mode":"OPEN_MODE"}}""");
        var after = With(state, $$$"""{"properties":{"config":{{{Text(New)}}},"mode":"LEAK_MODE"}}""");

        foreach (var report in Reports(Plan(type, provider, ["update"], before, after, "{}", $$"""{"{{attribute}}": true}""")))
        {
            report.Should().NotContain("LEAK").And.NotContain("4711").And.Contain("OPEN_OLD").And.Contain("OPEN_MODE");
        }
    }

    /// <summary>
    /// Verifies a text that holds a list, and a text whose data is no text any more.
    /// </summary>
    /// <param name="oldValue">The old value.</param>
    /// <param name="newValue">The new value.</param>
    /// <param name="marks">The marks of the new state.</param>
    [Test]
    [Arguments("""["LEAK_A","OPEN_OLD"]""", "\"[\\\"x\\\",\\\"LEAK_A\\\"]\"", """{"policy": true}""")]
    [Arguments("""{"key":"LEAK_A","size":"OPEN_OLD"}""", """{"key": "LEAK_A", "size": "x"}""", """{"policy": {"key": true}}""")]
    public void OtherForms_MarkAdded_HideOnlyUnchangedValues(string oldValue, string newValue, string marks)
    {
        var plan = Plan("custom_thing", Generic, ["update"], With("""{"policy": TEXT}""", oldValue), $$"""{"policy": {{newValue}}}""", "{}", marks);

        foreach (var report in Reports(plan))
        {
            report.Should().NotContain("LEAK").And.Contain("OPEN_OLD");
        }
    }

    /// <summary>
    /// Verifies that the drift section hides what only the planned change marks.
    /// </summary>
    [Test]
    public void Drift_MarkAddedByThePlannedChange_HidesUnchangedValues()
    {
        const string state = """{"name": "a", "policy": TEXT}""";
        var drifted = New.Replace("LEAK_NEW", "OPEN_DRIFT", StringComparison.Ordinal);
        var drift = Resource(With(state, Old), With(state, drifted), "{}");
        var change = Resource(With(state, drifted), With(state, New), """{"policy": true}""");

        foreach (var report in Reports($$"""{"format_version": "1.2", "terraform_version": "1.14.0", "resource_drift": [{{drift}}], "resource_changes": [{{change}}]}"""))
        {
            report.Should().NotContain("LEAK").And.Contain("OPEN_OLD").And.Contain("OPEN_DRIFT");
        }
    }

    /// <summary>
    /// Verifies that the text keeps its format, so that only the hidden values differ from the plan.
    /// </summary>
    [Test]
    public void OldText_KeepsItsFormat()
    {
        var plan = Plan("custom_thing", Generic, ["update"], With("""{"policy": TEXT}""", """{ "a" : "LEAK",  "b" : 1.50, "c" : "<é>" }"""), With("""{"policy": TEXT}""", """{"a":"LEAK"}"""), "{}", """{"policy": true}""");

        Render(plan).Should().Contain("""{ "a" : "(sensitive)",  "b" : 1.50, "c" : "<é>" }""");
    }

    /// <summary>
    /// Verifies that values without a mark stay visible: a removed mark hides the old text only, and a value that the new
    /// state also shows in another element is public.
    /// </summary>
    [Test]
    public void ValuesWithoutMark_StayVisible()
    {
        const string state = """{"policy": TEXT}""";
        foreach (var report in Reports(Plan("custom_thing", Generic, ["update"], With(state, """{"a":"LEAK","b":"same"}"""), With(state, """{"a":"OPEN_NEW","b":"same"}"""), """{"policy": true}""", "{}")))
        {
            report.Should().NotContain("LEAK").And.Contain("OPEN_NEW").And.Contain("same");
        }

        const string list = """{"documents": [TEXT, {"x": 1}]}""";
        var after = $$"""{"documents": [{{Text("""{"a":"OPEN_SHARED","b":"LEAK"}""")}}, {{Text("""{"a":"OPEN_SHARED"}""")}}]}""";
        foreach (var report in Reports(Plan("custom_thing", Generic, ["update"], With(list, """{"a":"OPEN_SHARED","b":"LEAK"}"""), after, "{}", """{"documents": [true, false]}""")))
        {
            report.Should().NotContain("LEAK").And.Contain("OPEN_SHARED");
        }
    }

    /// <summary>
    /// Verifies that <c>--show-sensitive</c> changes no text.
    /// </summary>
    [Test]
    public void ShowSensitive_ShowsTheValues()
    {
        const string state = """{"policy": TEXT}""";

        Render(Plan("custom_thing", Generic, ["update"], With(state, Old), With(state, New), "{}", """{"policy": true}"""), "--show-sensitive")
            .Should().Contain("LEAK_SAME").And.NotContain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a text with half of a surrogate pair, which is valid JSON but no valid text, does not end the run.
    /// </summary>
    [Test]
    public void UnreadableEscape_IsShownAsOneValue()
    {
        const string state = """{"policy": TEXT}""";

        Render(Plan("custom_thing", Generic, ["update"], With(state, """{"a":"\ud800","b":"OPEN_OLD"}"""), With(state, """{"a":"\ud800"}"""), "{}", """{"policy": true}"""))
            .Should().Contain("OPEN_OLD");
    }

    /// <summary>
    /// Verifies that such a text in another attribute, next to a JSON text with a hidden value, does not end the masking.
    /// </summary>
    [Test]
    public void UnreadableSibling_StaysAsItIs()
    {
        using var state = JsonDocument.Parse("""{"odd": "\ud800", "policy": "{\"a\":\"LEAK\"}"}""");
        using var sensitive = JsonDocument.Parse("""{"policy": {"a": true}}""");

        SensitiveTextMask.MaskState(state.RootElement.GetRawText(), SensitiveMarkJson.Read(sensitive.RootElement), [])
            .Should().Contain("\\ud800").And.NotContain("LEAK");
    }

    /// <summary>
    /// Verifies that marks below a text that is no JSON hide the whole text, also next to a JSON text with a hidden value.
    /// </summary>
    [Test]
    public void MarksBelowPlainText_HideTheText()
    {
        const string before = """{"plain": "LEAK_{", "policy": "{\"a\":\"LEAK\",\"b\":\"OPEN_OLD\"}"}""";
        const string after = """{"plain": "x", "policy": "{\"a\":\"LEAK\"}"}""";

        foreach (var report in Reports(Plan("custom_thing", Generic, ["update"], before, after, """{"plain": {"x": true}}""", """{"policy": true}""")))
        {
            report.Should().NotContain("LEAK").And.Contain("OPEN_OLD");
        }
    }

    /// <summary>
    /// Renders a plan in both formats.
    /// </summary>
    private static string[] Reports(string plan)
        => [Render(plan), Render(plan, "--show-unchanged-values"), HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan), mappingPath: null).Html];

    /// <summary>
    /// Returns a state with a JSON text.
    /// </summary>
    private static string With(string state, string json) => state.Replace("TEXT", Text(json), StringComparison.Ordinal);

    /// <summary>
    /// Returns JSON as a JSON string.
    /// </summary>
    private static string Text(string json) => "\"" + JsonEncodedText.Encode(json) + "\"";

    /// <summary>
    /// Returns an update without marks in its old state.
    /// </summary>
    private static string Resource(string before, string after, string afterSensitive)
        => $$"""
        {
          "address": "custom_thing.ex", "mode": "managed", "type": "custom_thing", "name": "ex", "provider_name": "{{Generic}}",
          "change": {"actions": ["update"], "before": {{before}}, "after": {{after}}, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {{afterSensitive}}}
        }
        """;
}
