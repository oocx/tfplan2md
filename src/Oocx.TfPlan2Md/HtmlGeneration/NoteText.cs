using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Builds the text of a review note. A note names only the first items of a list and counts the others, so that it stays
/// one or two lines long.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (review notes).
/// </remarks>
internal sealed class NoteText
{
    /// <summary>The number of items that a note names.</summary>
    private const int Named = 3;

    /// <summary>The parts.</summary>
    private readonly List<DisplayPart> _parts = [];

    /// <summary>The number of items of the list.</summary>
    private int _items;

    /// <summary>Gets the text so far.</summary>
    internal IReadOnlyList<DisplayPart> Parts => _parts;

    /// <summary>
    /// Adds text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>This note.</returns>
    internal NoteText Text(string text)
        => Add(DisplayPart.Plain(text));

    /// <summary>
    /// Adds a name or a value.
    /// </summary>
    /// <param name="text">The name or the value.</param>
    /// <param name="path">The attribute path of a value that the card shows with its name, or <c>null</c>.</param>
    /// <returns>This note.</returns>
    internal NoteText Code(string text, string? path = null)
        => Add(DisplayPart.Code(text) with { ValueOf = path });

    /// <summary>
    /// Adds the address of a network or a resource, which can have a name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>This note.</returns>
    internal NoteText Address(string address) => Add(DisplayPart.ForAddress(address));

    /// <summary>
    /// Starts the next item of a list. After the last item that the note names, it ignores what is added.
    /// </summary>
    /// <returns>This note.</returns>
    internal NoteText Item()
    {
        _items++;
        return _items > 1 ? Text(", ") : this;
    }

    /// <summary>
    /// Ends the list and the note.
    /// </summary>
    /// <param name="text">The text after the list.</param>
    /// <returns>The parts, or <c>null</c> if the list has no item.</returns>
    internal IReadOnlyList<DisplayPart>? End(string text)
    {
        if (_items == 0)
        {
            return null;
        }

        var others = _items - Named;
        _items = 0;
        return Text((others > 0 ? $", and {HtmlWriterExtensions.Number(others)} more" : string.Empty) + text)._parts;
    }

    /// <summary>
    /// Adds a part, unless it belongs to an item that the note only counts.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <returns>This note.</returns>
    private NoteText Add(DisplayPart part)
    {
        if (_items <= Named)
        {
            _parts.Add(part);
        }

        return this;
    }
}
