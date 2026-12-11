using System.Text.Json.Serialization;

namespace Oocx.TfPlan2Md.Platforms.Azure.Identity;

/// <summary>
/// JSON serialization context for the embedded identity catalogs (native AOT).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Source-generated serializer code.")]
[JsonSerializable(typeof(IdentityCatalogFile))]
internal partial class IdentityCatalogJsonContext : JsonSerializerContext
{
}
