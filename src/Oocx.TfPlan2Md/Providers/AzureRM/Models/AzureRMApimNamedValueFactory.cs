using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Applies API Management named value summary overrides and sensitivity corrections.
/// Related feature: docs/features/051-display-enhancements/specification.md.
/// </summary>
internal sealed class AzureRMApimNamedValueFactory : IResourceViewModelFactory
{
    /// <summary>
    /// Attribute name for named value contents.
    /// </summary>
    private const string ValueAttributeName = "value";

    /// <summary>
    /// Attribute name for the named value secret flag.
    /// </summary>
    private const string SecretAttributeName = "secret";

    /// <inheritdoc />
    public void ApplyViewModel(ApplyViewModelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var state = ResourceChangeHelpers.ResolveVisibleState(context.Model, context.Action);
        AzureRMApimSummaryBuilder.ApplySubresourceSummary(context.Model, state);

        OverrideSensitiveValueWhenNotSecret(context.ResourceChange, context.AttributeChanges, context.ValueFormatterRegistry);
    }

    /// <summary>
    /// Overrides the masked named value on each side on which the resource's secret flag is not true.
    /// </summary>
    /// <param name="resourceChange">The resource change data.</param>
    /// <param name="attributeChanges">The attribute changes computed by the core builder.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    private static void OverrideSensitiveValueWhenNotSecret(
        ResourceChange resourceChange,
        IReadOnlyList<AttributeChangeModel> attributeChanges,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        var (hideBefore, hideAfter) = ReadSecretFlags(resourceChange);
        if (hideBefore && hideAfter)
        {
            return;
        }

        if (attributeChanges is not List<AttributeChangeModel> mutableChanges)
        {
            return;
        }

        var valueIndex = mutableChanges.FindIndex(change =>
            string.Equals(change.Name, ValueAttributeName, StringComparison.OrdinalIgnoreCase));

        if (valueIndex < 0)
        {
            return;
        }

        var beforeValues = JsonFlattener.ConvertToFlatDictionary(resourceChange.Change.Before);
        var afterValues = JsonFlattener.ConvertToFlatDictionary(resourceChange.Change.After);

        beforeValues.TryGetValue(ValueAttributeName, out var beforeValue);
        afterValues.TryGetValue(ValueAttributeName, out var afterValue);

        // An old value that is the secret value now stays hidden (docs/issues/173-markdown-sensitive-leaks/analysis.md).
        hideBefore |= hideAfter && string.Equals(beforeValue, afterValue, StringComparison.Ordinal);
        var row = mutableChanges[valueIndex];
        beforeValue = hideBefore ? row.Before : beforeValue;
        afterValue = hideAfter ? row.After : afterValue;

        var isLarge = IsLargeValue(beforeValue, resourceChange.ProviderName, resourceChange.Type, ValueAttributeName, valueFormatterRegistry)
            || IsLargeValue(afterValue, resourceChange.ProviderName, resourceChange.Type, ValueAttributeName, valueFormatterRegistry);

        mutableChanges[valueIndex] = new AttributeChangeModel
        {
            Name = ValueAttributeName,
            Before = beforeValue,
            After = afterValue,
            IsSensitive = hideBefore || hideAfter,
            IsLarge = isLarge
        };
    }

    /// <summary>
    /// Reads on which sides the value stays hidden: where the <c>secret</c> flag is <c>true</c>, or on both sides when
    /// there is no flag at all.
    /// </summary>
    /// <param name="resourceChange">The resource change.</param>
    /// <returns>Whether the value before and the value after the change stay hidden.</returns>
    private static (bool Before, bool After) ReadSecretFlags(ResourceChange resourceChange)
    {
        var hasBefore = TryGetBooleanValue(JsonFlattener.ConvertToFlatDictionary(resourceChange.Change.Before), SecretAttributeName, out var beforeSecret);
        var hasAfter = TryGetBooleanValue(JsonFlattener.ConvertToFlatDictionary(resourceChange.Change.After), SecretAttributeName, out var afterSecret);
        return !hasBefore && !hasAfter ? (true, true) : (beforeSecret, afterSecret);
    }

    /// <summary>
    /// Attempts to parse a boolean value from a flattened dictionary.
    /// </summary>
    /// <param name="values">Flattened values from Terraform state.</param>
    /// <param name="key">The key to inspect.</param>
    /// <param name="value">The parsed boolean value.</param>
    /// <returns>True when the value was found and parsed successfully.</returns>
    private static bool TryGetBooleanValue(Dictionary<string, string?> values, string key, out bool value)
    {
        if (values.TryGetValue(key, out var rawValue) && bool.TryParse(rawValue, out value))
        {
            return true;
        }

        value = false;
        return false;
    }
}
