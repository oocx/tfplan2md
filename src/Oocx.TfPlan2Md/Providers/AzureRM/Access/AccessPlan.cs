using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Access;

/// <summary>
/// Reads the role assignments of a plan, active and eligible ones, also unchanged ones.
/// </summary>
/// <remarks>
/// Nothing is guessed: a value that is known only after apply belongs to a resource of the plan only if the configuration
/// names exactly one, and sensitive values are never compared.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the role assignments with the resources of the plan (docs/features/171-html-output/).")]
internal sealed class AccessPlan
{
    /// <summary>The type of a role assignment that the identity has to activate.</summary>
    private const string EligibleType = "azurerm_pim_eligible_role_assignment";

    /// <summary>The attribute with the role name.</summary>
    private const string RoleName = "role_definition_name";

    /// <summary>The attribute with the role ID.</summary>
    private const string RoleId = "role_definition_id";

    /// <summary>The attribute with the ID of the identity.</summary>
    private const string PrincipalId = "principal_id";

    /// <summary>Finds resources by ID and by reference.</summary>
    private readonly OwnerFinder _finder;

    /// <summary>Finds the names of roles.</summary>
    private readonly IRoleDefinitionResolver _roles;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessPlan"/> class.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <param name="assignments">The role assignments.</param>
    /// <param name="resources">All resources of the plan.</param>
    /// <param name="roles">Finds the names of roles.</param>
    private AccessPlan(ReportModel model, IEnumerable<ResourceChangeModel> assignments, List<ResourceChangeModel> resources, IRoleDefinitionResolver roles)
    {
        _roles = roles;
        _finder = new OwnerFinder([], resources, model.Configuration);
        Scopes = new AccessScopes(_finder);
        foreach (var assignment in assignments)
        {
            Add(assignment);
        }

        Scopes.Complete(resources);
    }

    /// <summary>Gets the scopes.</summary>
    internal AccessScopes Scopes { get; }

    /// <summary>Gets the role assignments; one that moves is there twice.</summary>
    internal CompactList<AccessGrant> Grants { get; } = [];

    /// <summary>
    /// Reads the role assignments of a plan.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <param name="roles">Finds the names of roles.</param>
    /// <returns>The role assignments, or <c>null</c> if the plan changes none or has only one.</returns>
    internal static AccessPlan? Read(ReportModel model, IRoleDefinitionResolver roles)
    {
        var resources = PlanOwner.Managed(model);
        var assignments = resources.FindAll(resource => resource.Type is "azurerm_role_assignment" or EligibleType);
        return assignments.Count >= 2 && assignments.Exists(assignment => assignment.Action != TerraformActions.NoOp) ? new AccessPlan(model, assignments, resources, roles) : null;
    }

    /// <summary>
    /// Adds a role assignment: once if both sides give the same access, otherwise once for each side.
    /// </summary>
    /// <param name="assignment">The role assignment.</param>
    private void Add(ResourceChangeModel assignment)
    {
        var before = Side(assignment, isBefore: true);
        var after = Side(assignment, isBefore: false);
        if (before is not null && after is not null)
        {
            var isUnchanged = assignment.Action == TerraformActions.NoOp;
            if (!isUnchanged && before.Differs(after))
            {
                before.Action = TerraformActions.Delete;
                after.Action = TerraformActions.Create;
            }
            else if (isUnchanged || before.LooksLike(after))
            {
                after.IsBefore = true;
                before = null;
            }
        }

        Keep(before);
        Keep(after);

        void Keep(AccessGrant? grant)
        {
            if (grant is not null)
            {
                Grants.Add(grant);
                grant.Scope.Grants.Add(grant);
            }
        }
    }

    /// <summary>
    /// Reads a role assignment on one side of the change.
    /// </summary>
    /// <param name="assignment">The role assignment.</param>
    /// <param name="isBefore">The side.</param>
    /// <returns>What it gives, or <c>null</c> if it does not exist on that side.</returns>
    private AccessGrant? Side(ResourceChangeModel assignment, bool isBefore)
    {
        if (StateNode.Of(assignment, isBefore) is not { } state)
        {
            return null;
        }

        return new AccessGrant(assignment, Scopes.Of(assignment, state["scope"]), Identity(assignment, state[PrincipalId]), Role(assignment, state))
        {
            IsEligible = assignment.Type == EligibleType,
            HasCondition = !state["condition"].IsEmpty,
            IsBefore = isBefore,
            IsAfter = !isBefore,
            Action = assignment.Action,
        };
    }

    /// <summary>
    /// Reads the identity.
    /// </summary>
    /// <param name="assignment">The role assignment.</param>
    /// <param name="node">The attribute with its ID.</param>
    /// <returns>The identity.</returns>
    private AccessName Identity(ResourceChangeModel assignment, StateNode node)
    {
        if (node.Text is { Length: > 0 } id)
        {
            return new AccessName(PrincipalId, id, _finder.WithId(id)?.Address ?? id.ToUpperInvariant(), StateGap.None);
        }

        var source = Source(assignment, node);
        var name = source?.Address;
        if (source?.Type is { } type and not ("azurerm_user_assigned_identity" or "azuread_group" or "azuread_service_principal" or "azuread_user"))
        {
            // Such a resource can have several identities, so only the attribute says which one it is.
            var attribute = assignment.ConfigurationReferences.GetValueOrDefault(PrincipalId)?.MaxBy(reference => reference.Length);
            name = attribute?.Contains(type + ".", StringComparison.Ordinal) == true ? name + " " + attribute : null;
        }

        return new AccessName(PrincipalId, Shown(node, source), name, node.Gap | (node.Gap == StateGap.None ? StateGap.Unexpected : StateGap.None));
    }

    /// <summary>
    /// Reads the role.
    /// </summary>
    /// <param name="assignment">The role assignment.</param>
    /// <param name="state">Its state on one side.</param>
    /// <returns>The role.</returns>
    private AccessName Role(ResourceChangeModel assignment, StateNode state)
    {
        var (name, id) = (state[RoleName], state[RoleId]);
        if (id.Text is { Length: > 0 } known && name.Gap != StateGap.Sensitive)
        {
            var role = _roles.GetRoleDefinition(known, name.Text is { Length: > 0 } text ? text : null);
            var resolved = role.Name == role.Id && _finder.WithId(known) is { } definition ? PlanOwner.NameIn(definition) : role.Name;
            var key = role.Id.ToUpperInvariant();
            var roleId = Guid.TryParse(key, out _) ? key : null;
            return resolved == role.Id
                ? new AccessName(RoleId, known, key, StateGap.None) { Id = roleId }
                : new AccessName(RoleName, resolved, resolved.ToUpperInvariant(), StateGap.None) { Id = roleId };
        }

        if (name.Text is { Length: > 0 } given && id.Gap != StateGap.Sensitive)
        {
            return new AccessName(RoleName, given, given.ToUpperInvariant(), StateGap.None);
        }

        // Terraform marks the name as known only after apply when the configuration has the ID, and the other way round.
        var node = name.Gap == StateGap.Sensitive ? name : id;
        var source = Source(assignment, node);
        return new AccessName(RoleId, Shown(node, source), source is null ? null : PlanOwner.NameIn(source).ToUpperInvariant(), node.Gap | (node.Gap == StateGap.None ? StateGap.Unexpected : StateGap.None));
    }

    /// <summary>
    /// Finds the resource that will give a value that is known only after apply.
    /// </summary>
    /// <param name="assignment">The role assignment.</param>
    /// <param name="node">The value.</param>
    /// <returns>The resource, or <c>null</c> if the value is something else or the plan does not prove one.</returns>
    private ResourceChangeModel? Source(ResourceChangeModel assignment, StateNode node)
        => node.Gap == StateGap.Unknown && _finder.Sources(assignment, node.Path) is [var source] ? source : null;

    /// <summary>
    /// Returns the text for a value that cannot be read.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="source">The resource that will give it, or <c>null</c>.</param>
    /// <returns>The text.</returns>
    private static string Shown(StateNode node, ResourceChangeModel? source)
        => node.Gap == StateGap.Unknown ? AccessName.Unknown(source?.Address) : node.Shown("(not in the plan)");
}
