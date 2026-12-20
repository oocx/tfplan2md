using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace JsonEmbedGenerator;

/// <summary>
/// Combines the HTML report's CSS files (<c>AdditionalFiles</c> with <c>EmbedAsCss=true</c>) into one minified
/// stylesheet and generates it as a constant together with its CSP hash.
/// </summary>
/// <remarks>
/// The stylesheet starts with the fixed <c>@layer</c> order statement, followed by the files in that layer order:
/// <c>css/&lt;layer&gt;.css</c> for each layer and every file in <c>css/components/</c> (by name) for the components
/// layer. Comments and insignificant whitespace are removed. Doing this at build time keeps CSS tooling out of the
/// build (R10) and makes the hash a constant, so the CSP needs no hashing at runtime.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2, Source and build).
/// </remarks>
[Generator]
[SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Source generation and Roslyn pipeline orchestration inherently couple compiler and text APIs.")]
public sealed class HtmlStylesheetSourceGenerator : IIncrementalGenerator
{
    /// <summary>
    /// The cascade layers in order (architecture §3.5.2). Each has a file of its name, except <c>components</c>, which
    /// is a folder of one file per component.
    /// </summary>
    private static readonly string[] Layers = ["reset", "tokens", "base", "layout", "components", "state", "utilities", "print"];

    /// <summary>
    /// Diagnostic for a CSS file whose place in the layer order cannot be derived from its path.
    /// </summary>
    private static readonly DiagnosticDescriptor UnknownLayerDiagnostic = new(
        id: "HSG001",
        title: "CSS file outside the layer layout",
        messageFormat: "CSS file '{0}' is neither css/<layer>.css for a known layer nor in css/components/",
        category: "HtmlStylesheet",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Diagnostic for a CSS file that could end the <c>&lt;style&gt;</c> element it is embedded in.
    /// </summary>
    private static readonly DiagnosticDescriptor StyleEndTagDiagnostic = new(
        id: "HSG002",
        title: "CSS contains a style end tag",
        messageFormat: "CSS file '{0}' contains '</style', which would end the embedded <style> element",
        category: "HtmlStylesheet",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Diagnostic for a CSS file that cannot be read.
    /// </summary>
    private static readonly DiagnosticDescriptor UnreadableDiagnostic = new(
        id: "HSG003",
        title: "CSS file cannot be read",
        messageFormat: "CSS file '{0}' could not be read",
        category: "HtmlStylesheet",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Initializes the incremental generator pipeline.
    /// </summary>
    /// <param name="context">Incremental generator context.</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var cssFiles = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(static pair => pair.Right.GetOptions(pair.Left).TryGetValue("build_metadata.additionalfiles.embedascss", out var value)
                && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
            .Select(static (pair, cancellationToken) => new CssFile(pair.Left.Path, pair.Left.GetText(cancellationToken)?.ToString()))
            .Collect();

        context.RegisterSourceOutput(cssFiles, static (productionContext, files) => Generate(productionContext, files));
    }

    /// <summary>
    /// Orders, combines and minifies the CSS files and adds the generated source, or reports why it cannot.
    /// </summary>
    /// <param name="context">The source production context.</param>
    /// <param name="files">All CSS files marked for embedding.</param>
    private static void Generate(SourceProductionContext context, ImmutableArray<CssFile> files)
    {
        var ordered = new List<(int Layer, string Name, string Text)>();
        foreach (var file in files)
        {
            var location = Location.Create(file.Path, default, default);
            if (file.Text is null)
            {
                context.ReportDiagnostic(Diagnostic.Create(UnreadableDiagnostic, location, file.Path));
                continue;
            }

            var layer = LayerOf(file.Path);
            if (layer < 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(UnknownLayerDiagnostic, location, file.Path));
                continue;
            }

            if (file.Text.IndexOf("</style", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(StyleEndTagDiagnostic, location, file.Path));
                continue;
            }

            ordered.Add((layer, Path.GetFileName(file.Path), file.Text));
        }

        var css = new StringBuilder("@layer ").Append(string.Join(",", Layers)).Append(';');
        foreach (var file in ordered.OrderBy(static f => f.Layer).ThenBy(static f => f.Name, StringComparer.Ordinal))
        {
            css.Append(CssMinifier.Minify(file.Text));
        }

        var stylesheet = css.ToString();
        string hash;
        using (var sha256 = SHA256.Create())
        {
            hash = Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(stylesheet)));
        }

        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("namespace Oocx.TfPlan2Md.HtmlGeneration.Assets;");
        source.AppendLine();
        source.AppendLine("internal static class EmbeddedStylesheet");
        source.AppendLine("{");
        source.AppendLine($"    internal const string Css = {ToLiteral(stylesheet)};");
        source.AppendLine($"    internal const string Sha256 = \"{hash}\";");
        source.AppendLine("}");
        context.AddSource("EmbeddedStylesheet.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    /// <summary>
    /// Finds the layer of a CSS file from its path.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>The index into <see cref="Layers"/>, or -1 when the path fits no layer.</returns>
    private static int LayerOf(string path)
    {
        var directory = Path.GetFileName(Path.GetDirectoryName(path) ?? string.Empty);
        if (string.Equals(directory, "components", StringComparison.Ordinal))
        {
            return Array.IndexOf(Layers, "components");
        }

        var name = Path.GetFileNameWithoutExtension(path);
        return string.Equals(directory, "css", StringComparison.Ordinal) && !string.Equals(name, "components", StringComparison.Ordinal)
            ? Array.IndexOf(Layers, name)
            : -1;
    }

    /// <summary>
    /// Formats text as a C# string literal, escaping everything outside printable ASCII.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The literal, quotes included.</returns>
    private static string ToLiteral(string text)
    {
        var builder = new StringBuilder("\"");
        foreach (var c in text)
        {
            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                default:
                    if (c < ' ' || c > '~')
                    {
                        builder.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        return builder.Append('"').ToString();
    }

    /// <summary>
    /// One CSS file marked for embedding.
    /// </summary>
    /// <param name="Path">The file path.</param>
    /// <param name="Text">The file content, or <c>null</c> when it cannot be read.</param>
    private sealed record CssFile(string Path, string? Text);
}
