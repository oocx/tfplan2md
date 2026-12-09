using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Replaces the values of a Terraform state that are marked sensitive with <see cref="SensitiveValueTokens"/>, so code
/// that reads raw state (summaries, tag badges, provider views, row extractors, AzApi metadata) shows
/// <c>(sensitive)</c> in place and keeps its tables and summaries.
/// </summary>
/// <remarks>
/// A value counts as sensitive when the <c>before_sensitive</c> or the <c>after_sensitive</c> structure marks it or one of
/// its ancestors with <c>true</c>, the same either-side rule the attribute tables use. The masked state keeps the shape
/// of the raw state: objects keep their property names and arrays their length, and only the scalar leaves beneath a
/// mark become tokens (<c>null</c> and empty strings stay as they are, like an absent value). Provider views therefore still find their rule lists and blocks.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D, Maintainer decision 4).
/// </remarks>
internal static class SensitiveStateMasker
{
    /// <summary>
    /// Returns <paramref name="state"/> with every value marked sensitive on either side replaced by a token.
    /// </summary>
    /// <param name="state">The before or after state, normally a <see cref="JsonElement"/>.</param>
    /// <param name="beforeSensitive">The <c>before_sensitive</c> structure.</param>
    /// <param name="afterSensitive">The <c>after_sensitive</c> structure.</param>
    /// <param name="tokenFor">Returns the token for a raw scalar value; equal values must get equal tokens.</param>
    /// <param name="keepRaw">Top-level attributes copied unmasked because the caller masks them itself.</param>
    /// <returns>The masked state, or the unchanged state when nothing outside <paramref name="keepRaw"/> is marked.</returns>
    internal static object? Mask(
        object? state,
        object? beforeSensitive,
        object? afterSensitive,
        Func<JsonElement, string> tokenFor,
        IReadOnlyCollection<string> keepRaw)
    {
        if (state is not JsonElement element)
        {
            return state;
        }

        var marks = new[] { beforeSensitive, afterSensitive }
            .OfType<JsonElement>()
            .Where(HasTrueMark)
            .ToList();
        if (marks.Count == 0)
        {
            return state;
        }

        var masking = new SensitiveStateMaskWriter(tokenFor, keepRaw);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            if (marks.Exists(mark => mark.ValueKind == JsonValueKind.True))
            {
                masking.WriteSensitive(writer, element, isRoot: true);
            }
            else
            {
                masking.Write(writer, element, marks, isRoot: true);
            }
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Checks whether a sensitivity structure contains a <c>true</c> mark anywhere.
    /// </summary>
    /// <param name="mark">The sensitivity structure.</param>
    /// <returns><c>true</c> when at least one value is marked sensitive.</returns>
    internal static bool HasTrueMark(JsonElement mark) => mark.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Object => mark.EnumerateObject().Any(property => HasTrueMark(property.Value)),
        JsonValueKind.Array => mark.EnumerateArray().Any(HasTrueMark),
        _ => false
    };
}
