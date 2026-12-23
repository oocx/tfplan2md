using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Unit tests for <see cref="SensitiveSameValue"/>, the rule that hides an old value that is sensitive now.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class SensitiveSameValueTests
{
    /// <summary>
    /// Verifies the marks of the older state.
    /// </summary>
    /// <param name="newer">The newer state.</param>
    /// <param name="newerMarks">The marks in the newer state.</param>
    /// <param name="older">The older state.</param>
    /// <param name="expected">The expected marks in the older state.</param>
    [Test]
    [DisplayName("$newer / $older")]
    [Arguments("""{"a":"x"}""", """{"a":true}""", """{"a":"x"}""", """{"a":true}""")]
    [Arguments("""{"a":"x"}""", """{"a":true}""", """{"a":"y"}""", "{}")]
    [Arguments("""{"a":"x"}""", "{}", """{"a":"x"}""", "{}")]
    [Arguments("""{"a":"x"}""", """{"a":true}""", """{"b":"x"}""", "{}")]
    [Arguments("""{"a":["p","x"]}""", """{"a":[false,true]}""", """{"a":["x","p"]}""", """{"a":[true]}""")]
    [Arguments("""{"a":[{"v":"x"}]}""", """{"a":true}""", """{"a":[{"v":"p"},{"v":"x"}]}""", """{"a":[false,{"v":true}]}""")]
    [Arguments("""{"a":[{"v":"x"},{"v":"x"}]}""", """{"a":[{"v":true},{}]}""", """{"a":[{"v":"x"}]}""", "{}")]
    [Arguments("""{"a":5,"b":true,"c":""}""", "true", """{"a":5,"b":true,"c":""}""", """{"a":true,"b":true,"c":true}""")]
    [Arguments("""{"a.b":"y","a":{"b":"x"}}""", """{"a":{"b":true}}""", """{"a.b":"x","a":{"b":"z"}}""", "{}")]
    [Arguments("[false,true]", "[false,true]", "[true]", "[true]")]
    public void Hide_ValueMarkedInNewerState_MarksOnlyTheSameOldValue(string newer, string newerMarks, string older, string expected)
    {
        var olderMarks = SensitiveMarkJson.Read(Json("{}"));

        SensitiveSameValue.Hide(Json(newer), SensitiveMarkJson.Read(Json(newerMarks)), Json(older), olderMarks);

        MarkedPaths(SensitiveMarkJson.ToJson(olderMarks), string.Empty).Should().Equal(MarkedPaths(Json(expected), string.Empty));
    }

    /// <summary>
    /// Verifies that unmarked structures stay valid Terraform marks when written back.
    /// </summary>
    [Test]
    public void ToJson_RoundTrip_KeepsMarks()
    {
        const string marks = """{"a":[true,{"b":true}],"c":true}""";

        SensitiveMarkJson.ToJson(SensitiveMarkJson.Read(Json(marks))).GetRawText().Should().Be(marks);
        SensitiveMarkJson.Read(marks: null).HasMarks.Should().BeFalse();
    }

    /// <summary>
    /// Parses JSON.
    /// </summary>
    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Returns the paths of all marks, which leaves out how unmarked entries are written.
    /// </summary>
    private static List<string> MarkedPaths(JsonElement marks, string path) => marks.ValueKind switch
    {
        JsonValueKind.True => [path],
        JsonValueKind.Object => marks.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal).SelectMany(property => MarkedPaths(property.Value, $"{path}.{property.Name}")).ToList(),
        JsonValueKind.Array => marks.EnumerateArray().SelectMany((item, index) => MarkedPaths(item, $"{path}[{index}]")).ToList(),
        _ => []
    };
}
