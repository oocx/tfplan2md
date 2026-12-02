namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// One element of a name-matched list: the skeleton that groups attribute rows by element.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 3).
/// </summary>
/// <param name="Path">The name-keyed path of the element, for example <c>http_listener["app-http"]</c>.</param>
/// <param name="ListPath">The name-keyed path of the list that holds the element.</param>
/// <param name="ListName">The list path relative to the parent element, or the full list path at the root.</param>
/// <param name="Name">The raw element name.</param>
/// <param name="ParentPath">The keyed path of the enclosing named element, or <c>null</c> at the root.</param>
/// <param name="ExistsBefore">Whether the element exists in the before state.</param>
/// <param name="ExistsAfter">Whether the element exists in the after state.</param>
/// <param name="BeforeSourcePath">The indexed before-side path of the element, or <c>null</c> when absent.</param>
/// <param name="AfterSourcePath">The indexed after-side path of the element, or <c>null</c> when absent.</param>
internal sealed record NamedElementModel(
    string Path,
    string ListPath,
    string ListName,
    string Name,
    string? ParentPath,
    bool ExistsBefore,
    bool ExistsAfter,
    string? BeforeSourcePath,
    string? AfterSourcePath);
