namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// The kind of inline collection a parent keeps of its child resources.
/// </summary>
internal enum DriftCollectionKind
{
    /// <summary>Named objects matched to children by <c>name</c>, for example NSG security rules.</summary>
    Objects,

    /// <summary>Single member IDs or descriptors matched to the members the children list.</summary>
    Members
}

/// <summary>
/// Provider knowledge needed to classify a parent's collection drift against its managed child resources. Set by the
/// provider modules on their parent-child registrations, so the classifier itself names no provider type.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 3).
/// </summary>
/// <param name="Kind">Whether the collection holds named objects or members.</param>
/// <param name="ChildMemberAttribute">Members only: the child attribute holding the managed member(s), a string or an array of strings.</param>
/// <param name="SharedScopeAttribute">An attribute parent and child must share, for example <c>resource_group_name</c>.</param>
internal sealed record DriftCollectionMatching(
    DriftCollectionKind Kind,
    string? ChildMemberAttribute = null,
    string? SharedScopeAttribute = null);
