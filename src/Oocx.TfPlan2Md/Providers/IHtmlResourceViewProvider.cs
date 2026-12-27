namespace Oocx.TfPlan2Md.Providers;

/// <summary>
/// Represents a Terraform provider that contributes HTML views of its resource types.
/// </summary>
/// <remarks>
/// A view writes its parts into the generic HTML resource card and claims the attribute rows it writes; the HTML
/// namespace never depends on the providers.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.7 step 4).
/// </remarks>
internal interface IHtmlResourceViewProvider
{
    /// <summary>
    /// Creates the provider's HTML resource views.
    /// </summary>
    /// <returns>The views, one per resource type.</returns>
    IEnumerable<HtmlGeneration.Views.IHtmlResourceView> CreateHtmlResourceViews();
}
