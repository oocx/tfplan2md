using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Secret-leak regression tests for AzApi payloads that the plan holds as JSON text (<c>body = jsonencode(...)</c>) and
/// marks in one state only: every value inside the text follows the rule of item 173 on its own.
/// Related issue: docs/issues/174-json-text-leak-and-duplicate-variables/analysis.md.
/// </summary>
public class AzApiJsonTextSensitivityTests
{
    /// <summary>Provider name of the AzApi provider.</summary>
    private const string AzApi = "registry.terraform.io/azure/azapi";

    /// <summary>Marks the whole body.</summary>
    private const string BodyMark = """{"body": true}""";

    /// <summary>The body before the change.</summary>
    private const string OldBody = """{"properties":{"password":"LEAK_SAME","port":1.0,"tags":["LEAK_ITEM"],"pin":"OPEN_OLD"}}""";

    /// <summary>The body after the change.</summary>
    private const string NewBody = """{"properties":{"password":"LEAK_SAME","port":1,"tags":["LEAK_ITEM"],"pin":"LEAK_NEW"}}""";

    /// <summary>The GUID in the condition of the role assignment.</summary>
    private const string ConditionGuid = "8e3af657-a8ff-443c-a75c-2fe8c4bcb635";

    /// <summary>
    /// Verifies that a mark added to the body hides the unchanged values on both sides and keeps the old public value.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="oldIsText">Whether the old body is JSON text.</param>
    /// <param name="newIsText">Whether the new body is JSON text.</param>
    [Test]
    [Arguments("azapi_resource", true, true)]
    [Arguments("azapi_resource", true, false)]
    [Arguments("azapi_resource", false, true)]
    [Arguments("azapi_update_resource", true, true)]
    public void Body_MarkAdded_HidesUnchangedValuesInTheOldText(string type, bool oldIsText, bool newIsText)
    {
        var plan = Plan(type, AzApi, ["update"], State(OldBody, oldIsText), State(NewBody, newIsText), "{}", BodyMark);

        foreach (var markdown in new[] { Render(plan), Render(plan, "--show-unchanged-values") })
        {
            var block = ResourceBlock(markdown, "ex");
            markdown.Should().NotContain("LEAK");
            block.Should().Contain("| password | (sensitive) | (sensitive) |");
            block.Should().Contain("| port | (sensitive) | (sensitive) |", "1.0 and 1 are the same number");
            block.Should().Contain("| pin | `OPEN_OLD` | `(sensitive)` |");
        }
    }

    /// <summary>
    /// Verifies that the output of a resource follows the same rule as the body.
    /// </summary>
    [Test]
    public void Output_MarkAdded_HidesUnchangedValuesInTheOldText()
    {
        var before = $$"""{"type": "Microsoft.Test/things@2024-01-01", "name": "thing", "output": {{Text(OldBody)}}}""";
        var after = $$"""{"type": "Microsoft.Test/things@2024-01-01", "name": "thing", "output": {{Text(NewBody)}}}""";

        var markdown = Render(Plan("azapi_resource", AzApi, ["update"], before, after, "{}", """{"output": true}"""));

        markdown.Should().NotContain("LEAK").And.Contain("OPEN_OLD");
    }

    /// <summary>
    /// Verifies that escaped characters do not make equal values look different.
    /// </summary>
    [Test]
    public void Body_SameValueWithOtherEscapes_IsHidden()
    {
        var before = State("""{"properties":{"password":"LEAK\u003cA\u003e","pin":"OPEN_OLD"}}""", isText: true);
        var after = State("""{"properties":{"password":"LEAK<A>","pin":"x"}}""", isText: true);

        Render(Plan("azapi_resource", AzApi, ["update"], before, after, "{}", BodyMark)).Should().NotContain("LEAK").And.Contain("OPEN_OLD");
    }

    /// <summary>
    /// Verifies that a removed mark hides the old state only.
    /// </summary>
    [Test]
    public void Body_MarkRemoved_ShowsTheNewValues()
    {
        var before = State("""{"properties":{"password":"LEAK_OLD","pin":"same"}}""", isText: true);
        var after = State("""{"properties":{"password":"OPEN_NEW","pin":"same"}}""", isText: true);

        var markdown = Render(Plan("azapi_resource", AzApi, ["update"], before, after, BodyMark, "{}"));

        markdown.Should().NotContain("LEAK").And.Contain("| password | `(sensitive)` | `OPEN_NEW` |");
    }

    /// <summary>
    /// Verifies that <c>--show-sensitive</c> shows every changed value.
    /// </summary>
    [Test]
    public void Body_ShowSensitive_ShowsTheValues()
    {
        var plan = Plan("azapi_resource", AzApi, ["update"], State(OldBody, isText: true), State(NewBody, isText: true), "{}", BodyMark);

        Render(plan, "--show-sensitive").Should().Contain("LEAK_NEW").And.Contain("OPEN_OLD").And.NotContain("(sensitive)");
    }

    /// <summary>
    /// Verifies that the condition section of a role assignment shows neither the unchanged condition nor its GUIDs.
    /// </summary>
    /// <param name="option">An additional option, or an empty text.</param>
    [Test]
    [Arguments("")]
    [Arguments("--show-unchanged-values")]
    [Arguments("--debug")]
    public void RoleAssignmentCondition_MarkAdded_IsHidden(string option)
    {
        var markdown = Render(
            Plan("azapi_resource", AzApi, ["update"], RoleAssignment("OPEN_OLD", "1.0"), RoleAssignment("new", "2.0"), "{}", BodyMark),
            option.Length == 0 ? [] : [option]);

        markdown.Should().NotContain(ConditionGuid).And.NotContain("ForAnyOfAnyValues");
        markdown.Should().Contain("OPEN_OLD");
    }

    /// <summary>
    /// Verifies that the drift section, which shows the text as one value, hides the whole text when a value in it is
    /// hidden, whether the drift or only the planned change has the mark.
    /// </summary>
    /// <param name="driftMarks">The marks after the drift.</param>
    [Test]
    [Arguments(BodyMark)]
    [Arguments("{}")]
    public void Drift_TextWithHiddenValue_IsHidden(string driftMarks)
    {
        var drift = Resource(State(OldBody, isText: true), State(NewBody, isText: true), driftMarks);
        var change = Resource(State(NewBody, isText: true), State(NewBody.Replace("LEAK_NEW", "LEAK_NEXT", StringComparison.Ordinal), isText: true), BodyMark);

        var plan = $$"""{"format_version": "1.2", "terraform_version": "1.14.0", "resource_drift": [{{drift}}], "resource_changes": [{{change}}]}""";

        foreach (var report in new[] { Render(plan), HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan), mappingPath: null).Html })
        {
            report.Should().NotContain("LEAK_SAME").And.NotContain("LEAK_ITEM");
            report.Should().Contain("Drift").And.Contain("(sensitive)");
        }
    }

    /// <summary>
    /// Returns a state with a body.
    /// </summary>
    private static string State(string body, bool isText)
        => $$"""{"type": "Microsoft.Test/things@2024-01-01", "name": "thing", "body": {{(isText ? Text(body) : body)}}}""";

    /// <summary>
    /// Returns a role assignment with a condition that is the same in every state.
    /// </summary>
    private static string RoleAssignment(string description, string version)
    {
        const string condition = "@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {" + ConditionGuid + "}";
        var body = $$$"""{"properties":{"condition":"{{{condition}}}","conditionVersion":"{{{version}}}","description":"{{{description}}}"}}""";
        return $$"""{"type": "Microsoft.Authorization/roleAssignments@2022-04-01", "name": "assignment", "body": {{Text(body)}}}""";
    }

    /// <summary>
    /// Returns a resource change without marks in its old state.
    /// </summary>
    private static string Resource(string before, string after, string afterSensitive)
        => $$"""
        {
          "address": "azapi_resource.ex", "mode": "managed", "type": "azapi_resource", "name": "ex", "provider_name": "{{AzApi}}",
          "change": {"actions": ["update"], "before": {{before}}, "after": {{after}}, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {{afterSensitive}}}
        }
        """;

    /// <summary>
    /// Returns JSON as a JSON string.
    /// </summary>
    private static string Text(string json) => "\"" + JsonEncodedText.Encode(json) + "\"";
}
