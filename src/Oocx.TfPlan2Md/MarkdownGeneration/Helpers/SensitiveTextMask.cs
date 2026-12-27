using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Replaces the hidden values inside JSON text with <c>(sensitive)</c>. Views show such a text as one value, so a mark
/// inside it would hide all of it, also the values that are no secret. Everything else in the text stays as it is.
/// Related feature: docs/features/171-html-output/decisions.md (Handoff, 2026-12-25, JSON text).
/// </summary>
internal sealed class SensitiveTextMask
{
    /// <summary>The JSON to change.</summary>
    private readonly byte[] _source;

    /// <summary>The changed JSON.</summary>
    private readonly List<byte> _output = [];

    /// <summary>Whether marked values stay, so that only the texts inside this JSON are changed.</summary>
    private readonly bool _keepsValues;

    /// <summary>The top-level attributes whose text is shown value by value; their own values keep their marks.</summary>
    private readonly IReadOnlyList<string> _keptTexts;

    /// <summary>The number of bytes of the source that are copied or replaced.</summary>
    private int _done;

    /// <summary>
    /// Initializes a new instance of the <see cref="SensitiveTextMask"/> class.
    /// </summary>
    private SensitiveTextMask(string json, bool keepsValues, IReadOnlyList<string> keptTexts)
    {
        _source = Encoding.UTF8.GetBytes(json);
        _keepsValues = keepsValues;
        _keptTexts = keptTexts;
    }

    /// <summary>
    /// Changes the texts in a state. The marks inside them are removed, because the texts no longer hold the marked values.
    /// </summary>
    /// <param name="state">The JSON of the state.</param>
    /// <param name="marks">The marks of the state, with marks inside the texts.</param>
    /// <param name="keptTexts">The attributes whose text is shown value by value; their own values keep their marks.</param>
    /// <returns>The JSON of the changed state.</returns>
    internal static string MaskState(string state, SensitiveMarkNode marks, IReadOnlyList<string> keptTexts)
        => new SensitiveTextMask(state, keepsValues: true, keptTexts).Mask(marks);

    /// <summary>
    /// Returns the changed JSON.
    /// </summary>
    private string Mask(SensitiveMarkNode marks)
    {
        var reader = new Utf8JsonReader(_source);
        reader.Read();
        MaskValue(ref reader, marks, _keptTexts, isKeptText: false);
        _output.AddRange(_source.AsSpan(_done));
        return Encoding.UTF8.GetString(_output.ToArray());
    }

    /// <summary>
    /// Copies the JSON up to the end of the current value if that changes, and moves the reader there.
    /// </summary>
    private void MaskValue(ref Utf8JsonReader reader, SensitiveMarkNode marks, IReadOnlyList<string> keptTexts, bool isKeptText)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var name = reader.GetString()!;
                    reader.Read();
                    MaskValue(ref reader, marks.Property(name), [], keptTexts.Contains(name));
                }

                break;
            case JsonTokenType.StartArray:
                for (var index = 0; reader.Read() && reader.TokenType != JsonTokenType.EndArray; index++)
                {
                    MaskValue(ref reader, marks.Item(index), [], isKeptText: false);
                }

                break;
            // A value that never changes is not read: it can hold half of a surrogate pair, which is no valid text.
            case JsonTokenType.String or JsonTokenType.Number or JsonTokenType.True or JsonTokenType.False
                when marks.HasMarks && !(marks.IsMarked && _keepsValues) && Replacement(reader.TokenType == JsonTokenType.String ? reader.GetString() : null, marks, isKeptText) is { } text:
                _output.AddRange(_source.AsSpan(_done, (int)reader.TokenStartIndex - _done));
                _output.AddRange(Encoding.UTF8.GetBytes($"\"{JsonEncodedText.Encode(text)}\""));
                _done = (int)reader.BytesConsumed;
                break;
        }
    }

    /// <summary>
    /// Returns the text to write instead of a single value.
    /// </summary>
    /// <param name="text">The value if it is a text.</param>
    /// <param name="marks">The marks of the value.</param>
    /// <param name="isKeptText">Whether the values in the text keep their marks.</param>
    /// <returns>The new text, or <see langword="null"/> to keep the value. An empty text is kept, as in masked states.</returns>
    private string? Replacement(string? text, SensitiveMarkNode marks, bool isKeptText)
    {
        if (marks.IsMarked)
        {
            return text?.Length == 0 ? null : SensitiveValueTokens.Placeholder;
        }

        // Marks below a text that is no JSON stay, so that the text is hidden as a whole.
        if (SensitiveJsonText.TryParse(text) is null)
        {
            return null;
        }

        var masked = new SensitiveTextMask(text!, isKeptText, []).Mask(marks);
        if (!isKeptText)
        {
            marks.ClearInner();
        }

        return masked;
    }
}
