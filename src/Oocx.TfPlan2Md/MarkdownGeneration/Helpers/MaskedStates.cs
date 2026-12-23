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
    /// Masks the values of the before state that Terraform marks there.
    /// </summary>
    /// <param name="state">The before state.</param>
    /// <param name="keepRaw">The top-level attributes that stay as they are.</param>
    /// <returns>The masked state.</returns>
    internal object? MaskBefore(object? state, IReadOnlyCollection<string> keepRaw)
        => showSensitive ? state : SensitiveStateMasker.Mask(state, beforeSensitive, null, TokenFor, keepRaw);

    /// <summary>
    /// Masks the values of the after state that Terraform marks there.
    /// </summary>
    /// <param name="state">The after state.</param>
    /// <param name="keepRaw">The top-level attributes that stay as they are.</param>
    /// <returns>The masked state.</returns>
    internal object? MaskAfter(object? state, IReadOnlyCollection<string> keepRaw)
        => showSensitive ? state : SensitiveStateMasker.Mask(state, null, afterSensitive, TokenFor, keepRaw);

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
