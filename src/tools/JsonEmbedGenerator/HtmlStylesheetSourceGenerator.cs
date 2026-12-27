using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace JsonEmbedGenerator;

/// <summary>
/// Combines the HTML report's CSS files (<c>AdditionalFiles</c> with <c>EmbedAsCss=true</c>) into one minified
/// stylesheet and generates it as a constant together with its CSP hash.
/// </summary>
/// <remarks>
/// <see cref="StylesheetBundler"/> does the ordering and checks, <see cref="CssMinifier"/> the minification; this class
/// only connects them to Roslyn. Doing this at build time keeps CSS tooling out of the build (R10) and makes the hash a
/// constant, so the CSP needs no hashing at runtime.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2, Source and build).
/// </remarks>
[Generator]
[SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Source generation and Roslyn pipeline orchestration inherently couple compiler and text APIs.")]
public sealed class HtmlStylesheetSourceGenerator : IIncrementalGenerator
{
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
    /// Checks, combines and minifies the CSS files and adds the generated source, or reports why a file cannot be
    /// embedded.
    /// </summary>
    /// <param name="context">The source production context.</param>
    /// <param name="files">All CSS files marked for embedding.</param>
    private static void Generate(SourceProductionContext context, ImmutableArray<CssFile> files)
    {
        var valid = new List<(string Path, string Text)>();
        foreach (var file in files)
        {
            var location = Location.Create(file.Path, default, default);
            var problem = file.Text is null ? (StylesheetBundler.Problem?)null : StylesheetBundler.Check(file.Path, file.Text);
            var descriptor = problem switch
            {
                null => UnreadableDiagnostic,
                StylesheetBundler.Problem.UnknownLayer => UnknownLayerDiagnostic,
                StylesheetBundler.Problem.StyleEndTag => StyleEndTagDiagnostic,
                _ => null,
            };

            if (descriptor is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, location, file.Path));
                continue;
            }

            valid.Add((file.Path, file.Text!));
        }

        var stylesheet = StylesheetBundler.Combine(valid);
        if (StylesheetBundler.ContainsStyleEndTag(stylesheet))
        {
            context.ReportDiagnostic(Diagnostic.Create(StyleEndTagDiagnostic, Location.None, "(combined stylesheet)"));
            return;
        }

        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("namespace Oocx.TfPlan2Md.HtmlGeneration.Assets;");
        source.AppendLine();
        source.AppendLine("internal static class EmbeddedStylesheet");
        source.AppendLine("{");
        source.AppendLine($"    internal const string Css = {ToLiteral(stylesheet)};");
        source.AppendLine($"    internal const string Sha256 = \"{StylesheetBundler.Hash(stylesheet)}\";");
        foreach (var (prefix, slots) in StylesheetBundler.FacetSlots)
        {
            source.AppendLine($"    internal const int {FacetConstantName(prefix)} = {slots.ToString(CultureInfo.InvariantCulture)};");
        }

        source.AppendLine("}");
        context.AddSource("EmbeddedStylesheet.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    /// <summary>
    /// Names the generated constant that holds the number of slots of a facet.
    /// </summary>
    /// <param name="prefix">The facet's id prefix.</param>
    /// <returns>The constant name.</returns>
    private static string FacetConstantName(string prefix) => prefix switch
    {
        "fm" => "ModuleSlots",
        "fp" => "ProviderSlots",
        "ft" => "TypeSlots",
        _ => "Slots_" + prefix,
    };

    /// <summary>
    /// Formats text as a C# string literal, escaping everything outside printable ASCII.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The literal, quotes included.</returns>
    internal static string ToLiteral(string text)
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
