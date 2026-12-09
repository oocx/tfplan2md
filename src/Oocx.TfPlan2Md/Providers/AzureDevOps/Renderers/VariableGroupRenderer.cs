using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Renders <c>azuredevops_variable_group</c> resources by composing variable and Key Vault tables onto
/// <see cref="DefaultResourceRenderer"/> so top-level attributes (<c>project_id</c>, <c>allow_access</c>),
/// changed metadata, non-secret large variables, tags, findings, inline annotations, and actions are preserved.
/// Masks secret variable values to prevent sensitive data exposure in reports.
/// Related features: docs/features/039-azdo-variable-group-template/specification.md,
/// docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal sealed class VariableGroupRenderer : AzureDevOpsDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VariableGroupRenderer"/> class.
    /// </summary>
    public VariableGroupRenderer()
        : base("azuredevops_variable_group")
    {
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        // Fall back to default renderer when raw parsing data is unavailable, or when a value outside the variables is
        // masked: the header and key vault table read raw state, only the variables table honours sensitivity marks
        // (docs/issues/167-rendering-fixes/analysis.md, D7).
        if (change.ResourceChange is null || change.HasMaskedValues("variable", "secret_variable"))
        {
            base.Render(writer, change, context);
            return;
        }

        var options = VariableGroupCompositionOptionsBuilder.BuildOptions(change, context);
        new DefaultResourceRenderer(options).Render(writer, change, context);
    }
}
