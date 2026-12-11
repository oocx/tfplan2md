namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Formats references to <c>relevant_attributes</c> entries for "Other plan inputs" and the inline
/// Forced replacement and Depends on annotations.
/// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 4).
/// </summary>
internal static class PlanInputReferenceFormatter
{
    /// <summary>
    /// Joins a resource address and an attribute path. A whole-object entry (empty path) is the bare address.
    /// </summary>
    /// <param name="resource">Address of the upstream resource.</param>
    /// <param name="attributePath">Formatted attribute path, or an empty string for a whole-object entry.</param>
    /// <returns>The reference text, without code formatting.</returns>
    public static string Format(string resource, string? attributePath)
    {
        return string.IsNullOrEmpty(attributePath) ? resource : $"{resource}.{attributePath}";
    }
}
