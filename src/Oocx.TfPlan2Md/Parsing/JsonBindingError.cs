using System.Globalization;
using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Creates the errors of <see cref="JsonBindingReader"/> with the texts of the framework's JSON serializer.
/// Related feature: docs/features/170-reduce-binary-size/design.md (Messages).
/// </summary>
internal static class JsonBindingError
{
    /// <summary>The label of the position in the messages of the tokenizer.</summary>
    private const string LineLabel = " LineNumber: ";

    /// <summary>
    /// Creates the error for a value that cannot be converted.
    /// </summary>
    /// <param name="typeName">The full name of the expected type.</param>
    /// <param name="path">The path of the value.</param>
    /// <param name="consumed">The document up to and including the wrong token.</param>
    /// <returns>The exception to throw.</returns>
    internal static JsonException CreateTypeError(string typeName, JsonBindingPath path, ReadOnlySpan<byte> consumed)
    {
        long line = consumed.Count((byte)'\n');
        long position = consumed.Length - consumed.LastIndexOf((byte)'\n') - 1;
        var pathText = path.ToString();

        // The first word is the name of a framework text. The published application contains names instead of texts.
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"DeserializeUnableToConvertValue, {typeName} Path: {pathText} | LineNumber: {line} | BytePositionInLine: {position}.");
        return new JsonException(message, pathText, line, position);
    }

    /// <summary>
    /// Adds the path to a syntax error from the tokenizer, which does not know it.
    /// </summary>
    /// <param name="syntaxError">The error with a line and a position.</param>
    /// <param name="path">The path at which reading stopped.</param>
    /// <returns>The exception to throw.</returns>
    internal static JsonException AddPath(JsonException syntaxError, JsonBindingPath path)
    {
        var pathText = path.ToString();
        var text = syntaxError.Message;
        var lineStart = text.LastIndexOf(LineLabel, StringComparison.Ordinal);
        var message = $"{text[..lineStart]} Path: {pathText} |{text[lineStart..]}";
        return new JsonException(message, pathText, syntaxError.LineNumber, syntaxError.BytePositionInLine, syntaxError);
    }
}
