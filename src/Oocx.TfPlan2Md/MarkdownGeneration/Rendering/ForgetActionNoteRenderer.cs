using System;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Renders the shared explanation for resources removed from Terraform state via the <c>forget</c> action.
/// </summary>
internal static class ForgetActionNoteRenderer
{
    /// <summary>
    /// Adds a note explaining that the resource will no longer be managed by Terraform but will not be destroyed.
    /// </summary>
    /// <param name="writer">The report writer.</param>
    /// <param name="change">The resource change model.</param>
    internal static void Render(MarkdownWriter writer, ResourceChangeModel change)
    {
        if (!string.Equals(change.Action, TerraformActions.Forget, StringComparison.Ordinal))
        {
            return;
        }

        writer.Paragraph($"> {ActionIcons.Forget}\u00A0This resource will no longer be managed by Terraform, but will not be destroyed.");
        writer.BlankLine();
    }
}
