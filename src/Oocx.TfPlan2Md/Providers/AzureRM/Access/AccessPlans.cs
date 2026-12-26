using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Access;

/// <summary>
/// Reads the role assignments of the plan that is being rendered, and finds roles that move to a wider scope and roles
/// that can give access to others.
/// </summary>
/// <remarks>
/// A note needs a certain result, so a value that the plan does not show never leads to one.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7, review notes).
/// </remarks>
/// <param name="roles">Finds the names of roles.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the role assignments with the notes of the report (docs/features/171-html-output/).")]
internal sealed class AccessPlans(IRoleDefinitionResolver roles)
{
    /// <summary>The words for the kinds of scopes, in the order of <see cref="ScopeKind"/>.</summary>
    private static readonly string[] Kinds = ["the whole tenant", "management group", "subscription", "resource group", "resource"];

    /// <summary>The last model.</summary>
    private ReportModel? _model;

    /// <summary>Its role assignments.</summary>
    private AccessPlan? _plan;

    /// <summary>
    /// Reads the role assignments of a model unless it is the last one.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The role assignments, or <c>null</c> if there is nothing to show.</returns>
    internal AccessPlan? Read(ReportModel model)
    {
        if (!ReferenceEquals(model, _model))
        {
            _model = model;
            _plan = AccessPlan.Read(model, roles);
        }

        return _plan;
    }

    /// <summary>
    /// Finds the notes.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The notes.</returns>
    internal IEnumerable<ReviewNote> Notes(ReportModel model)
    {
        if (Read(model) is not { } plan)
        {
            yield break;
        }

        var cards = ResourceFacetKeys.CardAddresses(model);
        foreach (var gained in plan.Grants.FindAll(grant => grant is { Action: TerraformActions.Create, IsBefore: false } && cards.Contains(grant.Assignment.Address) && !plan.Grants.Exists(other => other.Covered(grant))))
        {
            if (IsPrivileged(gained.Role))
            {
                var note = Name(new NoteText(), gained.Identity).Text(gained.IsEligible ? " can activate " : " gets ");
                Place(Name(note, gained.Role).Text(" at "), gained.Scope).Text(". This role can give access to others.");
                yield return new ReviewNote(gained.Assignment, note.Parts);
            }

            // The kinds are in the order of their size. Inside a kind, only an ID shows that a scope contains another one.
            if (plan.Grants.Find(other => other is { Action: TerraformActions.Delete, IsAfter: false } && other.Identity.IsSame(gained.Identity) && other.Role.IsSame(gained.Role)
                && !ReferenceEquals(other.Scope, gained.Scope) && other.Scope.Kind < ScopeKind.Reference
                && (gained.Scope.Kind < other.Scope.Kind || other.Scope.IsIn(gained.Scope))) is { } lost)
            {
                var note = Name(Name(new NoteText(), gained.Identity).Text(" gets "), gained.Role).Text(" at a wider scope: ");
                Place(Place(note, gained.Scope).Text(" instead of "), lost.Scope).Text(".");
                yield return new ReviewNote(gained.Assignment, note.Parts);
            }
        }
    }

    /// <summary>
    /// Tells whether a role can give access to others.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <returns><c>true</c> for Owner, User Access Administrator and Role Based Access Control Administrator.</returns>
    private static bool IsPrivileged(AccessName role)
        => (role.Id ?? role.Key) is { } key && PrivilegedAzureRoles.All.Any(known => string.Equals(known.Name, key, StringComparison.OrdinalIgnoreCase) || string.Equals(known.Id, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Adds the name of an identity or a role to a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="name">The name.</param>
    /// <returns>The same note, with the name.</returns>
    private static NoteText Name(NoteText note, AccessName name) => note.Code(name.Value, name.Attribute);

    /// <summary>
    /// Adds a scope to a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="scope">The scope.</param>
    /// <returns>The same note, with the kind and the name of the scope.</returns>
    private static NoteText Place(NoteText note, AccessScope scope) => scope.Kind switch
    {
        ScopeKind.Tenant => note.Text(Kinds[0]),
        ScopeKind.Reference => note.Text("a scope that refers to ").Code(scope.Resource!.Address),
        ScopeKind.Unreadable => note.Text("a scope that the plan does not show"),
        _ => note.Text(Kinds[(int)scope.Kind] + " ").Code(scope.Id!.Split('/')[^1]),
    };
}
