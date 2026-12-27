using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Renders what happens to the old object and why Terraform replaces or destroys a resource, as one quote.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Parts 1 and 3).</remarks>
internal static class ChangeNotesRenderer
{
    /// <summary>
    /// Adds the notes of a resource.
    /// </summary>
    /// <param name="writer">The report writer.</param>
    /// <param name="change">The resource.</param>
    internal static void Render(MarkdownWriter writer, ResourceChangeModel change)
    {
        var notes = ChangeNotes.For(change);
        if (notes.Count == 0)
        {
            return;
        }

        var lines = notes.Select(note => $"> {note.Icon}\u00A0{string.Concat(note.Parts.Select(Format))}");
        writer.Paragraph(string.Join("\n>\n", lines));
        writer.BlankLine();
    }

    /// <summary>
    /// Formats a part of a note. The texts are constants, only code parts hold values from the plan.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <returns>The markdown.</returns>
    private static string Format(DisplayPart part)
        => part.Kind == DisplayPartKind.Code ? MarkdownHelpers.FormatCodeLiteral(part.Text) : part.Text;
}
