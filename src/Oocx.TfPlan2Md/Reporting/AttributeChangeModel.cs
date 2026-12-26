using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Represents a single logical attribute change within a resource.
/// A scalar leaf path is one attribute; a collection of primitive values is also one attribute.
/// </summary>
public class AttributeChangeModel
{
    /// <summary>Backing field for <see cref="SourcePath"/> when explicitly set; <c>null</c> defaults to <see cref="Name"/>.</summary>
    private readonly string? _sourcePath;

    /// <summary>Backing field for <see cref="RelativeName"/> when explicitly set; <c>null</c> defaults to <see cref="Name"/>.</summary>
    private readonly string? _relativeName;

    /// <summary>
    /// Gets the name of the attribute that changed.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the value before the change, or null if the attribute is being added.
    /// </summary>
    public string? Before { get; init; }

    /// <summary>
    /// Gets the value after the change, or null if the attribute is being removed.
    /// </summary>
    public string? After { get; init; }

    /// <summary>
    /// Gets a value indicating whether this attribute contains sensitive data.
    /// </summary>
    public bool IsSensitive { get; init; }

    /// <summary>
    /// Returns whether one side of the row is hidden. The model masks each side on its own, so the text of that side is
    /// the placeholder, or the label of a sensitive value known only after apply; the other side stays visible.
    /// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md (the rule).
    /// </summary>
    /// <param name="beforeSide">Whether to look at the side before the change.</param>
    /// <returns><c>true</c> when the side must read <c>(sensitive)</c>.</returns>
    internal bool IsHidden(bool beforeSide)
        => IsSensitive
            && (beforeSide ? Before : After) is { } text
            && (SensitiveValueTokens.IsHidden(text) || text.StartsWith(SensitiveValueTokens.UnknownPrefix, StringComparison.Ordinal));

    /// <summary>
    /// Gets a value indicating whether the attribute value should be rendered as a large value block (collapsible section).
    /// Related feature: docs/features/019-azure-resource-id-formatting/specification.md.
    /// </summary>
    public bool IsLarge { get; init; }

    /// <summary>
    /// Gets a value indicating whether a large attribute also renders a compact row in the attribute table.
    /// Set when the attribute is large only because of long single-line identifiers and at least one of them resolves
    /// to a short display value (for example a mapped Azure DevOps descriptor). The table row shows the display values;
    /// the <c>Large values</c> section keeps the full formatted values (display value and identifier).
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    public bool HasCompactDisplay { get; init; }

    /// <summary>
    /// Gets the structured diff when this row is a compact primitive collection; <c>null</c> for scalar rows.
    /// Related feature: docs/features/148-compact-collection-diffs/specification.md.
    /// </summary>
    public Models.CollectionChangeModel? Collection { get; init; }

    /// <summary>
    /// Gets the indexed path the row came from: the after-side path, or the before-side path for a removed element.
    /// Equals <see cref="Name"/> when no name-matched list is involved. Every lookup by attribute path (value
    /// formatters, icon rules, attribute change filters, large-value classification, code-analysis indicators) uses
    /// this path, never <see cref="Name"/>.
    /// Related feature: docs/features/158-name-matched-object-lists/design.md (section 3), docs/adr-012-name-keyed-attribute-paths.md.
    /// </summary>
    public string SourcePath
    {
        get => _sourcePath ?? Name;
        init => _sourcePath = value;
    }

    /// <summary>
    /// Gets the name-keyed path of the innermost named element that contains this row, or <c>null</c>.
    /// </summary>
    public string? ElementPath { get; init; }

    /// <summary>
    /// Gets <see cref="Name"/> relative to <see cref="ElementPath"/>, or <see cref="Name"/> when the row is not inside
    /// a named element.
    /// </summary>
    public string RelativeName
    {
        get => _relativeName ?? Name;
        init => _relativeName = value;
    }

    /// <summary>
    /// Gets a value indicating whether the row is unchanged and kept only because unchanged values are shown.
    /// </summary>
    public bool IsUnchanged { get; init; }

    /// <summary>
    /// Gets a value indicating whether the attribute existed with <c>null</c> before and holds a known, non-null
    /// scalar after. Only such drift rows can be likely provider read-back. The flattener writes a key only for a
    /// present leaf, so an attribute of an added element, a new map key or a whole block going from <c>null</c> to a
    /// value never sets this flag.
    /// Related feature: docs/features/166-drift-noise-reduction/design.md (section 6).
    /// </summary>
    internal bool IsNullToValue { get; init; }

    /// <summary>
    /// Gets the JSON kinds of the old and the new scalar value. The texts <c>1</c> and <c>true</c> are the same for a
    /// string and for a number or a boolean, so a comparison of two resources needs the kind too.
    /// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
    /// </summary>
    internal (System.Text.Json.JsonValueKind Before, System.Text.Json.JsonValueKind After) Kinds { get; init; }
}
