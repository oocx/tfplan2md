using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Parsing;

/// <summary>
/// Tests how <c>replace_paths</c> and <c>relevant_attributes[].attribute</c> are read.
/// Related feature: docs/features/011-replacement-reasons-and-summaries/specification.md.
/// </summary>
public class AttributePathReaderTests
{
    [Test]
    public void ReadPaths_Null_ReturnsNull()
    {
        ReadPaths("null").Should().BeNull();
    }

    /// <summary>
    /// The framework's serializer never asked the converter about a <c>null</c>, so the result is not an empty path.
    /// </summary>
    [Test]
    public void ReadPath_Null_ReturnsNull()
    {
        ReadPath("null").Should().BeNull();
    }

    /// <summary>
    /// Verifies that a value that is not an array throws a JsonException without a position.
    /// </summary>
    [Test]
    public void ReadPaths_NonArray_ThrowsJsonException()
    {
        var action = () => ReadPaths("{}");

        action.Should().Throw<JsonException>().WithMessage("replace_paths must be an array of arrays.");
    }

    [Test]
    public void ReadPath_NonArray_ThrowsJsonException()
    {
        var action = () => ReadPath("\"a\"");

        action.Should().Throw<JsonException>().WithMessage("relevant_attributes[].attribute must be an array.");
    }

    /// <summary>
    /// Verifies that entries that are not arrays are skipped.
    /// </summary>
    [Test]
    public void ReadPaths_NonArrayEntries_AreSkipped()
    {
        var result = ReadPaths("[\"skip\", [\"name\", 1], null]");

        result.Should().ContainSingle().Which.Should().Equal("name", 1);
    }

    /// <summary>
    /// Verifies that common segment types are converted (string, int, long, double, bool, null).
    /// </summary>
    [Test]
    public void ReadPaths_CommonSegmentTypes_AreConverted()
    {
        var segments = ReadPaths("[[\"name\", 1, 2147483648, 1.25, true, false, null]]")!.Single();

        segments.Should().HaveCount(7);
        segments[0].Should().Be("name");
        segments[1].Should().BeOfType<int>().Which.Should().Be(1);
        segments[2].Should().BeOfType<long>().Which.Should().Be(2147483648L);
        segments[3].Should().BeOfType<double>().Which.Should().Be(1.25d);
        segments[4].Should().BeOfType<bool>().Which.Should().BeTrue();
        segments[5].Should().BeOfType<bool>().Which.Should().BeFalse();
        segments[6].Should().BeOfType<string>().Which.Should().Be(string.Empty);
    }

    /// <summary>
    /// Verifies that an object or a list, which is no name and can hold values, does not become a text.
    /// </summary>
    [Test]
    public void ReadPath_ObjectAndArraySegments_StayJson()
    {
        var segments = ReadPath("[{\"a\": 1}, [ 2 ], 2.5, 1e400]")!;

        segments[0].Should().BeOfType<JsonElement>().Which.ValueKind.Should().Be(JsonValueKind.Object);
        segments[1].Should().BeOfType<JsonElement>().Which.ValueKind.Should().Be(JsonValueKind.Array);
        segments.Skip(2).Should().Equal(2.5d, double.PositiveInfinity);
    }

    /// <summary>Reads a <c>replace_paths</c> value.</summary>
    private static IReadOnlyList<IReadOnlyList<object>>? ReadPaths(string json)
        => JsonBindingReader.ReadDocument(Encoding.UTF8.GetBytes(json), static (ref reader) => AttributePathReader.ReadPaths(ref reader));

    /// <summary>Reads an <c>attribute</c> value.</summary>
    private static IReadOnlyList<object>? ReadPath(string json)
        => JsonBindingReader.ReadDocument(Encoding.UTF8.GetBytes(json), static (ref reader) => AttributePathReader.ReadPath(ref reader));
}
