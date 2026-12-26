using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the small list below a drawing or a flow that says what it leaves out.
/// </summary>
/// <param name="html">The writer.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 5, 8 and 9).
/// </remarks>
internal sealed class RemarksView(HtmlWriter html)
{
    /// <summary>Whether the list has started.</summary>
    private bool _isOpen;

    /// <summary>
    /// Starts the next remark.
    /// </summary>
    /// <returns>The writer for its text.</returns>
    internal HtmlWriter Next()
    {
        if (_isOpen)
        {
            html.End();
        }
        else
        {
            html.Start("ul", "remarks");
            _isOpen = true;
        }

        return html.Start("li");
    }

    /// <summary>
    /// Writes a remark with the names of resources or settings.
    /// </summary>
    /// <param name="before">The text before the names.</param>
    /// <param name="names">The names; only the first ones are written, and the others are counted.</param>
    /// <param name="after">The text after the names.</param>
    internal void WriteNames(string before, IReadOnlyList<string> names, string after)
    {
        const int named = 5;
        Next().Text(before);
        for (var index = 0; index < Math.Min(names.Count, named); index++)
        {
            html.Text(index == 0 ? string.Empty : ", ").Code(names[index]);
        }

        html.Text((names.Count > named ? $", and {HtmlWriterExtensions.Number(names.Count - named)} more" : string.Empty) + after);
    }

    /// <summary>Ends the list.</summary>
    internal void End()
    {
        if (_isOpen)
        {
            html.End().End();
        }
    }

    /// <summary>
    /// Says why values cannot be read.
    /// </summary>
    /// <param name="gaps">The reasons.</param>
    /// <returns>The words, joined with "or".</returns>
    internal static string Reasons(StateGap gaps)
    {
        var words = (gaps & StateGap.Sensitive) != StateGap.None ? " or sensitive" : string.Empty;
        words += (gaps & StateGap.Unknown) != StateGap.None ? " or known only after apply" : string.Empty;
        words += (gaps & StateGap.Unexpected) != StateGap.None ? " or missing or not understood" : string.Empty;
        return words.Length == 0 ? words : words[" or ".Length..];
    }
}
