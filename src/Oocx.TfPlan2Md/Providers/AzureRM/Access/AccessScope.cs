using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Access;

/// <summary>
/// A place in the access tree: a management group, a subscription, a resource group or a resource.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </remarks>
/// <param name="key">What tells the scope apart from others.</param>
/// <param name="id">The Azure ID, or <c>null</c> if the plan does not show it.</param>
/// <param name="kind">What the scope is.</param>
internal sealed class AccessScope(string key, string? id, ScopeKind kind)
{
    /// <summary>The scopes are nested at most this deep, so that a damaged plan cannot exhaust the stack.</summary>
    internal const int MaxDepth = 24;

    /// <summary>Gets what tells the scope apart from others: the ID in upper case, or the address of a resource.</summary>
    internal string Key { get; } = key;

    /// <summary>Gets the Azure ID, or <c>null</c> if the plan does not show it.</summary>
    internal string? Id { get; } = id;

    /// <summary>Gets what the scope is.</summary>
    internal ScopeKind Kind { get; } = kind;

    /// <summary>Gets or sets the resource of the plan for this scope, or the one that an unknown scope refers to.</summary>
    internal ResourceChangeModel? Resource { get; set; }

    /// <summary>Gets why the scope cannot be read, if it is the place for such role assignments.</summary>
    internal StateGap Gap { get; init; }

    /// <summary>Gets the scope that contains this one, or <c>null</c> if there is none or the plan does not show it.</summary>
    internal AccessScope? Parent { get; private set; }

    /// <summary>Gets the scopes directly inside this one.</summary>
    internal CompactList<AccessScope> Children { get; } = [];

    /// <summary>Gets the role assignments at this scope.</summary>
    internal CompactList<AccessGrant> Grants { get; } = [];

    /// <summary>Gets a value indicating whether the scope or one below it has a role assignment.</summary>
    internal bool HasGrants => Grants.Count > 0 || Children.Exists(child => child.HasGrants);

    /// <summary>
    /// Puts the scope into another one, unless that would make a circle.
    /// </summary>
    /// <param name="parent">The other scope.</param>
    internal void MoveInto(AccessScope parent)
    {
        if (Parent is null && !parent.IsIn(this) && parent.Depth() < MaxDepth)
        {
            Parent = parent;
            parent.Children.Insert(this, (left, right) => left.Kind == right.Kind ? string.CompareOrdinal(left.Key, right.Key) : left.Kind - right.Kind);
        }
    }

    /// <summary>
    /// Tells whether this scope is another one or is inside it, so that it inherits the access of the other.
    /// </summary>
    /// <param name="other">The other scope.</param>
    /// <returns><c>true</c> if the plan shows it.</returns>
    internal bool IsIn(AccessScope other)
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            if (ReferenceEquals(scope, other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Counts the scopes around this one.
    /// </summary>
    /// <returns>The number.</returns>
    private int Depth()
    {
        var depth = 0;
        for (var scope = Parent; scope is not null; scope = scope.Parent)
        {
            depth++;
        }

        return depth;
    }
}

/// <summary>
/// What a scope is, from the widest to the narrowest.
/// </summary>
internal enum ScopeKind
{
    /// <summary>The whole tenant.</summary>
    Tenant,

    /// <summary>A management group.</summary>
    ManagementGroup,

    /// <summary>A subscription.</summary>
    Subscription,

    /// <summary>A resource group.</summary>
    ResourceGroup,

    /// <summary>A resource, also one inside another resource.</summary>
    Resource,

    /// <summary>A scope that is known only after apply and refers to a resource of the plan.</summary>
    Reference,

    /// <summary>A scope that cannot be read.</summary>
    Unreadable,
}
