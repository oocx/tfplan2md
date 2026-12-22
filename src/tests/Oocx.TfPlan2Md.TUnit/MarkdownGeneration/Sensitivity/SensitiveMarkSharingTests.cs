using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Unit tests for <see cref="SensitiveMarkSharing"/>, the rule that hides a value in both states when one marks it.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class SensitiveMarkSharingTests
{
    /// <summary>
    /// Verifies which marks each state has after sharing.
    /// </summary>
    /// <param name="before">The before state.</param>
    /// <param name="beforeMarks">The marks in the before state.</param>
    /// <param name="after">The after state.</param>
    /// <param name="afterMarks">The marks in the after state.</param>
    /// <param name="expectedBefore">The expected marks in the before state.</param>
    /// <param name="expectedAfter">The expected marks in the after state.</param>
    [Test]
    [DisplayName("$before / $after")]
    [Arguments("""{"a":"x"}""", """{"a":true}""", """{"a":"y"}""", "{}", """{"a":true}""", """{"a":true}""")]
    [Arguments("""{"a":"x"}""", """{"a":true}""", """{"b":"y"}""", "{}", """{"a":true}""", """{"a":true}""")]
    [Arguments("""{"a":[{"id":"a","v":"x"},{"id":"b","v":"p"}]}""", """{"a":[{"v":true},{}]}""", """{"a":[{"id":"b","v":"p"},{"id":"a","v":"y"}]}""", """{"a":[{},{"v":true}]}""", """{"a":[{"v":true},{}]}""", """{"a":[{},{"v":true}]}""")]
    [Arguments("""{"p":"x","q":["z"]}""", """{"p":true}""", """{"p":null,"q":["z","x"]}""", "{}", """{"p":true}""", """{"p":true,"q":[false,true]}""")]
    [Arguments("""{"a":"x"}""", """{"a":true}""", """{"a":null}""", "{}", """{"a":true}""", """{"a":true}""")]
    [Arguments("""{"a":["x","y"]}""", """{"a":[true,false]}""", """{"a":["y","x"]}""", "{}", """{"a":[true,false]}""", "{}")]
    [Arguments("""{"a":[["x"],["y"]]}""", """{"a":[true,false]}""", """{"a":[["y"],["x"]]}""", "{}", """{"a":[true,false]}""", """{"a":[false,true]}""")]
    [Arguments("""{"a":[{"v":"x"},{"v":"x"}]}""", """{"a":[{},{"v":true}]}""", """{"a":[{"v":"x"},{"v":"x"}]}""", """{"a":[{"v":true},{}]}""", """{"a":[{},{"v":true}]}""", """{"a":[{"v":true},{}]}""")]
    [Arguments("""{"a":[{"v":"x"},{"v":"x"}]}""", """{"a":[{},{"v":true}]}""", """{"a":[{"v":"x"}]}""", "{}", """{"a":[{},{"v":true}]}""", "{}")]
    [Arguments("""{"a":[{"v":"x"}]}""", """{"a":[{"v":true}]}""", """{"a":[{"v":"x"},{"v":"x"}]}""", "{}", """{"a":[{"v":true}]}""", """{"a":[{"v":true},{"v":true}]}""")]
    [Arguments("""{"a":["x"]}""", """{"a":[true]}""", """{"a":"[\"x\"]"}""", "{}", """{"a":true}""", """{"a":true}""")]
    [Arguments("""{"a":[{"v":"x"}]}""", """{"a":[{"v":true}]}""", """{"a":[{"v":"y"}]}""", "{}", """{"a":[{"v":true}]}""", """{"a":[{"v":true}]}""")]
    [Arguments("""{"a":[{"name":"N","v":"x"}]}""", """{"a":[{"v":true}]}""", """{"a":[{"name":"o","v":"z"},{"name":"n","v":"y"}]}""", "{}", """{"a":[{"v":true}]}""", """{"a":[{},{"v":true}]}""")]
    [Arguments("""{"a":[{"name":"o","v":"x"}]}""", """{"a":[{"v":true}]}""", """{"a":[{"name":"n","v":"x"}]}""", "{}", """{"a":[{"v":true}]}""", """{"a":[{"v":true}]}""")]
    [Arguments("""{"a":[{"name":"n","v":"x"}]}""", """{"a":true}""", """{"a":[{"name":"n","v":"y"}]}""", """{"a":[{"v":true}]}""", """{"a":true}""", """{"a":[{"v":true}]}""")]
    [Arguments("""{"a":[{"name":"n","v":"x"}]}""", """{"a":true}""", """{"a":[{"name":"n","v":"y"}]}""", "{}", """{"a":true}""", """{"a":true}""")]
    public void Share_MarkInOneState_ReachesTheSameValueInTheOther(
        string before,
        string beforeMarks,
        string after,
        string afterMarks,
        string expectedBefore,
        string expectedAfter)
    {
        var left = SensitiveMarkJson.Read(Json(beforeMarks));
        var right = SensitiveMarkJson.Read(Json(afterMarks));

        SensitiveMarkSharing.Share(Json(before), left, Json(after), right);

        MarkedPaths(SensitiveMarkJson.ToJson(left), string.Empty).Should().Equal(MarkedPaths(Json(expectedBefore), string.Empty));
        MarkedPaths(SensitiveMarkJson.ToJson(right), string.Empty).Should().Equal(MarkedPaths(Json(expectedAfter), string.Empty));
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
