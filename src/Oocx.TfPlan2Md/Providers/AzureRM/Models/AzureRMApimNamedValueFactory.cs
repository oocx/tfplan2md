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
        context.Model.SummaryHtml = AzureRMApimSummaryBuilder.BuildSubresourceSummaryHtml(context.Model, state);

        OverrideSensitiveValueWhenNotSecret(context.ResourceChange, context.AttributeChanges, context.ValueFormatterRegistry);
    }

    /// <summary>
    /// Overrides the masked named value when the resource's secret flag is false on both sides.
    /// </summary>
    /// <param name="resourceChange">The resource change data.</param>
    /// <param name="attributeChanges">The attribute changes computed by the core builder.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    private static void OverrideSensitiveValueWhenNotSecret(
        ResourceChange resourceChange,
        IReadOnlyList<AttributeChangeModel> attributeChanges,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (IsSecretOnEitherSide(resourceChange))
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

        var isLarge = IsLargeValue(beforeValue, resourceChange.ProviderName, resourceChange.Type, ValueAttributeName, valueFormatterRegistry)
            || IsLargeValue(afterValue, resourceChange.ProviderName, resourceChange.Type, ValueAttributeName, valueFormatterRegistry);

        mutableChanges[valueIndex] = new AttributeChangeModel
        {
            Name = ValueAttributeName,
            Before = beforeValue,
            After = afterValue,
            IsSensitive = false,
            IsLarge = isLarge
        };
    }

    /// <summary>
    /// Checks whether the named value is secret on either side. The value may only be unmasked when every side that has
    /// a <c>secret</c> flag says <c>false</c>: going from <c>secret = true</c> to <c>false</c> would otherwise show the
    /// former secret in the before column (docs/issues/167-rendering-fixes/analysis.md, D6).
    /// </summary>
    /// <param name="resourceChange">The resource change.</param>
    /// <returns><c>true</c> when either side is secret or neither side has a <c>secret</c> flag.</returns>
    private static bool IsSecretOnEitherSide(ResourceChange resourceChange)
    {
        var hasBefore = TryGetBooleanValue(JsonFlattener.ConvertToFlatDictionary(resourceChange.Change.Before), SecretAttributeName, out var beforeSecret);
        var hasAfter = TryGetBooleanValue(JsonFlattener.ConvertToFlatDictionary(resourceChange.Change.After), SecretAttributeName, out var afterSecret);
        return (!hasBefore && !hasAfter) || beforeSecret || afterSecret;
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
