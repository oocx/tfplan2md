using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Helper methods for <see cref="ResourceChangeStage"/>.
/// Related feature: docs/features/110-refactoring-opportunities/specification.md.
/// </summary>
internal sealed partial class ResourceChangeStage
{
    /// <summary>
    /// A shared empty configuration reference dictionary returned when no references are found.
    /// Avoids allocating a new instance for every no-op lookup.
    /// </summary>
    private static readonly Dictionary<string, IReadOnlyList<string>> EmptyConfigurationReferences =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves the display label for a computed known-after-apply attribute.
    /// </summary>
    /// <param name="configurationReferences">Configuration references grouped by top-level attribute.</param>
    /// <param name="path">Structured attribute path.</param>
    /// <returns>A formatted known-after-apply label with optional reference context.</returns>
    private static string ResolveKnownAfterApplyLabel(
        IReadOnlyDictionary<string, IReadOnlyList<string>> configurationReferences,
        AttributePath path)
    {
        var topLevelAttribute = path.TopLevelAttributeName;
        if (!string.IsNullOrWhiteSpace(topLevelAttribute)
            && configurationReferences.TryGetValue(topLevelAttribute, out var references)
            && references.Count > 0)
        {
            var selectedReference = ReferenceSelector.SelectBestReference(references);
            if (!string.IsNullOrWhiteSpace(selectedReference))
            {
                return $"(known after apply: {selectedReference})";
            }
        }

        return "(known after apply)";
    }

    /// <summary>
    /// Normalizes resource addresses for configuration lookups by removing instance keys.
    /// </summary>
    /// <param name="address">The resource address to normalize.</param>
    /// <returns>The normalized address without instance keys.</returns>
    private static string NormalizeResourceAddressForReferenceLookup(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return string.Empty;
        }

        if (!address.EndsWith(']'))
        {
            return address;
        }

        var bracketIndex = address.LastIndexOf('[', StringComparison.Ordinal);
        return bracketIndex < 0 ? address : address[..bracketIndex];
    }

    /// <summary>
    /// Determines whether a structured path lies at or below a detected primitive collection path.
    /// </summary>
    /// <param name="key">The structured attribute path.</param>
    /// <param name="collections">The detected collections keyed by structured path.</param>
    /// <returns><c>true</c> when the key is replaced by a compact collection row.</returns>
    private static bool IsUnderCollection(AttributePath key, Dictionary<AttributePath, DetectedCollection> collections)
        => collections.Count > 0 && key.GetAncestors().Any(collections.ContainsKey);

    /// <summary>
    /// Determines the normalized action string from Terraform's action list.
    /// </summary>
    /// <param name="actions">List of Terraform actions.</param>
    /// <returns>The normalized action string for report generation.</returns>
    private static string DetermineAction(IReadOnlyList<string>? actions)
    {
        // Guard against null actions list: System.Text.Json may leave Actions null when the
        // "actions" key is absent from the JSON change object.
        // Related issue: docs/issues/113-argument-null-source/analysis.md.
        if (actions is null || actions.Count == 0)
        {
            return NoOpAction;
        }

        if (actions.Contains(CreateAction) && actions.Contains(DeleteAction))
        {
            return ReplaceAction;
        }

        if (actions.Contains(CreateAction) && actions.Contains(ForgetAction))
        {
            return TerraformActions.ReplaceKeep;
        }

        if (actions.Contains(CreateAction))
        {
            return CreateAction;
        }

        if (actions.Contains(DeleteAction))
        {
            return DeleteAction;
        }

        if (actions.Contains(UpdateAction))
        {
            return UpdateAction;
        }

        if (actions.Contains(ReadAction))
        {
            return ReadAction;
        }

        if (actions.Contains(OpenAction))
        {
            return OpenAction;
        }

        if (actions.Contains(NoOpAction))
        {
            return NoOpAction;
        }

        if (actions.Contains(ForgetAction))
        {
            return ForgetAction;
        }

        Console.Error.WriteLine(
            $"Warning: Encountered unknown Terraform action set: [{string.Join(", ", actions)}]; classifying as '{UnknownAction}'.");

        return UnknownAction;
    }

    /// <summary>
    /// Applies known-after-apply display overrides for computed attributes.
    /// </summary>
    /// <param name="change">Terraform change object.</param>
    /// <param name="configurationReferences">Configuration references grouped by top-level attribute.</param>
    /// <param name="key">Flattened attribute key, used for the reference label.</param>
    /// <param name="unknownPath">
    /// The indexed after-side path checked against <c>after_unknown</c>, or <c>null</c> when the value does not exist
    /// after (docs/features/158-name-matched-object-lists/design.md, section 4).
    /// </param>
    /// <param name="hidden">The sides that are hidden.</param>
    /// <param name="beforeDisplay">The display before value to update when needed.</param>
    /// <param name="afterDisplay">The display after value to update.</param>
    /// <param name="valuesEqual">Equality flag to update when value should be forced as changed.</param>
    private static void ApplyComputedKnownAfterApplyOverride(
        Change change,
        IReadOnlyDictionary<string, IReadOnlyList<string>> configurationReferences,
        AttributePath key,
        AttributePath? unknownPath,
        (bool Before, bool After) hidden,
        ref string? beforeDisplay,
        ref string? afterDisplay,
        ref bool valuesEqual)
    {
        var isUnknownAfterApply = afterDisplay is null || string.Equals(afterDisplay, SensitiveMask, StringComparison.Ordinal);
        isUnknownAfterApply = isUnknownAfterApply
            && unknownPath is not null
            && AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, unknownPath);
        if (!isUnknownAfterApply)
        {
            return;
        }

        var displayLabel = ResolveKnownAfterApplyLabel(configurationReferences, key);
        beforeDisplay = hidden.Before ? SensitiveMask : beforeDisplay;
        afterDisplay = hidden.After ? $"🔒{displayLabel}" : displayLabel;

        valuesEqual = false;
    }

    /// <summary>
    /// Builds configuration references for one resource address.
    /// </summary>
    /// <param name="normalizedAddress">Normalized resource address without instance key.</param>
    /// <param name="configurationReferencesByAddress">Configuration references grouped by normalized resource address.</param>
    /// <returns>The attribute reference map for the resource.</returns>
    private static Dictionary<string, IReadOnlyList<string>> BuildConfigurationReferencesForResource(
        string normalizedAddress,
        IReadOnlyDictionary<string, Dictionary<string, IReadOnlyList<string>>> configurationReferencesByAddress)
    {
        if (string.IsNullOrWhiteSpace(normalizedAddress) || configurationReferencesByAddress.Count == 0)
        {
            return EmptyConfigurationReferences;
        }

        if (configurationReferencesByAddress.TryGetValue(normalizedAddress, out var references))
        {
            return references;
        }

        return EmptyConfigurationReferences;
    }

    /// <summary>
    /// Compares scalar before/after entries by both text value and <see cref="JsonValueKind"/>, while keeping absent
    /// values and JSON <c>null</c> equivalent unless one side is a literal <c>"null"</c> string.
    /// </summary>
    private static bool AreScalarEntriesEqual(
        bool hasBefore,
        NamedFlatPathEntry beforeEntry,
        bool hasAfter,
        NamedFlatPathEntry afterEntry)
    {
        if (!string.Equals(beforeEntry.Value, afterEntry.Value, StringComparison.Ordinal))
        {
            return false;
        }

        if (beforeEntry.Value is null && afterEntry.Value is null)
        {
            return (!hasBefore || beforeEntry.Kind == JsonValueKind.Null)
                && (!hasAfter || afterEntry.Kind == JsonValueKind.Null);
        }

        return beforeEntry.Kind == afterEntry.Kind;
    }

    /// <summary>
    /// Computes the masked or type-disambiguated display values for a scalar attribute row.
    /// </summary>
    private static (string? Before, string? After) ResolveScalarDisplayValues(
        (bool Before, bool After) hidden,
        bool valuesEqual,
        bool hasBefore,
        NamedFlatPathEntry beforeEntry,
        bool hasAfter,
        NamedFlatPathEntry afterEntry)
    {
        if (hidden.Before || hidden.After)
        {
            return (hidden.Before ? SensitiveMask : beforeEntry.Value, hidden.After ? SensitiveMask : afterEntry.Value);
        }

        if (valuesEqual || !hasBefore || !hasAfter)
        {
            return (beforeEntry.Value, afterEntry.Value);
        }

        return DisambiguateTypedDisplay(beforeEntry, afterEntry, beforeEntry.Value, afterEntry.Value);
    }

    /// <summary>
    /// Quotes a string value when before and after differ in <see cref="JsonValueKind"/> and render identically or
    /// look equal (such as <c>true</c> vs <c>"true"</c>, <c>42</c> vs <c>"42"</c>, or <c>null</c> vs <c>"null"</c>).
    /// </summary>
    private static (string? Before, string? After) DisambiguateTypedDisplay(
        NamedFlatPathEntry beforeEntry,
        NamedFlatPathEntry afterEntry,
        string? beforeDisplay,
        string? afterDisplay)
    {
        if (beforeEntry.Kind == afterEntry.Kind)
        {
            return (beforeDisplay, afterDisplay);
        }

        if (beforeEntry.Kind == JsonValueKind.String && NeedsTypeDisambiguation(beforeEntry.Value, afterEntry))
        {
            beforeDisplay = $"\"{beforeEntry.Value}\"";
        }

        if (afterEntry.Kind == JsonValueKind.String && NeedsTypeDisambiguation(afterEntry.Value, beforeEntry))
        {
            afterDisplay = $"\"{afterEntry.Value}\"";
        }

        return (beforeDisplay, afterDisplay);
    }

    /// <summary>
    /// Determines whether a string value looks equivalent to a non-string peer value (<c>true</c>/<c>false</c>,
    /// <c>null</c>, or a matching numeric literal).
    /// </summary>
    private static bool NeedsTypeDisambiguation(string? stringValue, NamedFlatPathEntry otherEntry)
    {
        if (otherEntry.Kind == JsonValueKind.Null)
        {
            return string.Equals(stringValue, "null", StringComparison.Ordinal);
        }

        if (otherEntry.Kind is JsonValueKind.True or JsonValueKind.False)
        {
            return string.Equals(stringValue, otherEntry.Value, StringComparison.Ordinal);
        }

        if (otherEntry.Kind != JsonValueKind.Number)
        {
            return false;
        }

        return string.Equals(stringValue, otherEntry.Value, StringComparison.Ordinal)
            || (decimal.TryParse(stringValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedString)
                && decimal.TryParse(otherEntry.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedOther)
                && parsedString == parsedOther);
    }

    /// <summary>
    /// Maps a normalized action string to a display symbol.
    /// </summary>
    /// <param name="action">The normalized action string.</param>
    /// <returns>The corresponding display symbol.</returns>
    private static string GetActionSymbol(string action)
    {
        return TerraformActions.GetSymbol(action);
    }
}
