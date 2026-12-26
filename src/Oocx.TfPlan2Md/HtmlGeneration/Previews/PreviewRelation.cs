namespace Oocx.TfPlan2Md.HtmlGeneration.Previews;

/// <summary>
/// Says which attributes of a resource type assign something to another resource, such as a role to an identity or a
/// member to a group. The preview of that other resource lists it.
/// </summary>
/// <remarks>
/// Providers contribute these as data; the preview reads the attributes from the masked states.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </remarks>
/// <param name="Title">The heading of the list, such as <c>Role assignments</c>.</param>
/// <param name="ResourceType">The type of the resource that assigns.</param>
/// <param name="TargetAttribute">Its attribute with the ID of the other resource, or <c>null</c> when it lists its own.</param>
/// <param name="ValueAttributes">Its attributes that name what is assigned; the first one with a value counts.</param>
internal sealed record PreviewRelation(string Title, string ResourceType, string? TargetAttribute, params string[] ValueAttributes)
{
    /// <summary>Gets the attribute with the scope of the assignment, or <c>null</c>.</summary>
    internal string? ScopeAttribute { get; init; }
}
