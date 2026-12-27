namespace Oocx.TfPlan2Md.Reporting.Values;

/// <summary>
/// Says how a part of a display value is shown.
/// </summary>
internal enum DisplayPartKind
{
    /// <summary>Plain text, such as <c>in resource group</c>.</summary>
    Text,

    /// <summary>A value shown as code, such as <c>📁 rg-demo</c>.</summary>
    Code,

    /// <summary>The bar between two facts of a summary line.</summary>
    Separator,
}

/// <summary>
/// One part of a display value.
/// </summary>
/// <param name="Kind">How the part is shown.</param>
/// <param name="Text">The plain text of the part, without any markup.</param>
internal sealed record DisplayPart(DisplayPartKind Kind, string Text)
{
    /// <summary>The text of a separator, with the spaces around it.</summary>
    internal const string SeparatorText = " | ";

    /// <summary>Gets the bar between two facts.</summary>
    internal static DisplayPart Separator { get; } = new(DisplayPartKind.Separator, SeparatorText);

    /// <summary>
    /// Gets the address of a network or a resource in the part, or <c>null</c>.
    /// Related feature: docs/features/171-html-output/specification-network-names.md.
    /// </summary>
    internal string? Address { get; init; }

    /// <summary>Gets the name of the address, or <c>null</c>.</summary>
    internal string? AddressName { get; init; }

    /// <summary>
    /// Gets the identifiers the part stands for, or <c>null</c>.
    /// </summary>
    internal DisplayIdentityReference? Identity { get; init; }

    /// <summary>
    /// Gets the number of characters after the resolved name, such as <c> root</c> in <c>Tenant Contoso root</c>. An
    /// identifier added for a same-name collision stands before them.
    /// </summary>
    internal int AfterName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the part shows a resolved name. A name comes from a mapping file or another
    /// resource, so a format must expect any character in it.
    /// </summary>
    internal bool IsName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the markdown report writes the text without escaping it. Its texts of readable
    /// Azure resource IDs and icon labels have always been written that way. HTML encodes every text.
    /// </summary>
    internal bool IsVerbatimInMarkdown { get; init; }

    /// <summary>
    /// Gets the attribute path whose value the text is, so that a view can write it like that value elsewhere: with its
    /// name and popover. <c>null</c> for any other text.
    /// </summary>
    internal string? ValueOf { get; init; }

    /// <summary>
    /// Creates a code part.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The part.</returns>
    internal static DisplayPart Code(string text) => new(DisplayPartKind.Code, text);

    /// <summary>
    /// Creates the part for the address of a network or a resource, which can have a name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The part.</returns>
    internal static DisplayPart ForAddress(string address) => new(DisplayPartKind.Code, address) { Address = address };

    /// <summary>
    /// Creates a plain text part.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The part.</returns>
    internal static DisplayPart Plain(string text) => new(DisplayPartKind.Text, text);

    /// <summary>
    /// Creates a code part that shows a resolved name.
    /// </summary>
    /// <param name="text">The icon and the name.</param>
    /// <param name="identity">The identifier behind the name, or <c>null</c> when the legend does not list it.</param>
    /// <returns>The part.</returns>
    internal static DisplayPart ForName(string text, DisplayIdentityReference? identity)
        => new(DisplayPartKind.Code, text) { Identity = identity, IsName = true };

    /// <summary>
    /// Returns the part with its identifier after the name when the name collides.
    /// </summary>
    /// <param name="colliding">The colliding names.</param>
    /// <returns>The part.</returns>
    internal DisplayPart Resolve(IReadOnlySet<string> colliding)
        => Identity is { Name: { } name, SuffixId: { } id } && colliding.Contains(name)
            ? this with { Text = Text.Insert(Text.Length - AfterName, $" ({id})") }
            : this;
}
