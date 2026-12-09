using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Sensitivity helpers of a resource change. Provider renderers, row extractors and summary builders that read raw state
/// use them either to read a state without the sensitive values or to fall back to the sensitivity-aware default
/// rendering. Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
public partial class ResourceChangeModel
{
    /// <summary>
    /// Caches the flattened paths that either sensitivity structure marks with <c>true</c>.
    /// </summary>
    private IReadOnlyList<string>? _sensitivePaths;

    /// <summary>
    /// Gets a value indicating whether the report shows sensitive values (<c>--show-sensitive</c>). The default
    /// <c>false</c> masks, so a model built without the option never reveals values.
    /// </summary>
    internal bool ShowSensitive { get; init; }

    /// <summary>
    /// Gets the before state without the values marked sensitive on either side, for code that only displays context.
    /// Equals <see cref="BeforeJson"/> when sensitive values are shown.
    /// </summary>
    internal object? VisibleBeforeJson => Visible(BeforeJson);

    /// <summary>
    /// Gets the after state without the values marked sensitive on either side, for code that only displays context.
    /// Equals <see cref="AfterJson"/> when sensitive values are shown.
    /// </summary>
    internal object? VisibleAfterJson => Visible(AfterJson);

    /// <summary>
    /// Checks whether the report masks any value of this resource.
    /// </summary>
    /// <param name="exceptAttributes">Top-level attributes whose marks the caller handles itself and therefore ignores.</param>
    /// <returns><c>true</c> when a value outside <paramref name="exceptAttributes"/> is masked.</returns>
    internal bool HasMaskedValues(params string[] exceptAttributes)
        => !ShowSensitive && SensitivityHelper.HasSensitivePathOutside(SensitivePaths(), exceptAttributes);

    /// <summary>
    /// Checks whether the report masks the top-level attribute <paramref name="attribute"/> or anything beneath it.
    /// </summary>
    /// <param name="attribute">The top-level attribute name.</param>
    /// <returns><c>true</c> when the attribute, one of its descendants or the whole resource is masked.</returns>
    internal bool HasMaskedValuesUnder(string attribute)
        => !ShowSensitive && SensitivityHelper.HasSensitivePathUnder(SensitivePaths(), attribute);

    /// <summary>
    /// Removes sensitive values from a state unless sensitive values are shown.
    /// </summary>
    /// <param name="state">The before or after state.</param>
    /// <returns>The state to display.</returns>
    private object? Visible(object? state)
        => ShowSensitive ? state : SensitiveStateFilter.RemoveSensitive(state, BeforeSensitive, AfterSensitive);

    /// <summary>
    /// Returns the flattened paths marked <c>true</c> in either sensitivity structure; the empty path means the whole resource.
    /// </summary>
    /// <returns>The sensitive paths.</returns>
    private IReadOnlyList<string> SensitivePaths()
        => _sensitivePaths ??= SensitivityHelper.GetSensitivePaths(BeforeSensitive, AfterSensitive);
}
