using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Reads the JSON text of an icon rule file.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </summary>
internal static class IconRulesReader
{
    /// <summary>Reads one rule.</summary>
    private static readonly JsonRecordBinding<IconRule> RuleBinding = new(
        "Oocx.TfPlan2Md.MarkdownGeneration.Services.IconRule", new IconRule(), StringComparer.Ordinal)
    {
        ["providerPattern"] = static (ref reader, rule) => rule with { ProviderPattern = reader.ReadString() },
        ["resourceTypePattern"] = static (ref reader, rule) => rule with { ResourceTypePattern = reader.ReadString() },
        ["attributeNamePattern"] = static (ref reader, rule) => rule with { AttributeNamePattern = reader.ReadString() },
        ["valuePattern"] = static (ref reader, rule) => rule with { ValuePattern = reader.ReadString() },
        ["icon"] = static (ref reader, rule) => rule with { Icon = reader.ReadString() },
    };

    /// <summary>Reads the file.</summary>
    private static readonly JsonRecordBinding<IconRulesModel> ModelBinding = new(
        "Oocx.TfPlan2Md.MarkdownGeneration.Services.IconRulesModel", new IconRulesModel(), StringComparer.Ordinal)
    {
        ["rules"] = static (ref reader, model) => model with
        {
            Rules = reader.ReadList(
                "System.Collections.Generic.List`1[Oocx.TfPlan2Md.MarkdownGeneration.Services.IconRule]",
                static (ref element) => element.ReadRecord(RuleBinding)!),
        },
    };

    /// <summary>
    /// Reads the rules.
    /// </summary>
    /// <param name="json">The UTF-8 text.</param>
    /// <returns>The content of the file, or <c>null</c> when the document is a JSON <c>null</c>.</returns>
    /// <exception cref="System.Text.Json.JsonException">The text is not valid JSON, or a value has the wrong type.</exception>
    internal static IconRulesModel? Read(ReadOnlySpan<byte> json)
        => JsonBindingReader.ReadDocument(json, static (ref reader) => reader.ReadRecord(ModelBinding));
}
