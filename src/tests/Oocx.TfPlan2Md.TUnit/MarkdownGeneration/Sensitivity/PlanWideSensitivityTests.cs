using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Regression tests for values that one part of a plan marks sensitive and another part, such as the resource drift, the
/// prior state or the other side of an output, carries without a mark.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class PlanWideSensitivityTests
{
    /// <summary>
    /// Verifies that an output stays hidden in the plan that adds or removes its mark.
    /// </summary>
    /// <param name="beforeSensitive">The mark before the change.</param>
    /// <param name="afterSensitive">The mark after the change.</param>
    [Test]
    [Arguments("true", "false", "PUBLIC_NEW")]
    [Arguments("false", "true", "(sensitive value)")]
    public void Output_MarkedInOneState_FollowsTheNewState(string beforeSensitive, string afterSensitive, string expected)
    {
        var markdown = Render($$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [],
          "output_changes": {
            "connection": {
              "actions": ["update"],
              "before": "LEAK_OLD",
              "after": "{{(afterSensitive == "true" ? "LEAK_NEW" : "PUBLIC_NEW")}}",
              "after_unknown": false,
              "before_sensitive": {{beforeSensitive}},
              "after_sensitive": {{afterSensitive}}
            }
          }
        }
        """);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("connection").And.Contain(expected);
    }

    /// <summary>
    /// Verifies that the drift section does not show a value that the planned change marks as sensitive, and that other
    /// values of the same attribute stay visible.
    /// </summary>
    [Test]
    public void Drift_SameValueMarkedInPlannedChange_IsHidden()
    {
        const string old = """{"name":"thing","items":[{"name":"a","token":"public-old"},{"name":"b","token":"plain-1"}]}""";
        const string actual = """{"name":"thing","items":[{"name":"a","token":"LEAK"},{"name":"b","token":"plain-2"}]}""";
        const string planned = """{"name":"thing","items":[{"name":"b","token":"plain-3"},{"name":"a","token":"LEAK"}]}""";

        var markdown = Render($$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_drift": [{{Resource(old, actual, "{}", "{}")}}],
          "resource_changes": [{{Resource(actual, planned, "{}", """{"items":[{},{"token":true}]}""")}}]
        }
        """);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("Drift").And.Contain("public-old").And.Contain("plain-1").And.Contain("plain-3").And.Contain("(sensitive)");
    }

    /// <summary>
    /// Verifies that a value of the drift that is marked there does not hide a new value without a mark.
    /// </summary>
    [Test]
    public void PlannedChange_MarkRemovedAfterDrift_ShowsNewValue()
    {
        const string marks = """{"token":true}""";

        var markdown = Render($$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_drift": [{{Resource("""{"token":"LEAK_1"}""", """{"token":"LEAK_2"}""", marks, marks)}}],
          "resource_changes": [{{Resource("""{"token":"LEAK_2"}""", """{"token":"public-new"}""", marks, "{}")}}]
        }
        """);

        markdown.Should().NotContain("LEAK");
        markdown.Should().Contain("| token | `(sensitive)` | `public-new` |");
    }

    /// <summary>
    /// Verifies that the drift section does not take a resource name from the prior state, which has no mark, when the
    /// change or the drift marks the name.
    /// </summary>
    [Test]
    public void DriftName_UnmarkedInPriorState_IsHidden()
    {
        const string id = "22222222-2222-2222-2222-222222222222";
        const string member = "44444444-4444-4444-4444-444444444444";
        const string planned = $$"""{"display_name":"LEAK_NAME","object_id":"{{id}}","members":[]}""";
        const string actual = $$"""{"display_name":"LEAK_NAME","object_id":"{{id}}","members":["{{member}}"]}""";
        const string group = """ "address": "azuread_group.ex", "mode": "managed", "type": "azuread_group", "name": "ex", "provider_name": "registry.terraform.io/hashicorp/azuread" """;

        var markdown = Render($$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_drift": [
            { {{group}}, "change": { "actions": ["update"], "before": {{planned}}, "after": {{actual}}, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {} } }
          ],
          "resource_changes": [
            { {{group}}, "change": { "actions": ["update"], "before": {{actual}}, "after": {{planned}}, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {"display_name":true} } }
          ],
          "prior_state": {
            "format_version": "1.0",
            "values": { "root_module": { "resources": [ { {{group}}, "values": {{actual}}, "sensitive_values": {} } ] } }
          }
        }
        """);

        markdown.Should().NotContain("LEAK");
        markdown[markdown.IndexOf("Drift Detected", StringComparison.Ordinal)..].Should().Contain("azuread_group.ex").And.Contain(member);
    }

    /// <summary>
    /// Builds one entry of <c>resource_drift</c> or <c>resource_changes</c> whose states have the same marks.
    /// </summary>
    private static string Resource(string before, string after, string beforeMarks, string afterMarks)
        => $$"""
        {
          "address": "foo_thing.ex", "mode": "managed", "type": "foo_thing", "name": "ex",
          "provider_name": "registry.terraform.io/acme/foo",
          "change": { "actions": ["update"], "before": {{before}}, "after": {{after}}, "after_unknown": {}, "before_sensitive": {{beforeMarks}}, "after_sensitive": {{afterMarks}} }
        }
        """;
}
