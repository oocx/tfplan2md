using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Masks the states of one resource change and hands out its sensitive-value tokens, so equal raw values of the
/// resource share a token across the before and after state and every reader of the resource.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D, Maintainer decision 4).
/// </summary>
/// <param name="beforeSensitive">The <c>before_sensitive</c> structure.</param>
/// <param name="afterSensitive">The <c>after_sensitive</c> structure.</param>
/// <param name="showSensitive">Whether sensitive values are shown, in which case states stay raw.</param>
internal sealed class MaskedStates(object? beforeSensitive, object? afterSensitive, bool showSensitive)
{
    /// <summary>
    /// The tokens handed out for this resource, by raw JSON text.
    /// </summary>
    private readonly Dictionary<string, string> _tokens = new(StringComparer.Ordinal);

    /// <summary>
    /// Masks the sensitive values of a state unless sensitive values are shown.
    /// </summary>
    /// <param name="state">The before or after state.</param>
    /// <param name="keepRaw">Top-level attributes copied unmasked because the caller masks them itself.</param>
    /// <returns>The state to display.</returns>
    internal object? Mask(object? state, IReadOnlyCollection<string> keepRaw)
        => showSensitive ? state : SensitiveStateMasker.Mask(state, beforeSensitive, afterSensitive, TokenFor, keepRaw);

    /// <summary>
    /// Returns the token for a raw scalar value of this resource.
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <returns>The token shared by every equal value of this resource.</returns>
    private string TokenFor(JsonElement value)
    {
        lock (_tokens)
        {
            var key = value.GetRawText();
            if (!_tokens.TryGetValue(key, out var token))
            {
                token = SensitiveValueTokens.Create();
                _tokens[key] = token;
            }

            return token;
        }
    }
}
