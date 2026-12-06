using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;

namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// Reads drift ignore rules from a JSON rules file: <c>{ "rules": [ { "rule": "...", "reason": "..." } ] }</c>.
/// The document is walked by hand instead of deserialized, so every message can name the entry index, the wrong kind
/// or the unknown property. Unknown properties are rejected so a typo such as <c>"rul"</c> cannot silently ignore
/// nothing.
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §3, Rules file).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Reading, parsing and validating one small file format in one place keeps every error message consistent.")]
internal static class DriftIgnoreFileReader
{
    /// <summary>
    /// The only top-level property.
    /// </summary>
    private const string RulesProperty = "rules";

    /// <summary>
    /// The required entry property holding the rule.
    /// </summary>
    private const string RuleProperty = "rule";

    /// <summary>
    /// The optional entry property recording why the drift is accepted. It is never rendered.
    /// </summary>
    private const string ReasonProperty = "reason";

    /// <summary>
    /// Reads the rules of one file in file order.
    /// </summary>
    /// <param name="path">The file path as given on the command line.</param>
    /// <returns>The rules in file order.</returns>
    /// <exception cref="DriftIgnoreFileException">Thrown when the file is missing, unreadable or invalid.</exception>
    internal static IReadOnlyList<DriftIgnoreRule> Read(string path)
    {
        using var document = Parse(path, ReadText(path));
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Fail(path, $"the top level must be an object with a \"{RulesProperty}\" array.");
        }

        JsonElement? rules = null;
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, RulesProperty, StringComparison.Ordinal))
            {
                throw Fail(path, $"unknown property \"{property.Name}\" at the top level; expected \"{RulesProperty}\".");
            }

            rules = property.Value;
        }

        if (rules is null)
        {
            throw Fail(path, $"the top level is missing the required property \"{RulesProperty}\".");
        }

        if (rules.Value.ValueKind != JsonValueKind.Array)
        {
            throw Fail(path, $"\"{RulesProperty}\" must be an array.");
        }

        var result = new List<DriftIgnoreRule>();
        var index = 0;
        foreach (var entry in rules.Value.EnumerateArray())
        {
            result.Add(ReadEntry(path, entry, index));
            index++;
        }

        return result;
    }

    /// <summary>
    /// Reads one entry of the <c>rules</c> array.
    /// </summary>
    private static DriftIgnoreRule ReadEntry(string path, JsonElement entry, int index)
    {
        var label = string.Create(CultureInfo.InvariantCulture, $"{RulesProperty}[{index}]");
        if (entry.ValueKind != JsonValueKind.Object)
        {
            throw Fail(path, $"{label} must be an object.");
        }

        string? text = null;
        foreach (var property in entry.EnumerateObject())
        {
            switch (property.Name)
            {
                case RuleProperty:
                    if (property.Value.ValueKind != JsonValueKind.String)
                    {
                        throw Fail(path, $"{label}: \"{RuleProperty}\" must be a string.");
                    }

                    text = property.Value.GetString();
                    break;
                case ReasonProperty:
                    if (property.Value.ValueKind != JsonValueKind.String)
                    {
                        throw Fail(path, $"{label}: \"{ReasonProperty}\" must be a string.");
                    }

                    break;
                default:
                    throw Fail(path, $"{label} has unknown property \"{property.Name}\"; expected \"{RuleProperty}\" or \"{ReasonProperty}\".");
            }
        }

        if (text is null)
        {
            throw Fail(path, $"{label} is missing the required property \"{RuleProperty}\".");
        }

        if (text.Length == 0)
        {
            throw Fail(path, $"{label}: \"{RuleProperty}\" must not be empty.");
        }

        return DriftIgnoreRule.TryParse(text, out var rule)
            ? rule
            : throw Fail(path, $"{label}: invalid rule '{text}': {DriftIgnoreRule.ExpectedForm}");
    }

    /// <summary>
    /// Reads the file as UTF-8; a byte-order mark is accepted and dropped.
    /// </summary>
    private static string ReadText(string path)
    {
        if (!File.Exists(path))
        {
            throw new DriftIgnoreFileException($"Drift ignore file '{path}' was not found.");
        }

        try
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DriftIgnoreFileException($"Drift ignore file '{path}' could not be read: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Parses the file text. The parser's zero-based line and byte position are reported one-based.
    /// </summary>
    private static JsonDocument Parse(string path, string text)
    {
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            var line = (ex.LineNumber ?? 0) + 1;
            var position = (ex.BytePositionInLine ?? 0) + 1;
            throw new DriftIgnoreFileException(
                string.Create(CultureInfo.InvariantCulture, $"Drift ignore file '{path}' is not valid JSON: line {line}, position {position}: {ParserProblem(ex)}"),
                ex);
        }
    }

    /// <summary>
    /// Returns the parser's description of the problem without its own location suffix, which is reported one-based.
    /// </summary>
    private static string ParserProblem(JsonException exception)
    {
        var message = exception.Message;
        var suffix = message.IndexOf(" Path:", StringComparison.Ordinal);
        if (suffix < 0)
        {
            suffix = message.IndexOf(" LineNumber:", StringComparison.Ordinal);
        }

        return suffix < 0 ? message : message[..suffix];
    }

    /// <summary>
    /// Creates the exception for a rules file whose shape is wrong.
    /// </summary>
    private static DriftIgnoreFileException Fail(string path, string problem)
        => new($"Drift ignore file '{path}': {problem}");
}
