using System.Text;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Builds markdown content using a fluent, stream-oriented API.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal sealed partial class MarkdownWriter
{
    /// <summary>
    /// Accumulates emitted markdown lines.
    /// </summary>
    private readonly StringBuilder _builder = new();

    /// <summary>
    /// Module-relative address of the resource being rendered, or <c>null</c> outside a resource.
    /// Kept on the writer so deeply nested section renderers need no extra parameter to scope their headings.
    /// </summary>
    private string? _resourceAddress;

    /// <summary>
    /// Scopes <see cref="ResourceHeading"/> to one resource until the returned scope is disposed.
    /// </summary>
    /// <param name="moduleRelativeAddress">The resource address without its module prefix, unique within its module.</param>
    /// <param name="card">The resources whose names the card shows anyway, or <c>null</c>.</param>
    /// <returns>A scope that restores the previous resource on dispose.</returns>
    public IDisposable BeginResource(string moduleRelativeAddress, IReadOnlySet<string>? card = null)
    {
        InsertNetworkNames(null);
        var scope = new ResourceScope(this, _resourceAddress, _builder.Length, card);
        _resourceAddress = moduleRelativeAddress;
        return scope;
    }

    /// <summary>
    /// Appends a heading inside a resource, followed by the resource's module-relative address.
    /// </summary>
    /// <remarks>
    /// Resources are <c>&lt;details&gt;</c> blocks, not headings, so every resource heading is a sibling of the
    /// same-level headings of all other resources in the module. The address makes it unique there (MD024).
    /// Outside a <see cref="BeginResource"/> scope, only the label is written.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/706.
    /// </remarks>
    /// <param name="label">Heading label, already escaped.</param>
    /// <param name="level">Heading level from 1 to 6.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter ResourceHeading(string label, int level)
        => Heading(
            _resourceAddress is null ? label : $"{label} — {MarkdownHelpers.FormatCodeTable(_resourceAddress)}",
            level);

    /// <summary>
    /// Appends a markdown heading.
    /// </summary>
    /// <param name="text">Heading text.</param>
    /// <param name="level">Heading level from 1 to 6.</param>
    /// <returns>The current writer for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="level"/> is outside 1-6.</exception>
    public MarkdownWriter Heading(string text, int level = 2)
    {
        if (level is < 1 or > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(level), "Heading level must be between 1 and 6.");
        }

        _builder.Append('#', level);
        _builder.Append(' ');
        _builder.Append(text);
        _builder.Append('\n');
        return this;
    }

    /// <summary>
    /// Appends a paragraph line.
    /// </summary>
    /// <param name="text">Paragraph text.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter Paragraph(string text)
    {
        _builder.Append(text);
        _builder.Append('\n');
        return this;
    }

    /// <summary>
    /// Appends an empty line.
    /// </summary>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter BlankLine()
    {
        _builder.Append('\n');
        return this;
    }

    /// <summary>
    /// Appends a markdown table header and separator row.
    /// </summary>
    /// <param name="columns">Header columns.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter TableHeader(params string[] columns)
    {
        return TableHeader((IReadOnlyList<string>)columns);
    }

    /// <summary>
    /// Appends a markdown table header and separator row.
    /// </summary>
    /// <param name="columns">Header columns.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter TableHeader(IReadOnlyList<string> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        TableRow(columns);

        var separators = new string[columns.Count];
        for (var i = 0; i < separators.Length; i++)
        {
            separators[i] = "---";
        }

        TableRow(separators);
        return this;
    }

    /// <summary>
    /// Appends a markdown table header and separator row, padding each separator to
    /// <c>column-header-length + 2</c> dashes to preserve baseline report formatting.
    /// </summary>
    /// <param name="columns">Header columns.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter TableHeaderPadded(IReadOnlyList<string> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        TableRow(columns);

        var separators = new string[columns.Count];
        for (var i = 0; i < separators.Length; i++)
        {
            separators[i] = new string('-', columns[i].Length + 2);
        }

        TableRow(separators);
        return this;
    }

    /// <summary>
    /// Appends a markdown table row.
    /// </summary>
    /// <param name="cells">Row cell values.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter TableRow(IReadOnlyList<string> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);

        _builder.Append("| ");
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i] ?? string.Empty;
            _builder.Append(MarkdownNormalizer.EscapeTableCell(cell));

            if (i < cells.Count - 1)
            {
                _builder.Append(" | ");
            }
        }

        _builder.Append(" |\n");
        return this;
    }

    /// <summary>
    /// Appends an opening details element and summary line.
    /// </summary>
    /// <param name="summary">Details summary text.</param>
    /// <param name="open">Whether to include the open attribute.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter DetailsOpen(string summary, bool open = false)
    {
        _builder.Append(open ? "<details open>" : "<details>");
        _builder.Append("<summary>");
        _builder.Append(summary);
        _builder.Append("</summary>\n");
        return this;
    }

    /// <summary>
    /// Appends a closing details tag.
    /// </summary>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter DetailsClose()
    {
        _builder.Append("</details>\n");
        return this;
    }

    /// <summary>
    /// Appends a fenced code block.
    /// </summary>
    /// <param name="content">Code content.</param>
    /// <param name="language">Optional language identifier.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter Code(string content, string? language = null)
    {
        _builder.Append("```");
        _builder.Append(language ?? string.Empty);
        _builder.Append('\n');
        _builder.Append(content);
        _builder.Append('\n');
        _builder.Append("```\n");
        return this;
    }

    /// <summary>
    /// Formats text as inline code.
    /// </summary>
    /// <param name="content">Inline code content.</param>
    /// <returns>An inline-code formatted string.</returns>
    public static string InlineCode(string content)
    {
        return $"`{content}`";
    }

    /// <summary>
    /// Appends raw text without escaping.
    /// </summary>
    /// <param name="content">Raw content.</param>
    /// <returns>The current writer for chaining.</returns>
    public MarkdownWriter Raw(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return this;
        }

        _builder.Append(content);
        return this;
    }

    /// <summary>
    /// Builds normalized markdown output.
    /// </summary>
    /// <returns>The normalized markdown.</returns>
    public string Build()
    {
        InsertNetworkNames(null);
        var markdown = MarkdownNormalizer.Normalize(_builder.ToString());

        // Identity markers outside a finalized scope are removed as a safety net (feature 147, ADR-014).
        markdown = Identity.IdentityMarkers.Strip(markdown)!;

        // Masked states carry sensitive values as tokens; every token renders as "(sensitive)"
        // (docs/issues/167-rendering-fixes/analysis.md, scope D).
        return SensitiveValueTokens.Resolve(markdown)!;
    }

    /// <summary>
    /// Restores the previous resource address of a <see cref="MarkdownWriter"/> when disposed.
    /// </summary>
    /// <param name="writer">The writer whose scope ends.</param>
    /// <param name="previousAddress">The address to restore.</param>
    /// <param name="start">The position where the resource's output starts.</param>
    /// <param name="card">The resources whose names the card shows anyway, or <c>null</c>.</param>
    private sealed class ResourceScope(MarkdownWriter writer, string? previousAddress, int start, IReadOnlySet<string>? card) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose()
        {
            writer._resourceAddress = previousAddress;
            writer.FinalizeIdentityScope(start);
            writer.InsertNetworkNames(card);
        }
    }
}
