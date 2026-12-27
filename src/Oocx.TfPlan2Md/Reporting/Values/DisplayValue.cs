namespace Oocx.TfPlan2Md.Reporting.Values;

/// <summary>
/// An attribute value or a summary line as the report shows it: icons, readable Azure resource IDs and resolved names,
/// without markup. Each format writes the parts in its own way.
/// </summary>
/// <param name="Parts">The parts in reading order.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </remarks>
internal sealed record DisplayValue(IReadOnlyList<DisplayPart> Parts)
{
    /// <summary>
    /// Gets the legend rows of the names in the parts, each once, in order.
    /// </summary>
    internal IReadOnlyList<DisplayIdentity> Identities
    {
        get
        {
            var rows = new List<DisplayIdentity>();
            foreach (var row in Parts.SelectMany(part => part.Identity?.Rows ?? []))
            {
                if (!rows.Exists(known => DisplayIdentity.SameRow(known, row)))
                {
                    rows.Add(row);
                }
            }

            return rows;
        }
    }

    /// <summary>Gets a value indicating whether no part shows any text.</summary>
    internal bool IsBlank => Parts.All(part => string.IsNullOrWhiteSpace(part.Text));

    /// <summary>
    /// Creates a value that is one code part.
    /// </summary>
    /// <param name="text">The text, without markup.</param>
    /// <returns>The value.</returns>
    internal static DisplayValue Code(string text) => new([DisplayPart.Code(text)]);

    /// <summary>
    /// Joins values with a text between them, leaving out the missing ones.
    /// </summary>
    /// <param name="text">The text between two values.</param>
    /// <param name="values">The values; <c>null</c> for a missing one.</param>
    /// <returns>The joined value, or <c>null</c> when every value is missing.</returns>
    internal static DisplayValue? Join(string text, params IEnumerable<DisplayValue?> values)
    {
        var parts = new List<DisplayPart>();
        foreach (var value in values.OfType<DisplayValue>().Where(value => value.Parts.Count > 0))
        {
            if (parts.Count > 0)
            {
                parts.Add(DisplayPart.Plain(text));
            }

            parts.AddRange(value.Parts);
        }

        return parts.Count == 0 ? null : new DisplayValue(parts);
    }

    /// <summary>
    /// Puts texts around the value.
    /// </summary>
    /// <param name="before">The text before the value.</param>
    /// <param name="after">The text after the value, or <c>null</c>.</param>
    /// <returns>The value with the texts.</returns>
    internal DisplayValue Surround(string before, string? after = null)
        => new([DisplayPart.Plain(before), .. Parts, .. after is null ? Array.Empty<DisplayPart>() : [DisplayPart.Plain(after)]]);

    /// <summary>
    /// Adds the candidates of an ambiguous identifier to the last part, so that the legend lists them.
    /// </summary>
    /// <param name="identity">The reference, or <c>null</c> to change nothing.</param>
    /// <returns>The value.</returns>
    internal DisplayValue WithIdentity(DisplayIdentityReference? identity)
        => identity is null || Parts.Count == 0 ? this : new([.. Parts.Take(Parts.Count - 1), Parts[^1] with { Identity = identity }]);

    /// <summary>
    /// Returns the value as a reader sees it: a name that several identifiers of the scope share shows its identifier,
    /// neighbouring texts are joined, and separators stand only between other parts.
    /// </summary>
    /// <param name="colliding">The names that more than one identifier of the scope resolves to.</param>
    /// <returns>The value, or <c>null</c> when nothing is left to show.</returns>
    internal DisplayValue? Resolve(IReadOnlySet<string> colliding)
    {
        ArgumentNullException.ThrowIfNull(colliding);
        var shown = new List<DisplayPart>(Parts.Count);
        foreach (var fact in Facts())
        {
            var parts = new List<DisplayPart>(fact.Count);
            fact.ForEach(part => Add(parts, part.Resolve(colliding)));
            Trim(parts);
            if (parts.Count == 0)
            {
                continue;
            }

            if (shown.Count > 0)
            {
                Add(shown, DisplayPart.Plain(DisplayPart.SeparatorText));
            }

            parts.ForEach(part => Add(shown, part));
        }

        return shown.Count == 0 ? null : new DisplayValue(shown);
    }

    /// <summary>
    /// Splits the parts at the separators.
    /// </summary>
    /// <returns>The parts of each fact.</returns>
    private List<List<DisplayPart>> Facts()
    {
        var facts = new List<List<DisplayPart>> { new() };
        foreach (var part in Parts)
        {
            if (part.Kind == DisplayPartKind.Separator)
            {
                facts.Add([]);
            }
            else
            {
                facts[^1].Add(part);
            }
        }

        return facts;
    }

    /// <summary>
    /// Adds a part, joining it with a text before it. An empty part is left out.
    /// </summary>
    /// <param name="parts">The parts so far.</param>
    /// <param name="part">The part to add.</param>
    private static void Add(List<DisplayPart> parts, DisplayPart part)
    {
        if (part.Text.Length == 0)
        {
            return;
        }

        if (part.Kind == DisplayPartKind.Text && parts is [.., { Kind: DisplayPartKind.Text } last] && (part.Identity is null || last.Identity is null))
        {
            parts[^1] = last with { Text = last.Text + part.Text, Identity = last.Identity ?? part.Identity };
            return;
        }

        parts.Add(part);
    }

    /// <summary>
    /// Removes white space from texts at both ends.
    /// </summary>
    /// <param name="parts">The parts, without neighbouring texts.</param>
    private static void Trim(List<DisplayPart> parts)
    {
        if (parts is [{ Kind: DisplayPartKind.Text } first, ..])
        {
            Replace(parts, 0, first with { Text = first.Text.TrimStart() });
        }

        if (parts is [.., { Kind: DisplayPartKind.Text } last])
        {
            Replace(parts, parts.Count - 1, last with { Text = last.Text.TrimEnd() });
        }
    }

    /// <summary>
    /// Replaces a part, or removes it when the new one is empty.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <param name="index">The index of the part.</param>
    /// <param name="part">The new part.</param>
    private static void Replace(List<DisplayPart> parts, int index, DisplayPart part)
    {
        if (part.Text.Length == 0)
        {
            parts.RemoveAt(index);
        }
        else
        {
            parts[index] = part;
        }
    }
}
