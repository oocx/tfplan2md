using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Masked states of a resource change. Summary builders, tag badges, provider views and row extractors that read state
/// read these instead of the raw state, so every sensitive value shows as <c>(sensitive)</c> in place and the resource
/// keeps its customized view (Maintainer decision 4 in docs/issues/167-rendering-fixes/analysis.md, scope D).
/// </summary>
public partial class ResourceChangeModel
{
    /// <summary>
    /// The masking of this resource's states, created on first use.
    /// </summary>
    private MaskedStates? _maskedStates;

    /// <summary>
    /// The masked before state, once computed.
    /// </summary>
    private object? _maskedBefore;

    /// <summary>
    /// The masked after state, once computed.
    /// </summary>
    private object? _maskedAfter;

    /// <summary>
    /// Whether <see cref="_maskedBefore"/> and <see cref="_maskedAfter"/> are computed.
    /// </summary>
    private bool _hasMaskedJson;

    /// <summary>
    /// The masked resource change without raw attributes, once computed.
    /// </summary>
    private Parsing.ResourceChange? _maskedResourceChange;

    /// <summary>
    /// Gets a value indicating whether the report shows sensitive values (<c>--show-sensitive</c>). The default
    /// <c>false</c> masks, so a model built without the option never reveals values.
    /// </summary>
    internal bool ShowSensitive { get; init; }

    /// <summary>
    /// Gets the before state with every value marked sensitive on either side masked. Equals <see cref="BeforeJson"/>
    /// when sensitive values are shown or nothing is marked.
    /// </summary>
    internal object? MaskedBeforeJson
    {
        get
        {
            EnsureMaskedJson();
            return _maskedBefore;
        }
    }

    /// <summary>
    /// Gets the after state with every value marked sensitive on either side masked. Equals <see cref="AfterJson"/>
    /// when sensitive values are shown or nothing is marked.
    /// </summary>
    internal object? MaskedAfterJson
    {
        get
        {
            EnsureMaskedJson();
            return _maskedAfter;
        }
    }

    /// <summary>
    /// Returns the parsed resource change with masked before and after states, for provider view model factories that
    /// read <see cref="ResourceChange"/>.
    /// </summary>
    /// <param name="keepRaw">Top-level attributes the caller masks itself, copied unmasked.</param>
    /// <returns>The masked resource change, or <c>null</c> when no parsed change is available.</returns>
    internal Parsing.ResourceChange? MaskedResourceChange(params string[] keepRaw)
    {
        if (ResourceChange is null)
        {
            return null;
        }

        if (keepRaw.Length > 0)
        {
            return Mask(ResourceChange, keepRaw);
        }

        if (_maskedResourceChange is null)
        {
            _maskedResourceChange = Mask(ResourceChange, []);
        }

        return _maskedResourceChange;
    }

    /// <summary>
    /// Returns <paramref name="change"/> with its before and after states masked by this resource's sensitivity.
    /// </summary>
    /// <param name="change">The parsed change of this resource.</param>
    /// <param name="keepRaw">Top-level attributes the caller masks itself, copied unmasked.</param>
    /// <returns>The masked resource change.</returns>
    internal Parsing.ResourceChange Mask(Parsing.ResourceChange change, IReadOnlyCollection<string> keepRaw)
        => change with
        {
            Change = change.Change with
            {
                Before = Masking().Mask(change.Change.Before, keepRaw),
                After = Masking().Mask(change.Change.After, keepRaw)
            }
        };

    /// <summary>
    /// Computes the masked before and after states on first use.
    /// </summary>
    private void EnsureMaskedJson()
    {
        if (_hasMaskedJson)
        {
            return;
        }

        _maskedBefore = Masking().Mask(BeforeJson, []);
        _maskedAfter = Masking().Mask(AfterJson, []);
        _hasMaskedJson = true;
    }

    /// <summary>
    /// Returns the masking of this resource, so every masked state shares its tokens.
    /// </summary>
    /// <returns>The masking.</returns>
    private MaskedStates Masking()
    {
        if (_maskedStates is null)
        {
            _maskedStates = new MaskedStates(BeforeSensitive, AfterSensitive, ShowSensitive);
        }

        return _maskedStates;
    }
}
