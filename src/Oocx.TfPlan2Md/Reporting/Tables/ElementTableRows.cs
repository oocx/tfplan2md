using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// A column of an element table: a header and the element attributes whose values it shows, in order.
/// </summary>
/// <param name="Header">The column header.</param>
/// <param name="Attributes">The attributes of the element shown in the column.</param>
/// <param name="FormatAs">The attribute name whose formatting the values take, as in the markdown rule tables, or
/// <c>null</c> to format each value by its own attribute.</param>
/// <param name="Labelled">Whether each value is written with its attribute name, as in a column of other attributes.</param>
internal sealed record ElementColumn(string Header, IReadOnlyList<string> Attributes, string? FormatAs = null, bool Labelled = false);

/// <summary>
/// The change of one element (a rule) between the two states.
/// </summary>
internal enum ElementRowChange
{
    /// <summary>The element exists only after the change.</summary>
    Added,

    /// <summary>The element exists on both sides and differs.</summary>
    Changed,

    /// <summary>The element exists only before the change.</summary>
    Removed,

    /// <summary>The element exists on both sides and does not differ.</summary>
    Unchanged,
}

/// <summary>
/// The values of one attribute in a cell, read from the masked state.
/// </summary>
/// <param name="Attribute">The attribute, relative to the element.</param>
/// <param name="Before">The values before the change; empty when there are none.</param>
/// <param name="After">The values after the change; empty when there are none.</param>
/// <param name="Unknown">The model's texts of the values known only after apply, each with its reference.</param>
/// <param name="Rows">The attribute rows the part claims, whose annotations (findings, replacement) the view writes.</param>
internal sealed record ElementCellPart(string Attribute, IReadOnlyList<string> Before, IReadOnlyList<string> After, IReadOnlyList<string> Unknown, IReadOnlyList<AttributeChangeModel> Rows)
{
    /// <summary>Gets the claimed large row of the part, whose value the cell links to instead of showing it; or <c>null</c>.</summary>
    internal AttributeChangeModel? Large { get; init; }

    /// <summary>Gets a value indicating whether the two sides differ.</summary>
    internal bool IsChanged => Unknown.Count > 0 || !Before.SequenceEqual(After, StringComparer.Ordinal);

    /// <summary>
    /// Returns the part with each side that has values replaced by the sensitive placeholder; a masked value is never large.
    /// </summary>
    /// <returns>The masked part.</returns>
    internal ElementCellPart Masked() => this with { Before = Mask(Before), After = Mask(After), Large = null };

    /// <summary>
    /// Masks the values of one side.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>One placeholder, or no value.</returns>
    private static IReadOnlyList<string> Mask(IReadOnlyList<string> values) => values.Count > 0 ? [SensitiveValueTokens.Placeholder] : [];
}

/// <summary>
/// One cell of an element table.
/// </summary>
/// <param name="Column">The column.</param>
/// <param name="Parts">The values of each attribute of the column, in column order.</param>
internal sealed record ElementCell(ElementColumn Column, IReadOnlyList<ElementCellPart> Parts)
{
    /// <summary>Gets a value indicating whether any attribute of the cell changed.</summary>
    internal bool IsChanged => Parts.Any(part => part.IsChanged);
}

/// <summary>
/// One row of an element table: a named element of a list with its cells.
/// </summary>
/// <param name="Element">The named element.</param>
/// <param name="Change">The change of the element.</param>
/// <param name="Cells">The cells, in column order.</param>
/// <param name="NameRows">The name rows the row header claims.</param>
internal sealed record ElementRow(NamedElementModel Element, ElementRowChange Change, IReadOnlyList<ElementCell> Cells, IReadOnlyList<AttributeChangeModel> NameRows);
