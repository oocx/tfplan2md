namespace Oocx.TfPlan2Md.HtmlGeneration.Explanations;

/// <summary>
/// Explains one kind of attribute value, such as an address range or a duration.
/// </summary>
/// <remarks>
/// An explainer gets only values the report shows, never a masked one, and calculates everything from the value or from
/// data compiled into the binary (R6, R7). Providers contribute the kinds of their own resource types through
/// <c>IHtmlInsightProvider</c>; this namespace never depends on the providers.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal interface IValueExplainer
{
    /// <summary>
    /// Describes a value.
    /// </summary>
    /// <param name="resourceType">The Terraform type of the resource.</param>
    /// <param name="path">The attribute path.</param>
    /// <param name="value">The value, which the report shows.</param>
    /// <returns>The description, or <c>null</c> when the value is not of this kind or not known.</returns>
    ValueDescription? Describe(string resourceType, string path, string value);

    /// <summary>
    /// Says how two described values differ, when that is more than the two descriptions say.
    /// </summary>
    /// <param name="before">The value before the change.</param>
    /// <param name="after">The value after the change.</param>
    /// <returns>A sentence, or <c>null</c>.</returns>
    string? Compare(string before, string after) => null;
}

/// <summary>
/// What a value means.
/// </summary>
/// <param name="Text">The meaning in words, without a full stop.</param>
internal sealed record ValueDescription(string Text)
{
    /// <summary>Gets the schedule to draw as a week, or <c>null</c>.</summary>
    internal CronSchedule? Week { get; init; }
}
