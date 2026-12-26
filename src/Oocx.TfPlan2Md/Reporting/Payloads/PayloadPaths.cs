using Oocx.TfPlan2Md.Platforms.Azure;

namespace Oocx.TfPlan2Md.Reporting.Payloads;

/// <summary>
/// Path and size rules of JSON payload attributes, shared by the providers that have one.
/// </summary>
/// <remarks>
/// Related features: docs/features/028-azapi-resource-template, docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
internal static class PayloadPaths
{
    /// <summary>The longest value that is not shown as a large one.</summary>
    private const int LargeValueLength = 100;

    /// <summary>
    /// Returns whether a row path is the attribute itself or lies inside it.
    /// </summary>
    /// <param name="path">The row path.</param>
    /// <param name="root">The attribute.</param>
    /// <returns><c>true</c> when the path belongs to the attribute.</returns>
    internal static bool MatchesPathPrefix(string path, string root)
        => string.Equals(path, root, StringComparison.Ordinal)
           || path.StartsWith(root + ".", StringComparison.Ordinal)
           || path.StartsWith(root + "[", StringComparison.Ordinal);

    /// <summary>
    /// Returns whether a value is shown as a large value: it has several lines, or it is long and no Azure resource ID.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> for a large value.</returns>
    internal static bool IsLarge(string? value)
        => value is not null && (value.AsSpan().ContainsAny('\n', '\r') || (value.Length > LargeValueLength && !AzureScopeParser.IsAzureResourceId(value)));
}
