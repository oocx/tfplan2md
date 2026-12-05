using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Providers.AzureAD.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Extracts Azure RM DNS record row values for inline child tables.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping/azure-rm-batch-specification.md.
/// Supports all DNS record types (A, AAAA, CNAME, MX, NS, PTR, SRV, TXT, CAA) for both public and private zones.
/// </remarks>
internal sealed class AzureRmDnsRecordRowExtractor : IChildRowExtractor
{
    /// <summary>
    /// DNS record property names already rendered in dedicated columns or skipped as parent-link metadata.
    /// </summary>
    private static readonly HashSet<string> ColumnedOrReferenceKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "name",
        "ttl",
        "record",
        "records",
        "target_resource_id",
        "zone_name",
        "resource_group_name",
        "id"
    };

    /// <summary>
    /// Extracts the DNS record row values from Azure RM DNS record state.
    /// </summary>
    /// <param name="childState">The child JSON state for the DNS record.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <returns>The formatted row values with columns: name, type, ttl, value.</returns>
    public IReadOnlyDictionary<string, string> ExtractRow(
        object? childState,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (childState is not JsonElement element)
        {
            return new Dictionary<string, string>();
        }

        var name = JsonStateReader.GetStringProperty(element, "name") ?? "-";
        var recordType = InferRecordType(element);
        var ttl = JsonStateReader.GetStringProperty(element, "ttl") ?? "-";
        var extras = UncolumnedAttributeHelper.Extract(element, ColumnedOrReferenceKeys);
        var value = UncolumnedAttributeHelper.AppendSingle(
            FormatRecordValue(element, recordType, providerName, valueFormatterRegistry, iconProviderRegistry),
            extras,
            wrapPlainBaseWithBackticks: true);

        return new Dictionary<string, string>
        {
            ["name"] = name,
            ["type"] = recordType,
            ["ttl"] = ttl,
            ["value"] = value
        };
    }

    /// <summary>
    /// Infers the DNS record type from the resource type name.
    /// </summary>
    private static string InferRecordType(JsonElement element)
    {
        // Try to get from metadata if available
        if (element.TryGetProperty("_tfplan2md_metadata", out var metadata))
        {
            var resourceType = JsonStateReader.GetStringProperty(metadata, "resource_type");
            if (!string.IsNullOrEmpty(resourceType))
            {
                return ExtractRecordTypeFromResourceType(resourceType);
            }
        }

        // Fallback: check for specific attributes to infer type
        if (element.TryGetProperty("record", out var recordProp) &&
            recordProp.ValueKind == JsonValueKind.String)
        {
            return "CNAME";
        }

        if (element.TryGetProperty("records", out _) || element.TryGetProperty("target_resource_id", out _))
        {
            return "A";
        }

        return "Unknown";
    }

    /// <summary>
    /// Extracts record type from resource type name (e.g., "azurerm_dns_a_record" -> "A").
    /// </summary>
    private static string ExtractRecordTypeFromResourceType(string resourceType)
    {
        var cleaned = resourceType;

        if (cleaned.StartsWith("azurerm_private_dns_", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned.Substring("azurerm_private_dns_".Length);
        }
        else if (cleaned.StartsWith("azurerm_dns_", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned.Substring("azurerm_dns_".Length);
        }

        if (cleaned.EndsWith("_record", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned.Substring(0, cleaned.Length - "_record".Length);
        }

        return cleaned.ToUpperInvariant();
    }

    /// <summary>
    /// Formats record value based on record type, supporting <c>target_resource_id</c> alias targets.
    /// </summary>
    private static string FormatRecordValue(
        JsonElement element,
        string recordType,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        bool plainText = false)
    {
        return recordType.ToUpperInvariant() switch
        {
            "A" or "AAAA" => FormatIpOrAliasRecords(element, providerName, valueFormatterRegistry, iconProviderRegistry, plainText),
            "CNAME" => FormatCnameOrAliasRecord(element, providerName, valueFormatterRegistry, iconProviderRegistry, plainText),
            "MX" => FormatMxRecords(element),
            "NS" => FormatStringRecords(element),
            "PTR" => FormatStringRecords(element),
            "SRV" => FormatSrvRecords(element),
            "TXT" => FormatTxtRecords(element),
            "CAA" => FormatCaaRecords(element),
            _ => "-"
        };
    }

    /// <summary>
    /// Formats A/AAAA record IP addresses, falling back to <c>target_resource_id</c> when alias records are used.
    /// </summary>
    private static string FormatIpOrAliasRecords(
        JsonElement element,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        bool plainText)
    {
        if (element.TryGetProperty("records", out var recordsProperty) && recordsProperty.ValueKind == JsonValueKind.Array)
        {
            var ips = new List<string>();
            foreach (var record in recordsProperty.EnumerateArray())
            {
                if (record.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var ip = record.GetString();
                if (!string.IsNullOrEmpty(ip))
                {
                    ips.Add(plainText
                        ? MarkdownHelpers.FormatAttributeValuePlainWithRegistry(
                            "ip_address",
                            ip,
                            providerName,
                            iconProviderRegistry)
                        : MarkdownHelpers.FormatAttributeValueTableWithRegistry(
                            "ip_address",
                            ip,
                            providerName,
                            valueFormatterRegistry,
                            iconProviderRegistry));
                }
            }

            if (ips.Count > 0)
            {
                return string.Join(", ", ips);
            }
        }

        return FormatAliasTarget(element, providerName, valueFormatterRegistry, iconProviderRegistry, plainText) ?? "-";
    }

    /// <summary>
    /// Formats CNAME record target, falling back to <c>target_resource_id</c> when alias records are used.
    /// </summary>
    private static string FormatCnameOrAliasRecord(
        JsonElement element,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        bool plainText)
    {
        var record = JsonStateReader.GetStringProperty(element, "record");
        if (!string.IsNullOrEmpty(record))
        {
            return record;
        }

        return FormatAliasTarget(element, providerName, valueFormatterRegistry, iconProviderRegistry, plainText) ?? "-";
    }

    /// <summary>
    /// Formats <c>target_resource_id</c> alias targets for either table cells or plain inline diff text.
    /// </summary>
    private static string? FormatAliasTarget(
        JsonElement element,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        bool plainText)
    {
        var aliasTarget = JsonStateReader.GetStringProperty(element, "target_resource_id");
        if (string.IsNullOrEmpty(aliasTarget))
        {
            return null;
        }

        return plainText
            ? MarkdownHelpers.ResolvePlainLargeValue(
                aliasTarget,
                "target_resource_id",
                providerName,
                null,
                valueFormatterRegistry,
                iconProviderRegistry) ?? aliasTarget
            : MarkdownHelpers.FormatAttributeValueTableWithRegistry(
                "target_resource_id",
                aliasTarget,
                providerName,
                valueFormatterRegistry,
                iconProviderRegistry);
    }

    /// <summary>
    /// Formats MX records (priority + mail server).
    /// </summary>
    private static string FormatMxRecords(JsonElement element)
    {
        if (!element.TryGetProperty("record", out var recordProperty) || recordProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var records = new List<string>();
        foreach (var record in recordProperty.EnumerateArray())
        {
            var preference = JsonStateReader.GetStringProperty(record, "preference") ?? "0";
            var exchange = JsonStateReader.GetStringProperty(record, "exchange") ?? string.Empty;
            if (!string.IsNullOrEmpty(exchange))
            {
                records.Add($"{preference} {exchange}");
            }
        }

        return records.Count > 0 ? string.Join(", ", records) : "-";
    }

    /// <summary>
    /// Formats NS and PTR string record arrays.
    /// </summary>
    private static string FormatStringRecords(JsonElement element)
    {
        if (!element.TryGetProperty("records", out var recordsProperty) || recordsProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var values = new List<string>();
        foreach (var record in recordsProperty.EnumerateArray())
        {
            if (record.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var text = record.GetString();
            if (!string.IsNullOrEmpty(text))
            {
                values.Add(text);
            }
        }

        return values.Count > 0 ? string.Join(", ", values) : "-";
    }

    /// <summary>
    /// Formats SRV records (priority weight:port target).
    /// </summary>
    private static string FormatSrvRecords(JsonElement element)
    {
        if (!element.TryGetProperty("record", out var recordProperty) || recordProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var records = new List<string>();
        foreach (var record in recordProperty.EnumerateArray())
        {
            var priority = JsonStateReader.GetStringProperty(record, "priority") ?? "0";
            var weight = JsonStateReader.GetStringProperty(record, "weight") ?? "0";
            var port = JsonStateReader.GetStringProperty(record, "port") ?? "0";
            var target = JsonStateReader.GetStringProperty(record, "target") ?? string.Empty;

            if (!string.IsNullOrEmpty(target))
            {
                records.Add($"{priority} {weight}:{port} {target}");
            }
        }

        return records.Count > 0 ? string.Join(", ", records) : "-";
    }

    /// <summary>
    /// Formats TXT records in full without truncating values over 50 characters.
    /// </summary>
    private static string FormatTxtRecords(JsonElement element)
    {
        if (!element.TryGetProperty("record", out var recordProperty) || recordProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var records = new List<string>();
        foreach (var record in recordProperty.EnumerateArray())
        {
            var value = JsonStateReader.GetStringProperty(record, "value");
            if (!string.IsNullOrEmpty(value))
            {
                records.Add($"\"{value}\"");
            }
        }

        return records.Count > 0 ? string.Join(", ", records) : "-";
    }

    /// <summary>
    /// Formats CAA records (flag tag value).
    /// </summary>
    private static string FormatCaaRecords(JsonElement element)
    {
        if (!element.TryGetProperty("record", out var recordProperty) || recordProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var records = new List<string>();
        foreach (var record in recordProperty.EnumerateArray())
        {
            var flags = JsonStateReader.GetStringProperty(record, "flags") ?? "0";
            var tag = JsonStateReader.GetStringProperty(record, "tag") ?? string.Empty;
            var value = JsonStateReader.GetStringProperty(record, "value") ?? string.Empty;

            if (!string.IsNullOrEmpty(tag))
            {
                records.Add($"{flags} {tag} \"{value}\"");
            }
        }

        return records.Count > 0 ? string.Join(", ", records) : "-";
    }

    /// <summary>
    /// Extracts column values with inline diffs for a DNS record that changed between before/after states.
    /// </summary>
    /// <param name="beforeState">The DNS record state before the change.</param>
    /// <param name="afterState">The DNS record state after the change.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <param name="largeValueFormat">The preferred format for rendering large value diffs.</param>
    /// <returns>A mapping from column property names to formatted display values with inline diffs.</returns>
    public IReadOnlyDictionary<string, string> ExtractDiffRow(
        object? beforeState,
        object? afterState,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        LargeValueFormat largeValueFormat)
    {
        if (beforeState is not JsonElement beforeElement || afterState is not JsonElement afterElement)
        {
            return new Dictionary<string, string>();
        }

        var format = largeValueFormat.ToString();

        var beforeName = JsonStateReader.GetStringProperty(beforeElement, "name") ?? "-";
        var afterName = JsonStateReader.GetStringProperty(afterElement, "name") ?? "-";
        var nameDiff = MarkdownHelpers.FormatDiff(beforeName, afterName, format);

        var beforeRecordType = InferRecordType(beforeElement);
        var afterRecordType = InferRecordType(afterElement);
        var typeDiff = MarkdownHelpers.FormatDiff(beforeRecordType, afterRecordType, format);

        var beforeTtl = JsonStateReader.GetStringProperty(beforeElement, "ttl") ?? "-";
        var afterTtl = JsonStateReader.GetStringProperty(afterElement, "ttl") ?? "-";
        var ttlDiff = MarkdownHelpers.FormatDiff(beforeTtl, afterTtl, format);

        // Extract RAW values without formatting, then format the diff
        var beforeValue = FormatRecordValue(beforeElement, beforeRecordType, providerName, valueFormatterRegistry, iconProviderRegistry, plainText: true);
        var afterValue = FormatRecordValue(afterElement, afterRecordType, providerName, valueFormatterRegistry, iconProviderRegistry, plainText: true);
        var baseValueDiff = MarkdownHelpers.FormatDiff(beforeValue, afterValue, format);
        var beforeExtras = UncolumnedAttributeHelper.Extract(beforeElement, ColumnedOrReferenceKeys);
        var afterExtras = UncolumnedAttributeHelper.Extract(afterElement, ColumnedOrReferenceKeys);
        var valueDiff = UncolumnedAttributeHelper.AppendDiff(baseValueDiff, beforeExtras, afterExtras, largeValueFormat);

        return new Dictionary<string, string>
        {
            ["name"] = nameDiff,
            ["type"] = typeDiff,
            ["ttl"] = ttlDiff,
            ["value"] = valueDiff
        };
    }
}
