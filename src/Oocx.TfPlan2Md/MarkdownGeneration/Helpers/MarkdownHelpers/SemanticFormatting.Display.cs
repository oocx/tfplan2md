using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Semantic formatting of attribute values as display parts, which every report format can write.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).</remarks>
internal static partial class MarkdownHelpers
{
    /// <summary>The icon of a wildcard value.</summary>
    private const string WildcardIcon = "✳️";

    /// <summary>
    /// Formats an attribute value with the registered formatters, or with the semantic rules when none applies.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <param name="resourceType">The resource type for resource-scoped rules, or <c>null</c>.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>The display value, or <c>null</c> for an empty value.</returns>
    internal static DisplayValue? AttributeDisplay(
        string? attributeName,
        string? value,
        string? providerName,
        string? resourceType,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (valueFormatterRegistry is null)
        {
            return SemanticDisplay(attributeName, value, providerName, resourceType, iconProviderRegistry, ValueFormatContext.Table);
        }

        var context = new ServiceResolutionContext(providerName, resourceType, attributeName, value);
        if (valueFormatterRegistry.TryFormat(context) is { IsBlank: false } formatted)
        {
            return formatted;
        }

        // An ambiguous identity stays raw; the legend lists its candidates (feature 147).
        return SemanticDisplay(attributeName, value, providerName, resourceType, iconProviderRegistry, ValueFormatContext.Table)
            ?.WithIdentity(valueFormatterRegistry.AmbiguousIdentity(context));
    }

    /// <summary>
    /// Formats an attribute value for a summary line with the semantic rules.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <returns>The display value; without parts for an empty value.</returns>
    internal static DisplayValue SummaryDisplay(string? attributeName, string? value, string? providerName = null)
        => SemanticDisplay(attributeName, value, providerName, resourceType: null, iconProviderRegistry: null, ValueFormatContext.Summary) ?? new DisplayValue([]);

    /// <summary>
    /// Formats an attribute value with the shared semantic rules.
    /// Related feature: docs/features/061-extensible-provider-registry/specification.md.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <param name="resourceType">The resource type for resource-scoped icon resolution, or <c>null</c>.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <param name="context">The rendering context: a summary line shows some labels as text rather than as code.</param>
    /// <returns>The display value, or <c>null</c> for an empty value.</returns>
    private static DisplayValue? SemanticDisplay(
        string? attributeName,
        string? value,
        string? providerName,
        string? resourceType,
        IconProviderRegistry? iconProviderRegistry,
        ValueFormatContext context)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalizedValue = value.Trim();
        var icon = iconProviderRegistry?.TryGetIcon(new ServiceResolutionContext(providerName, resourceType, attributeName, value));
        if (!string.IsNullOrWhiteSpace(icon))
        {
            return DisplayValue.Code($"{icon}{NonBreakingSpace}{normalizedValue}");
        }

        if (TryGetSemanticLabel(attributeName ?? string.Empty, normalizedValue, out var label, out var isWord))
        {
            return isWord && context == ValueFormatContext.Summary ? VerbatimText(label) : DisplayValue.Code(label);
        }

        if (value.Equals("*", StringComparison.OrdinalIgnoreCase))
        {
            return context == ValueFormatContext.Summary ? VerbatimText(WildcardIcon) : DisplayValue.Code(WildcardIcon);
        }

        return context == ValueFormatContext.Table && IsAzurermProvider(providerName) && AzureScopeParser.IsAzureResourceId(normalizedValue)
            ? AzureScopeParser.ParseScopeDisplay(normalizedValue)
            : DisplayValue.Code(LocatedLabel(attributeName, normalizedValue));
    }

    /// <summary>
    /// Returns the icon and text of a value whose attribute or content is known, such as <c>✅ true</c>.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="label">The label when a rule applies.</param>
    /// <param name="isWord">Whether the label is a word with an icon, which a summary line shows as text.</param>
    /// <returns><c>true</c> when a rule applied.</returns>
    private static bool TryGetSemanticLabel(string attributeName, string value, [NotNullWhen(true)] out string? label, out bool isWord)
    {
        isWord = TryFormatBoolean(value, out label)
            || TryFormatAccess(attributeName, value, out label)
            || TryFormatDirection(attributeName, value, out label)
            || TryFormatProtocol(attributeName, value, out label)
            || TryFormatPort(attributeName, value, out label)
            || TryFormatPrincipalType(attributeName, value, out label);
        return isWord
            || TryFormatRoleDefinition(attributeName, value, out label)
            || TryFormatIdentityAttribute(attributeName, value, out label)
            || TryFormatSubscriptionAttribute(attributeName, value, out label)
            || TryFormatRepositoryAttribute(attributeName, value, out label)
            || TryFormatBranchAttribute(attributeName, value, out label)
            || TryFormatNameAttribute(attributeName, value, out label);
    }

    /// <summary>
    /// Returns the icon and text of a network address or a location, and any other value as it is.
    /// </summary>
    /// <param name="attributeName">The attribute name.</param>
    /// <param name="value">The trimmed value.</param>
    /// <returns>The label.</returns>
    private static string LocatedLabel(string? attributeName, string value)
    {
        if (IsIpAddressOrCidr(value))
        {
            return $"🌐{NonBreakingSpace}{value}";
        }

        return IsLocationAttribute(attributeName ?? string.Empty) ? $"🌍{NonBreakingSpace}{value}" : value;
    }

    /// <summary>
    /// Creates a value that a summary line shows as text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    private static DisplayValue VerbatimText(string text) => new([DisplayPart.Plain(text) with { IsVerbatimInMarkdown = true }]);
}
