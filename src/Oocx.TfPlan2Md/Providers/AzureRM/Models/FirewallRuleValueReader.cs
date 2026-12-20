using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Reads the values of Azure Firewall rules from the masked state for the format-neutral rule tables.
/// </summary>
/// <remarks>
/// Related feature: docs/features/002 and 040 (firewall rules), docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
internal static class FirewallRuleValueReader
{
    /// <summary>
    /// Reads rule values like <see cref="ElementTableBuilder.ReadValues"/>, but writes a protocol object
    /// (<c>{ "type": "Https", "port": 443 }</c>) as <c>Https:443</c>, as the markdown view does.
    /// </summary>
    /// <param name="rule">The rule object.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The values.</returns>
    internal static IReadOnlyList<string> ReadApplicationValues(JsonElement? rule, string attribute)
    {
        if (attribute is not ("protocols" or "protocol")
            || rule is not { ValueKind: JsonValueKind.Object } obj
            || !obj.TryGetProperty(attribute, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return ElementTableBuilder.ReadValues(rule, attribute);
        }

        return value.EnumerateArray().Select(ProtocolText).OfType<string>().ToList();
    }

    /// <summary>
    /// Returns the text of a protocol object: <c>type:port</c>, or the type alone.
    /// </summary>
    /// <param name="element">The protocol value.</param>
    /// <returns>The text, or <c>null</c>.</returns>
    internal static string? ProtocolText(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return ElementTableBuilder.Scalar(element);
        }

        var type = element.TryGetProperty("type", out var t) ? ElementTableBuilder.Scalar(t) : null;
        var port = element.TryGetProperty("port", out var p) ? ElementTableBuilder.Scalar(p) : null;
        return string.IsNullOrEmpty(port) ? type : $"{type}:{port}";
    }
}
