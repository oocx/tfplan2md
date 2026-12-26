using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Access;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Writes who has access to what: a tree of the scopes with their role assignments. The reader can select an identity to
/// see each scope that it reaches, and the access that the scope inherits.
/// </summary>
/// <remarks>
/// Selecting works with radio buttons and CSS (Assets/css/components/access-tree.css), which has a fixed number of places.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the role assignments with the shared views of the report (docs/features/171-html-output/).")]
internal sealed class AccessTreeSection
{
    /// <summary>The id of the heading.</summary>
    private const string HeadingId = "access-heading";

    /// <summary>The number of scopes without a role assignment that the tree shows inside another scope.</summary>
    private const int Others = 4;

    /// <summary>The report context.</summary>
    private readonly HtmlReportContext _context;

    /// <summary>The role assignments.</summary>
    private readonly AccessPlan _plan;

    /// <summary>The identities.</summary>
    private readonly AccessIdentities _identities;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessTreeSection"/> class.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="plan">The role assignments.</param>
    private AccessTreeSection(HtmlReportContext context, AccessPlan plan)
    {
        _context = context;
        _plan = plan;
        _identities = new AccessIdentities(context, plan.Grants);
    }

    /// <summary>
    /// Writes the section if the view is on and the plan changes who has access.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="plans">Reads the role assignments.</param>
    internal static void Write(HtmlReportContext context, AccessPlans plans)
    {
        if (context.Insights.Options.AccessTree && plans.Read(context.Model) is { } plan)
        {
            new AccessTreeSection(context, plan).Write();
        }
    }

    /// <summary>Writes the section.</summary>
    private void Write()
    {
        var html = _context.Writer;
        html.Start("section", "access-tree").Attribute("aria-labelledby", HeadingId);
        html.Heading(2, HeadingId, "Who has access to what");
        _identities.WriteList(html);
        html.Start("ul", "tree");
        _plan.Scopes.Roots.ForEach(scope =>
        {
            if (scope.HasGrants || (scope.Children.Count > 0 && PossiblyAbove(scope).Count > 0))
            {
                WriteScope(scope, [], []);
            }
        });
        html.End();
        WriteTable(html);
        WriteRemarks(html);
        html.End();
    }

    /// <summary>
    /// Finds the role assignments that may apply to a scope because the plan does not show what is around it: the
    /// management group of a subscription, or where a new resource is.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <returns>The role assignments of other scopes.</returns>
    private CompactList<AccessGrant> PossiblyAbove(AccessScope scope)
    {
        var widest = scope switch
        {
            { Parent: not (null or { Kind: ScopeKind.Tenant }) } => ScopeKind.Tenant,
            { Kind: ScopeKind.ManagementGroup or ScopeKind.Subscription } => ScopeKind.ManagementGroup,
            { Kind: ScopeKind.Reference or ScopeKind.Unreadable } => ScopeKind.Resource,
            _ => ScopeKind.Tenant,
        };
        return widest == ScopeKind.Tenant ? [] : _plan.Grants.FindAll(grant => grant.IsAfter && grant.Scope.Kind <= widest && grant.Scope.Kind > ScopeKind.Tenant && !grant.Scope.IsIn(scope));
    }

    /// <summary>
    /// Writes a scope with everything inside it.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="inherited">The role assignments of the scopes around it.</param>
    /// <param name="above">The role assignments that may apply too.</param>
    private void WriteScope(AccessScope scope, CompactList<AccessGrant> inherited, CompactList<AccessGrant> above)
    {
        var html = _context.Writer;
        var given = scope.Grants.FindAll(grant => grant.IsAfter);

        // Everything inside a known scope inherits its access. A reference only shows that the scope is that or something inside.
        var isKnown = scope.Kind < ScopeKind.Reference;
        above = [.. above, .. PossiblyAbove(scope)];
        html.Start("li");
        _identities.WritePlaces(html, isKnown ? given : []);
        html.Start("div", "scope");
        _identities.WritePlaces(html, isKnown ? [] : given);
        html.Start("p");
        WriteName(scope);
        var shown = scope.Children.FindAll(child => child.HasGrants);
        if (scope.HasGrants || scope.Parent is null)
        {
            var others = scope.Children.FindAll(child => !child.HasGrants);
            for (var index = 0; index < others.Count && shown.Count < Others; index++)
            {
                shown.Add(others[index]);
            }
        }

        var hidden = scope.Children.Count - shown.Count;
        if (hidden > 0)
        {
            html.Text(" ").Element("small", $"and {HtmlWriterExtensions.Number(hidden)} more inside, without a role assignment of their own");
        }

        html.End();
        scope.Grants.ForEach(WriteGrant);
        _identities.WriteInherited(html, "Inherited: ", inherited, WriteName);
        _identities.WriteInherited(html, "May inherit, the plan does not show it: ", above, WriteName);
        html.End();
        if (shown.Count > 0)
        {
            if (isKnown)
            {
                inherited = [.. inherited, .. given];
            }
            else
            {
                above = [.. above, .. given];
            }

            html.Start("ul");
            shown.ForEach(child => WriteScope(child, inherited, above));
            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes the name of a scope.
    /// </summary>
    /// <param name="scope">The scope.</param>
    private void WriteName(AccessScope scope)
    {
        var html = _context.Writer;
        switch (scope.Kind)
        {
            case ScopeKind.Tenant:
                html.Element("strong", "Whole tenant");
                return;
            case ScopeKind.Reference:
                html.Text("⏳ Known after apply, refers to ");
                _context.WriteResourceAddress(scope.Resource!.Address);
                return;
            case ScopeKind.Unreadable:
                html.Text(scope.Id is null ? $"❔ Scope is {RemarksView.Reasons(scope.Gap)}" : "❔ Scope ");
                if (scope.Id is not null)
                {
                    html.Code(scope.Id);
                }

                return;
            default:
                html.Text(scope.Kind switch
                {
                    ScopeKind.ManagementGroup => "Management group ",
                    ScopeKind.Subscription => "Subscription ",
                    ScopeKind.ResourceGroup => "Resource group ",
                    _ => string.Empty,
                });
                foreach (var part in _context.Values.Format(_plan.Grants[0].Assignment, "scope", scope.Id)?.Parts ?? [])
                {
                    if (part.Kind == Reporting.Values.DisplayPartKind.Code)
                    {
                        html.Code(part.Text);
                        return;
                    }

                    html.Text(scope.Kind == ScopeKind.Resource ? part.Text : string.Empty);
                }

                html.Code(scope.Id!);
                return;
        }
    }

    /// <summary>
    /// Writes a role assignment at its scope.
    /// </summary>
    /// <param name="grant">The role assignment.</param>
    private void WriteGrant(AccessGrant grant)
    {
        var html = _context.Writer;
        html.Start("p").Attribute("data-action", grant.Action);
        if (grant.Action != TerraformActions.NoOp)
        {
            _context.WriteCardLink(grant.Assignment, ActionLabels.Label(grant.Action));
            html.Text(" ");
        }

        _identities.WriteValue(grant, grant.Identity);
        html.Text(" ");
        WriteRole(grant);
        html.End();
    }

    /// <summary>
    /// Writes the role with what limits it.
    /// </summary>
    /// <param name="grant">The role assignment.</param>
    private void WriteRole(AccessGrant grant)
    {
        _identities.WriteValue(grant, grant.Role, grant.IsAfter ? null : "del");
        if (grant.IsEligible)
        {
            _context.Writer.Text(" ").Element("small", "eligible, has to be activated");
        }

        if (grant.HasCondition)
        {
            _context.Writer.Text(" ").Element("small", "with a condition");
        }
    }

    /// <summary>
    /// Writes the table with all role assignments.
    /// </summary>
    /// <param name="html">The writer.</param>
    private void WriteTable(HtmlWriter html)
    {
        var table = new DataTableView(html, "Role assignments", false, "Identity", "Role", "Scope", "Change");
        foreach (var grant in _plan.Grants)
        {
            table.Row();
            _identities.WriteValue(grant, grant.Identity);
            table.Cell();
            WriteRole(grant);
            table.Cell();
            if (grant.Scope.Kind is > ScopeKind.Tenant and < ScopeKind.Reference)
            {
                ValueView.WriteValue(html, _context.Values.Format(grant.Assignment, "scope", grant.Scope.Id), grant.Scope.Id, isSensitive: false);
            }
            else
            {
                WriteName(grant.Scope);
            }

            table.Cell().Text(ActionLabels.Label(grant.Action));
        }

        table.End();
    }

    /// <summary>
    /// Writes what the tree leaves out.
    /// </summary>
    /// <param name="html">The writer.</param>
    private void WriteRemarks(HtmlWriter html)
    {
        var remarks = new RemarksView(html);
        remarks.Next().Text("This shows only the role assignments in this plan. Access that was granted elsewhere is missing, and the members of a group are not listed one by one.");
        if (_plan.Grants.Exists(grant => grant.Scope.Kind == ScopeKind.ManagementGroup) && _plan.Scopes.HasOpenSubscription)
        {
            remarks.Next().Text("The plan does not say which management group a subscription belongs to, so they stand side by side.");
        }

        if (_plan.Grants.Exists(grant => grant.Scope.Kind >= ScopeKind.Reference))
        {
            remarks.Next().Text("The plan does not show the ID of some scopes. They can be the same as another scope of the tree, or stand inside or around it.");
        }

        if (_plan.Scopes.HasNewResources)
        {
            remarks.Next().Text("New resources have no ID yet, so the tree does not show those without a role assignment. They inherit the access of the scope in which they are created.");
        }

        var unnamed = _plan.Grants.FindAll(grant => grant.Identity.Key is null).Count;
        if (unnamed > 0)
        {
            remarks.Next().Text($"The plan does not show the identity of {HtmlWriterExtensions.Number(unnamed)} role {(unnamed == 1 ? "assignment" : "assignments")}. The tree shows it, but the list of identities does not, although it can be one of them.");
        }

        remarks.End();
    }
}
