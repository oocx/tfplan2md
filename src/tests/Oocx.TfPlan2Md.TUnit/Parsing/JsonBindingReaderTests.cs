using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Parsing;

/// <summary>
/// Tests every path rule and message form of <see cref="JsonBindingReader"/>. Complete messages of the old version are
/// compared in <see cref="JsonCompatibilityTests"/>.
/// Related feature: docs/features/170-reduce-binary-size/design.md (JSON binding).
/// </summary>
public class JsonBindingReaderTests
{
    /// <summary>Reads the test record.</summary>
    private static readonly JsonRecordBinding<Node> NodeBinding = new("Node", new Node(), StringComparer.OrdinalIgnoreCase)
    {
        ["text"] = static (ref reader, node) => node with { Text = reader.ReadString() },
        ["flag"] = static (ref reader, node) => node with { Flag = reader.ReadBoolean() },
        ["number"] = static (ref reader, node) => node with { Number = reader.ReadInt32() },
        ["any"] = static (ref reader, node) => node with { Any = reader.ReadOptionalElement() },
        ["child"] = static (ref reader, node) => node with { Child = reader.ReadRecord(NodeBinding!) },
        ["list"] = static (ref reader, node) => node with { List = reader.ReadList("List", static (ref element) => element.ReadRecord(NodeBinding!)) },
        ["map"] = static (ref reader, node) => node with { Map = reader.ReadMap("Map", static (ref element) => element.ReadRecord(NodeBinding!)) },
        ["elements"] = static (ref reader, node) => node with { Elements = reader.ReadMap("Elements", static (ref element) => element.ReadElement()) },
    };

    [Test]
    public void ReadDocument_AllKinds_ReturnsValues()
    {
        var node = Read("""
            {"text":"ab","flag":true,"number":-3,"any":[1],"ignored":{"text":"x"},"child":{},"list":[{"number":1},null],"map":{"a":{"flag":false},"b":null},"elements":{"n":null}}
            """)!;

        node.Text.Should().Be("ab");
        node.Flag.Should().BeTrue();
        node.Number.Should().Be(-3);
        node.Any!.Value.GetArrayLength().Should().Be(1);
        node.Child.Should().Be(new Node());
        node.List.Should().Equal(new Node { Number = 1 }, null);
        node.Map.Should().HaveCount(2);
        node.Map!["a"]!.Flag.Should().BeFalse();
        node.Map["b"].Should().BeNull();
        node.Elements!["n"].ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Test]
    public void ReadDocument_NullValues_ReturnsNull()
    {
        Read("null").Should().BeNull();
        Read("""{"text":null,"flag":null,"number":null,"any":null,"child":null,"list":null,"map":null,"elements":null}""").Should().Be(new Node());
    }

    [Test]
    public void ReadDocument_RepeatedNames_LastValueWins()
    {
        Read("""{"text":"a","TEXT":"b"}""")!.Text.Should().Be("b");
        Read("""{"TEXT":"b","text":null}""")!.Text.Should().BeNull();
        Read("""{"elements":{"a":1,"A":2,"a":3}}""")!.Elements.Should().HaveCount(2);
    }

    /// <summary>The path at which a syntax error is reported.</summary>
    [Test]
    [Arguments("", "$")]
    [Arguments("{", "$")]
    [Arguments("{} x", "$")]
    [Arguments("{}\n{}", "$")]
    [Arguments("""{"text":""", "$.text")]
    [Arguments("""{"Text":x""", "$.Text")]
    [Arguments("""{"text":"a",}""", "$")]
    [Arguments("""{"any":{"a":[1,}""", "$.any")]
    [Arguments("""{"ignored":{"a":[1,}""", "$.ignored")]
    [Arguments("""{"list":[""", "$.list[0]")]
    [Arguments("""{"list":[{},""", "$.list[1]")]
    [Arguments("""{"list":[{} x""", "$.list[1]")]
    [Arguments("""{"list":[{"text":"a",}""", "$.list[0]")]
    [Arguments("""{"list":[{"child":{"text":x""", "$.list[0].child.text")]
    [Arguments("""{"list":[]x""", "$")]
    [Arguments("""{"map":{""", "$.map")]
    [Arguments("""{"map":{"a.b":{},}""", "$.map['a.b']")]
    [Arguments("""{"map":{"a":{"list":[{},x""", "$.map.a.list[1]")]
    public void ReadDocument_SyntaxError_ReportsPath(string json, string path)
    {
        var exception = ReadError(json);

        exception.Path.Should().Be(path);
        exception.Message.Should().EndWith($" Path: {path} | LineNumber: {exception.LineNumber} | BytePositionInLine: {exception.BytePositionInLine}.");
        exception.Message.Split("LineNumber:").Should().HaveCount(2);
    }

    /// <summary>Text after a document that is a map is reported at the last key, unlike after a record.</summary>
    [Test]
    [Arguments("""{"a":"1","b.c":"2"} x""", "$['b.c']")]
    [Arguments("{} x", "$")]
    public void ReadDocument_TextAfterRootMap_ReportsLastKey(string json, string path)
    {
        var read = () => JsonBindingReader.ReadDocument(Encoding.UTF8.GetBytes(json), static (ref reader) => reader.ReadTextMap());

        read.Should().ThrowExactly<JsonException>().Which.Path.Should().Be(path);
    }

    /// <summary>The type and the position that are reported for a value of the wrong kind.</summary>
    [Test]
    [Arguments("[]", "Node", "$", 0, 1)]
    [Arguments("""{"text":1}""", "System.String", "$.text", 0, 9)]
    [Arguments("""{"flag":"true"}""", "System.Nullable`1[System.Boolean]", "$.flag", 0, 14)]
    [Arguments("""{"number":1.0}""", "System.Nullable`1[System.Int32]", "$.number", 0, 13)]
    [Arguments("""{"number":2147483648}""", "System.Nullable`1[System.Int32]", "$.number", 0, 20)]
    [Arguments("""{"number":"1"}""", "System.Nullable`1[System.Int32]", "$.number", 0, 13)]
    [Arguments("""{"list":{}}""", "List", "$.list", 0, 9)]
    [Arguments("""{"list":[null,1]}""", "Node", "$.list[1]", 0, 15)]
    [Arguments("""{"map":[]}""", "Map", "$.map", 0, 8)]
    [Arguments("""{"map":{"a":{},"b":[]}}""", "Node", "$.map.b", 0, 20)]
    [Arguments("{\r\n\"child\":\n\n  {\"text\":\"\u00FC\", \"flag\":1}}", "System.Nullable`1[System.Boolean]", "$.child.flag", 3, 24)]
    [Arguments("""{"text":"\ud800"}""", "System.String", "$.text", 0, 16)]
    [Arguments("""{"child":{"\ud800":1}}""", "Node", "$.child", 0, 19)]
    [Arguments("""{"map":{"\ud800":1}}""", "System.String", "$.map", 0, 17)]
    public void ReadDocument_WrongType_ReportsTypeAndPosition(string json, string type, string path, int line, int position)
    {
        var exception = ReadError(json);

        exception.Message.Should().Be($"DeserializeUnableToConvertValue, {type} Path: {path} | LineNumber: {line} | BytePositionInLine: {position}.");
        (exception.Path, exception.LineNumber, exception.BytePositionInLine).Should().Be((path, line, position));
    }

    /// <summary>Every character is written into the path like the framework's serializer writes it.</summary>
    [Test]
    public void ReadDocument_NameWithAnyCharacter_PathEqualsSerializer()
    {
        for (var character = 0; character <= char.MaxValue; character++)
        {
            if (!char.IsSurrogate((char)character))
            {
                AssertPathEqualsSerializer($"a{(char)character}b");
            }
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("a'b\\c'")]
    [Arguments("\U0001F600")]
    [Arguments("$")]
    [Arguments("0")]
    public void ReadDocument_SpecialName_PathEqualsSerializer(string name)
    {
        AssertPathEqualsSerializer(name);
    }

    /// <summary>Compares the path to a wrong value below a name.</summary>
    private static void AssertPathEqualsSerializer(string name)
    {
        var json = $"{{{JsonSerializer.Serialize(name)}:1}}";
        var expected = string.Empty;
        try
        {
            _ = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        }
        catch (JsonException exception)
        {
            expected = exception.Path!;
        }

        var actual = string.Empty;
        try
        {
            _ = JsonBindingReader.ReadDocument(Encoding.UTF8.GetBytes(json), static (ref reader) => reader.ReadTextMap());
        }
        catch (JsonException exception)
        {
            actual = exception.Path!;
        }

        if (expected.Length == 0 || actual != expected)
        {
            Assert.Fail($"The path is '{actual}' instead of '{expected}'.");
        }
    }

    /// <summary>Reads a document.</summary>
    private static Node? Read(string json)
        => JsonBindingReader.ReadDocument(Encoding.UTF8.GetBytes(json), static (ref reader) => reader.ReadRecord(NodeBinding));

    /// <summary>Reads a document that has an error.</summary>
    private static JsonException ReadError(string json)
        => new Action(() => Read(json)).Should().ThrowExactly<JsonException>().Which;

    /// <summary>A record with one property of each supported kind.</summary>
    private sealed record Node
    {
        public string? Text { get; init; }

        public bool? Flag { get; init; }

        public int? Number { get; init; }

        public JsonElement? Any { get; init; }

        public Node? Child { get; init; }

        public List<Node?>? List { get; init; }

        public Dictionary<string, Node?>? Map { get; init; }

        public Dictionary<string, JsonElement>? Elements { get; init; }
    }
}
