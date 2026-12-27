using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Builds <see cref="DefaultResourceRendererOptions"/> for <see cref="VariableGroupRenderer"/>.
/// </summary>
internal static class VariableGroupCompositionOptionsBuilder
{
    /// <summary>
    /// Creates configured <see cref="DefaultResourceRendererOptions"/> for a variable group change.
    /// </summary>
    /// <param name="change">Variable group resource change model.</param>
    /// <param name="context">Active render context.</param>
    /// <returns>Configured <see cref="DefaultResourceRendererOptions"/> instance.</returns>
    internal static DefaultResourceRendererOptions BuildOptions(ResourceChangeModel change, IRenderContext context)
    {
        var largeValueFormat = ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget);
        // The header and key vault table read the masked state; the variables table masks by is_secret, the
        // secret_variable list and per-element marks itself (docs/issues/167-rendering-fixes/analysis.md, scope D).
        var viewModel = VariableGroupViewModelFactory.Build(
            change.MaskedResourceChange("variable", "secret_variable")!,
            change.ProviderName,
            largeValueFormat,
            context.ValueFormatterRegistry,
            context.ShowSensitive);

        var prepared = VariableGroupExclusionFilter.Prepare(change, viewModel, context.ShowUnchangedValues);

        return new DefaultResourceRendererOptions
        {
            RenderPreTableSection = (w, _, _) => VariableGroupTableWriter.RenderHeaderParagraphs(w, viewModel, prepared.DelegatedHeaders),
            RenderAdditionalSection = (w, model, _) => VariableGroupTableWriter.RenderCustomSections(w, model.Action, viewModel, prepared),
            ExcludePath = (_, _, path) => prepared.ExcludePath(path),
            SuppressNoChangesMessage = (_, _) => prepared.HasCustomContent
        };
    }
}
