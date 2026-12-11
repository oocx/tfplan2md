using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// One identifier that resolution considered but could not name, with every place it appears.
/// </summary>
/// <param name="Id">The identifier in lower case.</param>
/// <param name="Paths">The occurrences as <c>&lt;resource address&gt;: &lt;attribute path&gt;</c>, sorted and unique.</param>
internal sealed record UnresolvedGuidEntry(string Id, IReadOnlyList<string> Paths);

/// <summary>
/// The content of the <c>--unresolved-guids</c> file.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Unresolved GUIDs file).
/// </summary>
/// <param name="Unresolved">The entries, sorted by identifier.</param>
internal sealed record UnresolvedGuidReport(IReadOnlyList<UnresolvedGuidEntry> Unresolved)
{
    /// <summary>
    /// Serializes the report as indented JSON.
    /// </summary>
    /// <returns>The JSON text.</returns>
    internal string Serialize() => JsonSerializer.Serialize(this, SerializerOptions.GetTypeInfo<UnresolvedGuidReport>()) + "\n";

    /// <summary>Gets options that keep quotes in addresses readable (<c>\"</c> instead of <c>\u0022</c>).</summary>
    private static JsonSerializerOptions SerializerOptions { get; } = new(UnresolvedGuidsJsonContext.Default.Options)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

/// <summary>
/// Source-generated JSON metadata for <see cref="UnresolvedGuidReport"/> (AOT-safe).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Generated serializer code.")]
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(UnresolvedGuidReport))]
internal sealed partial class UnresolvedGuidsJsonContext : JsonSerializerContext;
