using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Access;

/// <summary>
/// The tree of the scopes of a plan. An ID says which subscription, resource group and resource contain a scope. Only
/// resources of the plan can say which management group contains a subscription.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </remarks>
/// <param name="finder">Finds resources by reference.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the scopes with the resources of the plan (docs/features/171-html-output/).")]
internal sealed class AccessScopes(OwnerFinder finder)
{
    /// <summary>The start of the ID of a subscription.</summary>
    private const string Subscriptions = "/subscriptions/";

    /// <summary>The start of the ID of a management group.</summary>
    private const string ManagementGroups = "/providers/Microsoft.Management/managementGroups/";

    /// <summary>The type of a resource group.</summary>
    private const string ResourceGroupType = "azurerm_resource_group";

    /// <summary>The scopes by key.</summary>
    private readonly Dictionary<string, object> _byKey = new(StringComparer.Ordinal);

    /// <summary>All scopes.</summary>
    private readonly CompactList<AccessScope> _all = [];

    /// <summary>Gets the scopes that are in no other one, from the widest kind to the narrowest.</summary>
    internal CompactList<AccessScope> Roots { get; } = [];

    /// <summary>Gets a value indicating whether the plan creates resources whose place in the tree is not known.</summary>
    internal bool HasNewResources { get; private set; }

    /// <summary>Gets a value indicating whether the plan does not show the management group of a subscription.</summary>
    internal bool HasOpenSubscription => _all.Exists(scope => scope is { Kind: ScopeKind.Subscription, Parent: null or { Kind: ScopeKind.Tenant } });

    /// <summary>
    /// Finds the scope of a role assignment.
    /// </summary>
    /// <param name="assignment">The role assignment.</param>
    /// <param name="node">The attribute with the scope.</param>
    /// <returns>The scope.</returns>
    internal AccessScope Of(ResourceChangeModel assignment, StateNode node)
    {
        if (node.Text is { Length: > 0 } id)
        {
            return ById(id);
        }

        if (node.Gap == StateGap.Unknown && finder.Sources(assignment, node.Path) is [var source])
        {
            // Only an ID says that the scope is the resource or inside it. Another attribute can have the ID of anything.
            var isInside = assignment.ConfigurationReferences.GetValueOrDefault(node.Path)?.Any(reference => reference.EndsWith(".id", StringComparison.Ordinal)
                && reference.Contains(source.Type + ".", StringComparison.Ordinal)) == true;
            return Referenced(source, isInside);
        }

        var gap = node.Gap == StateGap.None ? StateGap.Unexpected : node.Gap;
        return Get(gap.ToString(), key => new AccessScope(key, null, ScopeKind.Unreadable) { Gap = gap });
    }

    /// <summary>
    /// Adds the resources of the plan that inherit access, connects the management groups, and finds the roots.
    /// </summary>
    /// <param name="all">All resources of the plan.</param>
    internal void Complete(List<ResourceChangeModel> all)
    {
        foreach (var resource in all)
        {
            if (StateNode.Of(resource, before: false) is not { } state)
            {
                continue;
            }

            var id = state["id"];
            if (id.Text is { } known && known.StartsWith(Subscriptions, StringComparison.OrdinalIgnoreCase) && !IsAccess(resource) && ReferenceEquals(finder.WithId(known), resource))
            {
                ById(known);
            }

            HasNewResources = HasNewResources || (id.Gap == StateGap.Unknown && resource.Type.StartsWith("azurerm_", StringComparison.Ordinal) && !IsAccess(resource) && !_byKey.ContainsKey(resource.Address));
            if (resource.Type.StartsWith("azurerm_management_group", StringComparison.Ordinal))
            {
                Connect(resource.Type, state);
            }
        }

        FindRoots();
    }

    /// <summary>
    /// Finds the scopes that are not inside another one. Everything is inside the tenant.
    /// </summary>
    private void FindRoots()
    {
        var tenant = _all.Find(scope => scope.Kind == ScopeKind.Tenant);
        _all.ForEach(scope =>
        {
            if (tenant is not null && (scope.Kind < ScopeKind.Reference || scope.HasGrants))
            {
                scope.MoveInto(tenant);
            }

            scope.Resource ??= scope.Id is null ? null : finder.WithId(scope.Id);
            if (scope.Parent is null)
            {
                Roots.Insert(scope, (left, right) => left.Kind == right.Kind ? string.CompareOrdinal(left.Key, right.Key) : left.Kind - right.Kind);
            }
        });
    }

    /// <summary>
    /// Tells whether a resource is about access itself, so that nobody needs access to it.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <returns><c>true</c> for role assignments, role definitions and connections of management groups.</returns>
    private static bool IsAccess(ResourceChangeModel resource)
        => resource.Type.Contains("_role_", StringComparison.Ordinal) || resource.Type.EndsWith("_association", StringComparison.Ordinal);

    /// <summary>
    /// Connects a management group with the one above it and with its subscriptions.
    /// </summary>
    /// <param name="type">The type of the resource that says it.</param>
    /// <param name="state">The state after the change.</param>
    private void Connect(string type, StateNode state)
    {
        var isAssociation = type == "azurerm_management_group_subscription_association";
        if (state[isAssociation ? "management_group_id" : "id"].Text is not { } id || !id.StartsWith(ManagementGroups, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var group = ById(id);
        foreach (var subscription in state[isAssociation ? "subscription_id" : "subscription_ids"].Filled())
        {
            if (subscription.Text is { } child)
            {
                ById(child.Contains('/', StringComparison.Ordinal) ? child : Subscriptions + child).MoveInto(group);
            }
        }

        if (!isAssociation && state["parent_management_group_id"].Text is { } parent && parent.StartsWith(ManagementGroups, StringComparison.OrdinalIgnoreCase))
        {
            group.MoveInto(ById(parent));
        }
    }

    /// <summary>
    /// Finds the scope for a resource whose ID is known only after apply. The scope may also be something inside that
    /// resource, because the plan does not show the whole expression.
    /// </summary>
    /// <param name="source">The resource.</param>
    /// <param name="isInside">Whether the scope is certainly the resource or something inside it.</param>
    /// <returns>The scope.</returns>
    private AccessScope Referenced(ResourceChangeModel source, bool isInside)
        => Get(isInside ? source.Address : source.Address + "?", key =>
        {
            var scope = new AccessScope(key, null, ScopeKind.Reference) { Resource = source };
            if (isInside && source.Type != ResourceGroupType && finder.Reference(source, "resource_group_name") is { Type: ResourceGroupType } group)
            {
                scope.MoveInto(StateNode.Of(group, before: false)?["id"].Text is { } id ? ById(id) : Referenced(group, isInside: true));
            }

            return scope;
        });

    /// <summary>
    /// Finds the scope with an ID, and creates the ones that contain it.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <returns>The scope.</returns>
    private AccessScope ById(string id)
    {
        var path = id.TrimEnd('/');
        return Get(path.Length == 0 ? "/" : path.ToUpperInvariant(), key =>
        {
            var parts = key.Split('/');
            var length = 1;
            var last = 0;
            while (length < parts.Length && length < AccessScope.MaxDepth * 2)
            {
                last = length;
                length += parts[length] == "PROVIDERS" ? 4 : 2;
            }

            var scope = new AccessScope(key, path.Length == 0 ? "/" : path, Kind(parts, length));
            if (scope.Kind == ScopeKind.Unreadable)
            {
                return scope;
            }

            if (last > 1)
            {
                scope.MoveInto(ById(string.Join('/', path.Split('/')[..last])));
            }

            return scope;
        });
    }

    /// <summary>
    /// Tells what an ID is about.
    /// </summary>
    /// <param name="parts">The parts of the ID in upper case.</param>
    /// <param name="length">The number of parts that a complete ID would have.</param>
    /// <returns>The kind; <see cref="ScopeKind.Unreadable"/> for an ID that is not understood.</returns>
    private static ScopeKind Kind(string[] parts, int length) => parts switch
    {
        [""] or ["", ""] => ScopeKind.Tenant,
        _ when parts[0].Length > 0 || length != parts.Length || Array.IndexOf(parts, string.Empty, 1) >= 0 || Array.Exists(parts, part => part.Contains('|', StringComparison.Ordinal)) => ScopeKind.Unreadable,
        ["", "PROVIDERS", "MICROSOFT.MANAGEMENT", "MANAGEMENTGROUPS", _] => ScopeKind.ManagementGroup,
        ["", "SUBSCRIPTIONS", _] => ScopeKind.Subscription,
        ["", "SUBSCRIPTIONS", _, "RESOURCEGROUPS", _] => ScopeKind.ResourceGroup,
        ["", "SUBSCRIPTIONS", ..] => ScopeKind.Resource,
        _ => ScopeKind.Unreadable,
    };

    /// <summary>
    /// Finds a scope or creates it.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="create">Creates it.</param>
    /// <returns>The scope.</returns>
    private AccessScope Get(string key, Func<string, AccessScope> create)
    {
        if (_byKey.TryGetValue(key, out var known))
        {
            return (AccessScope)known;
        }

        var scope = create(key);
        _byKey[key] = scope;
        _all.Add(scope);
        return scope;
    }
}
