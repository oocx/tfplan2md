using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Secret-leak regression tests for output values whose sensitivity marks sit inside arrays (D8).
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
public class OutputSensitivityTests
{
    /// <summary>
    /// Verifies that an output whose sensitivity marker is an array with a sensitive element is masked, also when the
    /// array sits inside an object.
    /// </summary>
    [Test]
    public void BuildOutputs_ArrayElementSensitive_MasksOutput()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [],
          "output_changes": {
            "list_output": {
              "actions": ["update"],
              "before": ["LEAK_ELEM_OLD", "x"],
              "after": ["LEAK_ELEM_NEW", "y"],
              "after_unknown": false,
              "before_sensitive": [true, false],
              "after_sensitive": [true, false]
            },
            "nested_output": {
              "actions": ["create"],
              "before": null,
              "after": {"keys": ["LEAK_NESTED", "z"]},
              "after_unknown": false,
              "before_sensitive": false,
              "after_sensitive": {"keys": [true, false]}
            }
          }
        }
        """;

        var markdown = Render(planJson);

        markdown.Should().Contain("list_output");
        markdown.Should().Contain("nested_output");
        markdown.Should().NotContain("LEAK");
    }
}
