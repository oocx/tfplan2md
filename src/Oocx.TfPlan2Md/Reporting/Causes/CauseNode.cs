using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// A resource in the drawing of replacement causes, or several instances of one resource when the plan does not say
/// which of them is the cause.
/// </summary>
/// <param name="Instances">The resource, or its instances.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal sealed record CauseNode(IReadOnlyList<ResourceChangeModel> Instances)
{
    /// <summary>Gets the resource, or the first instance.</summary>
    internal ResourceChangeModel Resource => Instances[0];

    /// <summary>Gets a value indicating whether the node stands for several instances.</summary>
    internal bool IsGroup => Instances.Count > 1;

    /// <summary>Gets or sets the resource's own edits that force its replacement.</summary>
    internal IReadOnlyList<CauseEdit> Edits { get; set; } = [];

    /// <summary>Gets or sets the reasons that the plan does not explain, or that lie outside the configuration.</summary>
    internal IReadOnlyList<IReadOnlyList<DisplayPart>> Texts { get; set; } = [];

    /// <summary>Gets or sets the attributes that get a new value because of another resource.</summary>
    internal IReadOnlyList<string> NewValues { get; set; } = [];

    /// <summary>Gets the nodes that are replaced or changed because of this one.</summary>
    internal List<CauseResult> Results { get; } = [];

    /// <summary>Gets or sets a value indicating whether the node is the result of another one.</summary>
    internal bool IsResult { get; set; }

    /// <summary>
    /// Compares nodes by identity, because each one appears once in the drawing.
    /// </summary>
    /// <param name="other">Another node.</param>
    /// <returns><c>true</c> for the same object.</returns>
    public bool Equals(CauseNode? other) => ReferenceEquals(this, other);

    /// <summary>
    /// Returns a hash code that fits the comparison by identity.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
}

/// <summary>
/// A connection from a cause to its result.
/// </summary>
/// <param name="Node">The node that is replaced or changed.</param>
/// <param name="Attributes">Its attributes that get their new value from the cause.</param>
internal sealed record CauseResult(CauseNode Node, List<string> Attributes);

/// <summary>
/// An edit that forces a replacement.
/// </summary>
/// <param name="Attribute">The attribute path as the card shows it.</param>
/// <param name="Row">The row with the old and new value, or <c>null</c> if only the attribute is shown.</param>
internal sealed record CauseEdit(string Attribute, AttributeChangeModel? Row);

/// <summary>
/// A node at its place in the drawing.
/// </summary>
/// <param name="Node">The node.</param>
/// <param name="Attributes">The attributes that get their new value from the node before it; none at the start.</param>
/// <param name="IsLink">Whether the node is drawn elsewhere and this place only links to it.</param>
/// <param name="Branches">What is replaced or changed because of the node.</param>
internal sealed record CauseBranch(CauseNode Node, IReadOnlyList<string> Attributes, bool IsLink, IReadOnlyList<CauseBranch> Branches)
{
    /// <summary>
    /// Returns the branch and all branches below it.
    /// </summary>
    /// <returns>The branches, without the links.</returns>
    internal IEnumerable<CauseBranch> Drawn() => IsLink ? [] : Branches.SelectMany(branch => branch.Drawn()).Prepend(this);

    /// <summary>
    /// Returns the nodes of the branch, also the ones it only links to.
    /// </summary>
    /// <returns>The nodes.</returns>
    internal IEnumerable<CauseNode> Nodes() => Branches.SelectMany(branch => branch.Nodes()).Prepend(Node);

    /// <summary>
    /// Returns how many levels the branch has.
    /// </summary>
    /// <returns>1 for a branch without results.</returns>
    internal int Depth() => 1 + (Branches.Count == 0 ? 0 : Branches.Max(branch => branch.Depth()));
}
