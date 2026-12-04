using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// The rule types of a firewall policy rule collection group, in Azure Firewall processing order.
/// </summary>
internal enum FirewallPolicyRuleType
{
    /// <summary>DNAT rules (<c>nat_rule_collection</c>).</summary>
    Nat,

    /// <summary>Network rules (<c>network_rule_collection</c>).</summary>
    Network,

    /// <summary>Application rules (<c>application_rule_collection</c>).</summary>
    Application,
}

/// <summary>
/// One rule table column and the rule attributes it merges.
/// </summary>
/// <param name="Header">The column header.</param>
/// <param name="Attributes">The rule attributes shown in the column, in display order.</param>
internal sealed record FirewallPolicyRuleColumn(string Header, IReadOnlyList<string> Attributes);

/// <summary>
/// Columns, merged cells and kind markers of the firewall policy rule tables (F6, F7, F8).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
internal static class FirewallPolicyRuleCells
{
    /// <summary>The attribute holding a rule's description.</summary>
    internal const string DescriptionAttribute = "description";

    /// <summary>The attribute holding a rule's protocol definitions.</summary>
    private const string ProtocolsAttribute = "protocols";

    /// <summary>Shared Source column definition merging addresses and IP groups.</summary>
    private static readonly FirewallPolicyRuleColumn Source = new("Source", ["source_addresses", "source_ip_groups"]);

    /// <summary>Shared Description column definition.</summary>
    private static readonly FirewallPolicyRuleColumn Description = new("Description", [DescriptionAttribute]);

    /// <summary>Shared Protocols column definition.</summary>
    private static readonly FirewallPolicyRuleColumn Protocols = new("Protocols", [ProtocolsAttribute]);

    /// <summary>Ordered value columns for network rule tables.</summary>
    private static readonly IReadOnlyList<FirewallPolicyRuleColumn> NetworkColumns =
    [
        Protocols,
        Source,
        new("Destination", ["destination_addresses", "destination_ip_groups", "destination_fqdns"]),
        new("Ports", ["destination_ports"]),
        Description,
    ];

    /// <summary>Ordered value columns for application rule tables.</summary>
    private static readonly IReadOnlyList<FirewallPolicyRuleColumn> ApplicationColumns =
    [
        Protocols,
        Source,
        new("Destination", ["destination_addresses", "destination_fqdns", "destination_urls", "destination_fqdn_tags", "web_categories"]),
        new("TLS inspection", ["terminate_tls"]),
        Description,
    ];

    /// <summary>Ordered value columns for NAT rule tables.</summary>
    private static readonly IReadOnlyList<FirewallPolicyRuleColumn> NatColumns =
    [
        Protocols,
        Source,
        new("Destination", ["destination_address", "destination_ports"]),
        new("Translated", ["translated_address", "translated_fqdn", "translated_port"]),
        Description,
    ];

    /// <summary>
    /// Returns the value columns of a rule type (after the Change and Rule columns).
    /// </summary>
    /// <param name="type">The rule type.</param>
    /// <returns>The columns in display order.</returns>
    internal static IReadOnlyList<FirewallPolicyRuleColumn> Columns(FirewallPolicyRuleType type) => type switch
    {
        FirewallPolicyRuleType.Nat => NatColumns,
        FirewallPolicyRuleType.Application => ApplicationColumns,
        _ => NetworkColumns,
    };

    /// <summary>
    /// Reads the raw values of one rule attribute. Lists yield one value per element (a <c>null</c> element stays
    /// <c>null</c> so unknown elements keep their position); application rule protocols yield <c>type:port</c>.
    /// </summary>
    /// <param name="rule">The raw rule object, or <c>null</c>.</param>
    /// <param name="attribute">The rule attribute.</param>
    /// <param name="type">The rule type.</param>
    /// <returns>The raw values; empty when the attribute is absent or <c>null</c>.</returns>
    internal static List<string?> ReadValues(JsonElement? rule, string attribute, FirewallPolicyRuleType type)
    {
        if (rule is not { ValueKind: JsonValueKind.Object } obj || !obj.TryGetProperty(attribute, out var value))
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return value.EnumerateArray()
                .Select(element => type == FirewallPolicyRuleType.Application && attribute == ProtocolsAttribute
                    ? ApplicationProtocol(element)
                    : Scalar(element))
                .ToList();
        }

        var scalar = Scalar(value);
        return scalar is null ? [] : [scalar];
    }

    /// <summary>
    /// Formats one value of an attribute as plain item text with its kind marker, so merged cells keep value kinds
    /// apart: 🌐 address, 🆔 IP group, FQDN plain, 📄 URL, 🏷️ FQDN tag, 📚 web category.
    /// </summary>
    /// <param name="attribute">The rule attribute.</param>
    /// <param name="value">The raw value.</param>
    /// <param name="type">The rule type.</param>
    /// <param name="providerName">The provider name for shared value formatting.</param>
    /// <returns>The item text.</returns>
    internal static string ItemText(string attribute, string value, FirewallPolicyRuleType type, string providerName)
    {
        if (string.Equals(value, FirewallPolicyRuleRowBuilder.SensitivePlaceholder, System.StringComparison.Ordinal)
            || FirewallPolicyKnownAfterApplyLabels.IsPlaceholder(value))
        {
            return value;
        }

        const string nbsp = MarkdownHelpers.NonBreakingSpace;
        return attribute switch
        {
            ProtocolsAttribute when type == FirewallPolicyRuleType.Application => value,
            ProtocolsAttribute => MarkdownHelpers.FormatAttributeValuePlain("protocol", value, providerName),
            "source_addresses" or "destination_addresses" or "destination_address" or "translated_address"
                => value == "*" ? "✳️" : $"🌐{nbsp}{value}",
            "source_ip_groups" or "destination_ip_groups" => BuildIpGroupItem(value),
            "destination_urls" => $"📄{nbsp}{value}",
            "destination_fqdn_tags" => $"🏷️{nbsp}{value}",
            "web_categories" => $"📚{nbsp}{value}",
            "destination_ports" or "translated_port" => MarkdownHelpers.FormatAttributeValuePlain("destination_ports", value, providerName),
            "terminate_tls" => MarkdownHelpers.FormatAttributeValuePlain("terminate_tls", value, providerName),
            _ => value,
        };
    }

    /// <summary>
    /// Formats an IP group by its resource name (F8): <c>🆔 ipg-app</c> for an Azure resource ID, the raw value otherwise.
    /// </summary>
    /// <param name="value">The IP group ID.</param>
    /// <returns>The item text.</returns>
    internal static string BuildIpGroupItem(string value)
    {
        var isResourceId = value.StartsWith("/subscriptions/", System.StringComparison.OrdinalIgnoreCase)
            && value.Contains("/providers/", System.StringComparison.OrdinalIgnoreCase);
        if (!isResourceId)
        {
            return value;
        }

        return $"🆔{MarkdownHelpers.NonBreakingSpace}{value.TrimEnd('/').Split('/')[^1]}";
    }

    /// <summary>
    /// Formats the items of an unchanged cell as inline code joined with line breaks, or <c>-</c> when empty.
    /// </summary>
    /// <param name="items">The item texts.</param>
    /// <returns>The cell content.</returns>
    internal static string FormatItems(IReadOnlyList<string> items)
        => items.Count == 0 ? "-" : string.Join("<br>", items.Select(MarkdownHelpers.FormatCodeTable));

    /// <summary>
    /// Formats an application rule protocol object as <c>type:port</c> (or <c>type</c> when port is absent).
    /// </summary>
    /// <param name="element">The protocol JSON element.</param>
    /// <returns>The formatted protocol string, or <c>null</c>.</returns>
    private static string? ApplicationProtocol(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return Scalar(element);
        }

        var type = element.TryGetProperty("type", out var t) ? Scalar(t) : null;
        var port = element.TryGetProperty("port", out var p) ? Scalar(p) : null;
        return port is null ? type : $"{type}:{port}";
    }

    /// <summary>
    /// Extracts a plain string representation of a scalar or raw JSON value, returning <c>null</c> for JSON null.
    /// </summary>
    /// <param name="element">The JSON element.</param>
    /// <returns>The string representation, or <c>null</c>.</returns>
    private static string? Scalar(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Object or JsonValueKind.Array => element.GetRawText(),
        _ => null,
    };

    /// <summary>
    /// Parses an integer priority for ordering; unparsable values sort last.
    /// </summary>
    /// <param name="value">The raw priority.</param>
    /// <returns>The priority.</returns>
    internal static int ParsePriority(string? value)
        => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var priority) ? priority : int.MaxValue;
}
