namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Centralizes action icon glyphs used across view models and summaries.
/// Related feature: docs/features/061-extensible-provider-registry/specification.md.
/// </summary>
internal static class ActionIcons
{
    /// <summary>
    /// Icon used for added resources or rows.
    /// </summary>
    internal const string Add = "➕";

    /// <summary>
    /// Icon used for updated resources or rows.
    /// </summary>
    internal const string Update = "🔄";

    /// <summary>
    /// Icon used for deleted resources or rows.
    /// </summary>
    internal const string Delete = "❌";

    /// <summary>
    /// Icon used for forget actions (removed from Terraform state without destroying infrastructure).
    /// </summary>
    internal const string Forget = "⏏️";

    /// <summary>
    /// Icon used for unchanged resources or rows.
    /// </summary>
    internal const string Unchanged = "⏺️";

    /// <summary>
    /// Icon used for replace actions.
    /// </summary>
    internal const string Replace = "♻️";

    /// <summary>
    /// Icon used in a child row for a replacement that keeps the old object. A row has no room for the words, so it shows
    /// both symbols: replaced, and no longer managed.
    /// Related feature: docs/features/171-html-output/specification-terraform-1-17.md.
    /// </summary>
    internal const string ReplaceKeepRow = Replace + Forget;

    /// <summary>
    /// Placeholder icon for no-op actions.
    /// </summary>
    internal const string NoOp = " ";
}
