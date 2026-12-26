using System.Collections.Generic;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Providers.MsGraph.Html;
using Oocx.TfPlan2Md.Providers.MsGraph.Models;
using Oocx.TfPlan2Md.Providers.MsGraph.Renderers;

namespace Oocx.TfPlan2Md.Providers.MsGraph;

/// <summary>
/// Provider module for Microsoft Graph resources.
/// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Provider registration module references all provider-specific types.")]
internal sealed class MsGraphModule : IProvider, IResourceRendererProvider, MarkdownGeneration.Identity.IIdentityKindProvider, IHtmlResourceViewProvider, IHtmlInsightProvider
{
    /// <summary>Identity kinds of msgraph resources (feature 147).</summary>
    private readonly MsGraphIdentityKindProvider _identityKinds = new();

    /// <inheritdoc />
    public MarkdownGeneration.Identity.IdentityKind? GetKind(string resourceType, System.Text.Json.JsonElement? state)
        => _identityKinds.GetKind(resourceType, state);

    /// <inheritdoc />
    public string ProviderName => "msgraph";

    /// <inheritdoc />
    public string TemplateResourcePrefix => "Oocx.TfPlan2Md.Providers.MsGraph.Templates.";

    /// <inheritdoc />
    public void RegisterFactories(IResourceViewModelFactoryRegistry registry)
    {
        var factory = new MsGraphResourceViewModelFactory();
        registry.RegisterFactory("msgraph_resource", factory);
        registry.RegisterFactory("msgraph_update_resource", factory);
    }

    /// <inheritdoc />
    public IEnumerable<IHtmlResourceView> CreateHtmlResourceViews() =>
    [
        new MsGraphHtmlView("msgraph_resource"),
        new MsGraphHtmlView("msgraph_update_resource"),
    ];

    /// <inheritdoc/>
    public IEnumerable<HtmlGeneration.ReviewNoteSource> CreateReviewNoteSources()
        => [new(options => options.ConditionalAccessFlow, model => Shared.ConditionalAccess.PolicyNotes.Find(model, MsGraphHtmlView.ReadPolicy))];

    /// <inheritdoc />
    public void RegisterResourceRenderers(ResourceRendererRegistry registry)
    {
        registry.Register(new MsGraphResourceRenderer("msgraph_resource"));
        registry.Register(new MsGraphResourceRenderer("msgraph_update_resource"));
    }
}
