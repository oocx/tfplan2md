using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reads JSON in document order into records, lists and maps, and reports errors like the framework's JSON serializer.
/// </summary>
/// <remarks>
/// The serializer itself is not used because it adds more than 500 KB to the native binary.
/// Related decision: docs/adr-015-size-sensitive-framework-features.md.
/// Related feature: docs/features/170-reduce-binary-size/design.md (JSON binding).
/// </remarks>
internal ref struct JsonBindingReader
{
    /// <summary>The type name in the message for a value that is not a string.</summary>
    private const string StringType = "System.String";

    /// <summary>The whole document, needed for the position of a wrong value.</summary>
    private readonly ReadOnlySpan<byte> _json;

    /// <summary>The path of the value that is being read.</summary>
    private readonly JsonBindingPath _path;

    /// <summary>The tokenizer.</summary>
    private Utf8JsonReader _reader;

    /// <summary>Initializes a new instance of the <see cref="JsonBindingReader"/> struct.</summary>
    /// <param name="json">The UTF-8 document without a byte order mark.</param>
    private JsonBindingReader(ReadOnlySpan<byte> json)
    {
        _json = json;
        _path = new JsonBindingPath();
        _reader = new Utf8JsonReader(json);
    }

    /// <summary>
    /// Reads a document.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="json">The UTF-8 document without a byte order mark.</param>
    /// <param name="readRoot">Reads the root value.</param>
    /// <returns>The result of <paramref name="readRoot"/>.</returns>
    /// <exception cref="JsonException">The text is not valid JSON, or a value has the wrong type.</exception>
    internal static T ReadDocument<T>(ReadOnlySpan<byte> json, JsonValueReader<T> readRoot)
    {
        var reader = new JsonBindingReader(json);
        try
        {
            reader._reader.Read();
            var result = readRoot(ref reader);

            // Reports text after the root value.
            reader._reader.Read();
            return result;
        }
        catch (JsonException exception) when (exception.Path is null && exception.LineNumber is not null)
        {
            throw JsonBindingError.AddPath(exception, reader._path);
        }
    }

    /// <summary>
    /// Reads an object into a record.
    /// </summary>
    /// <typeparam name="T">The type of the record.</typeparam>
    /// <param name="binding">The description of the record.</param>
    /// <returns>The record, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal T? ReadRecord<T>(JsonRecordBinding<T> binding)
        where T : class
    {
        if (!Enter(JsonTokenType.StartObject, binding.TypeName))
        {
            return null;
        }

        var record = binding.Empty;
        while (ReadNext(JsonTokenType.EndObject))
        {
            var name = GetText(binding.TypeName);
            _path.SetName(name);
            if (binding.Find(name) is { } readProperty)
            {
                _reader.Read();
                record = readProperty(ref this, record);
            }
            else
            {
                _reader.Skip();
            }

            _path.SetName(null);
        }

        return record;
    }

    /// <summary>
    /// Reads an array into a list.
    /// </summary>
    /// <typeparam name="T">The type of the elements.</typeparam>
    /// <param name="typeName">The full name of the list type, for error messages.</param>
    /// <param name="readElement">Reads one element.</param>
    /// <returns>The list, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal List<T>? ReadList<T>(string typeName, JsonValueReader<T> readElement)
    {
        if (!Enter(JsonTokenType.StartArray, typeName))
        {
            return null;
        }

        var list = new List<T>();
        while (ReadNext(JsonTokenType.EndArray))
        {
            list.Add(readElement(ref this));
            _path.CompleteElement();
        }

        return list;
    }

    /// <summary>
    /// Reads an object with arbitrary names into a map. The last value wins when a name is repeated.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="typeName">The full name of the map type, for error messages.</param>
    /// <param name="readValue">Reads one value.</param>
    /// <returns>The map, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal Dictionary<string, T>? ReadMap<T>(string typeName, JsonValueReader<T> readValue)
    {
        if (!Enter(JsonTokenType.StartObject, typeName))
        {
            return null;
        }

        var map = new Dictionary<string, T>();
        while (ReadNext(JsonTokenType.EndObject))
        {
            var name = GetText(StringType);

            // The name stays in the path after its value, unlike the name of a record property.
            _path.SetName(name);
            _reader.Read();
            map[name] = readValue(ref this);
        }

        return map;
    }

    /// <summary>Reads an object with arbitrary names and text values.</summary>
    /// <returns>The map, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal Dictionary<string, string>? ReadTextMap()
        => ReadMap("System.Collections.Generic.Dictionary`2[System.String,System.String]", static (ref value) => value.ReadString()!);

    /// <summary>Reads a text.</summary>
    /// <returns>The text, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal string? ReadString() => _reader.TokenType switch
    {
        JsonTokenType.Null => null,
        JsonTokenType.String => GetText(StringType),
        _ => throw CreateTypeException(StringType),
    };

    /// <summary>Reads a truth value.</summary>
    /// <returns>The value, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal readonly bool? ReadBoolean() => _reader.TokenType switch
    {
        JsonTokenType.Null => null,
        JsonTokenType.True => true,
        JsonTokenType.False => false,
        _ => throw CreateTypeException("System.Nullable`1[System.Boolean]"),
    };

    /// <summary>Reads an integer. A fraction, an exponent or a value outside the range is an error.</summary>
    /// <returns>The value, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal readonly int? ReadInt32()
    {
        if (_reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return _reader.TokenType == JsonTokenType.Number && _reader.TryGetInt32(out var value)
            ? value
            : throw CreateTypeException("System.Nullable`1[System.Int32]");
    }

    /// <summary>Reads a value of any kind without interpreting it.</summary>
    /// <returns>The value. A JSON <c>null</c> gives an element of kind <see cref="JsonValueKind.Null"/>.</returns>
    internal JsonElement ReadElement() => JsonElement.ParseValue(ref _reader);

    /// <summary>Reads an optional value of any kind without interpreting it.</summary>
    /// <returns>The value, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal JsonElement? ReadOptionalElement() => _reader.TokenType == JsonTokenType.Null ? null : ReadElement();

    /// <summary>Skips a value of any kind.</summary>
    /// <returns><c>false</c> when the value is a JSON <c>null</c>.</returns>
    internal bool SkipValue()
    {
        var hasValue = _reader.TokenType != JsonTokenType.Null;
        _reader.Skip();
        return hasValue;
    }

    /// <summary>
    /// Creates the error for a value with the wrong type at the current position.
    /// </summary>
    /// <param name="typeName">The full name of the expected type.</param>
    /// <returns>The exception to throw.</returns>
    internal readonly JsonException CreateTypeException(string typeName)
        => JsonBindingError.CreateTypeError(typeName, _path, _json[..(int)_reader.BytesConsumed]);

    /// <summary>Enters an object or array.</summary>
    /// <param name="start">The expected token.</param>
    /// <param name="typeName">The full name of the expected type, for the error message.</param>
    /// <returns><c>false</c> for a JSON <c>null</c>.</returns>
    private readonly bool Enter(JsonTokenType start, string typeName)
    {
        if (_reader.TokenType == JsonTokenType.Null)
        {
            return false;
        }

        if (_reader.TokenType != start)
        {
            throw CreateTypeException(typeName);
        }

        if (start == JsonTokenType.StartArray)
        {
            _path.EnterArray();
        }
        else
        {
            _path.EnterObject();
        }

        return true;
    }

    /// <summary>Moves to the next name or element, or leaves the object or array at its end.</summary>
    /// <param name="end">The token that ends the object or array.</param>
    /// <returns><c>false</c> at the end.</returns>
    private bool ReadNext(JsonTokenType end)
    {
        _reader.Read();
        if (_reader.TokenType != end)
        {
            return true;
        }

        _path.Leave();
        return false;
    }

    /// <summary>Gets the text of the current name or string token.</summary>
    /// <param name="typeName">The full name of the type that is being read, for the error message.</param>
    /// <returns>The unescaped text.</returns>
    private readonly string GetText(string typeName)
    {
        try
        {
            return _reader.GetString()!;
        }
        catch (InvalidOperationException)
        {
            // An escape such as \ud800 that is not a complete character.
            throw CreateTypeException(typeName);
        }
    }
}
