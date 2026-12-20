using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Import metadata extraction and sensitivity masking helpers for <see cref="ResourceChangeStage"/>.
/// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
/// </summary>
internal sealed partial class ResourceChangeStage
{
    /// <summary>
    /// Root path checking for <c>identity</c> blocks marked directly in sensitivity metadata.
    /// </summary>
    private static readonly AttributePath IdentitySensitivityPrefix = AttributePath.Empty.AppendProperty("identity");

    /// <summary>
    /// Root path checking for <c>importing.identity</c> blocks marked in sensitivity metadata.
    /// </summary>
    private static readonly AttributePath ImportingIdentitySensitivityPrefix =
        AttributePath.Empty.AppendProperty("importing").AppendProperty("identity");

    /// <summary>
    /// Resolves import presence, raw ID, formatted identity details, and unknown status from <see cref="Importing"/>.
    /// </summary>
    /// <param name="importing">The parsed import metadata from the Terraform plan.</param>
    /// <param name="beforeSensitive">Flattened structured sensitivity dictionary for before state.</param>
    /// <param name="afterSensitive">Flattened structured sensitivity dictionary for after state.</param>
    /// <param name="showSensitive">Whether sensitive values may be rendered unmasked.</param>
    /// <returns>The normalized import metadata tuple for <see cref="Reporting.ResourceChangeModel"/>.</returns>
    private static (bool IsImported, string? ImportId, string? ImportIdentityDetails, bool IsImportUnknown) ResolveImportMetadata(
        Importing? importing,
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive,
        bool showSensitive)
    {
        if (importing is null)
        {
            return (false, null, null, false);
        }

        var importId = string.IsNullOrWhiteSpace(importing.Id) ? null : importing.Id;
        var isImportUnknown = importing.Unknown == true;
        var hasIdentity = importing.Identity is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined };

        if (importId is null && !hasIdentity && !isImportUnknown)
        {
            return (false, null, null, false);
        }

        var identityDetails = importId is null && hasIdentity
            ? FormatIdentityDetails(importing.Identity!.Value, isImportUnknown, beforeSensitive, afterSensitive, showSensitive)
            : null;

        return (true, importId, identityDetails, isImportUnknown);
    }

    /// <summary>
    /// Formats an <c>importing.identity</c> JSON element into a table-safe <c>Identity: ...</c> summary, masking
    /// values marked sensitive when <paramref name="showSensitive"/> is <c>false</c>.
    /// </summary>
    /// <param name="identity">The non-null JSON identity element.</param>
    /// <param name="isImportUnknown">Whether <c>importing.unknown</c> is set to <c>true</c>.</param>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <returns>The formatted identity string, or <c>null</c> when an empty identity defers to <paramref name="isImportUnknown"/>.</returns>
    private static string? FormatIdentityDetails(
        JsonElement identity,
        bool isImportUnknown,
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive,
        bool showSensitive)
    {
        var entries = JsonFlattener.ConvertToFlatPathDictionary(identity);
        if (entries.Count == 0)
        {
            if (isImportUnknown)
            {
                return null;
            }

            if (!showSensitive && IsWholeIdentitySensitive(beforeSensitive, afterSensitive))
            {
                return $"Identity: {SensitiveMask}";
            }

            return identity.ValueKind == JsonValueKind.Array ? "Identity: `[]`" : "Identity: `{}`";
        }

        if (!showSensitive && IsWholeIdentitySensitive(beforeSensitive, afterSensitive))
        {
            return $"Identity: {SensitiveMask}";
        }

        if (entries.Count == 1 && entries.TryGetValue(AttributePath.Empty, out var scalarValue))
        {
            var displayScalar = FormatIdentityValue(AttributePath.Empty, scalarValue, beforeSensitive, afterSensitive, showSensitive);
            return $"Identity: {displayScalar}";
        }

        var formattedPairs = entries
            .Select(entry => FormatIdentityPair(entry.Key, entry.Value, beforeSensitive, afterSensitive, showSensitive));
        return $"Identity: {string.Join(", ", formattedPairs)}";
    }

    /// <summary>
    /// Determines whether sensitivity metadata marks either the entire resource or the <c>identity</c> block sensitive.
    /// </summary>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <returns><c>true</c> if the whole identity payload should be masked as a single token.</returns>
    private static bool IsWholeIdentitySensitive(
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive)
        => SensitivityHelper.IsRootSensitive(beforeSensitive)
            || SensitivityHelper.IsRootSensitive(afterSensitive)
            || SensitivityHelper.IsSensitiveAttribute(IdentitySensitivityPrefix, IdentitySensitivityPrefix, beforeSensitive, afterSensitive)
            || SensitivityHelper.IsSensitiveAttribute(ImportingIdentitySensitivityPrefix, ImportingIdentitySensitivityPrefix, beforeSensitive, afterSensitive);

    /// <summary>
    /// Formats a single <c>key=value</c> identity attribute for the Refactoring Summary table cell.
    /// </summary>
    /// <param name="path">The structured attribute path within <c>importing.identity</c>.</param>
    /// <param name="value">The raw scalar value.</param>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <returns>Formatted <c>key=`value`</c> or <c>key=(sensitive)</c> text.</returns>
    private static string FormatIdentityPair(
        AttributePath path,
        string? value,
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive,
        bool showSensitive)
    {
        var escapedKey = MarkdownHelpers.EscapeMarkdownTableCell(path.FormatDisplay());
        var formattedValue = FormatIdentityValue(path, value, beforeSensitive, afterSensitive, showSensitive);
        return $"{escapedKey}={formattedValue}";
    }

    /// <summary>
    /// Formats or masks one scalar value extracted from <c>importing.identity</c>.
    /// </summary>
    /// <param name="path">The structured attribute path within <c>importing.identity</c>.</param>
    /// <param name="value">The raw scalar value, or <c>null</c> for JSON <c>null</c>.</param>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <returns>The masked or inline-code-formatted display text.</returns>
    private static string FormatIdentityValue(
        AttributePath path,
        string? value,
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive,
        bool showSensitive)
    {
        if (!showSensitive && IsIdentityEntrySensitive(path, beforeSensitive, afterSensitive))
        {
            return SensitiveMask;
        }

        return value is null ? "-" : MarkdownHelpers.FormatCodeTable(value);
    }

    /// <summary>
    /// Checks whether a single identity entry path is sensitive via resource attribute, <c>identity.*</c>, or
    /// <c>importing.identity.*</c> sensitivity marks.
    /// </summary>
    /// <param name="path">The structured attribute path within <c>importing.identity</c>.</param>
    /// <param name="beforeSensitive">Flattened before-state sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-state sensitivity map.</param>
    /// <returns><c>true</c> when the entry is covered by sensitivity metadata.</returns>
    private static bool IsIdentityEntrySensitive(
        AttributePath path,
        IReadOnlyDictionary<AttributePath, string?> beforeSensitive,
        IReadOnlyDictionary<AttributePath, string?> afterSensitive)
    {
        if (path.IsEmpty)
        {
            return false;
        }

        var identityPath = IdentitySensitivityPrefix.Append(path);
        var importingIdentityPath = ImportingIdentitySensitivityPrefix.Append(path);
        return SensitivityHelper.IsSensitiveAttribute(path, path, beforeSensitive, afterSensitive)
            || SensitivityHelper.IsSensitiveAttribute(identityPath, identityPath, beforeSensitive, afterSensitive)
            || SensitivityHelper.IsSensitiveAttribute(importingIdentityPath, importingIdentityPath, beforeSensitive, afterSensitive);
    }
}
