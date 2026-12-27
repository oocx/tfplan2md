using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Access;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The identities that the reader can select in the access tree: those with changes first, at most as many as the style
/// sheet has places for.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the role assignments with the shared views of the report (docs/features/171-html-output/).")]
internal sealed class AccessIdentities
{
    /// <summary>The number of places.</summary>
    private const int Places = 12;

    /// <summary>The number of role assignments that a line about inherited access names.</summary>
    private const int Inherited = 4;

    /// <summary>The report context.</summary>
    private readonly HtmlReportContext _context;

    /// <summary>One role assignment for each identity in the list.</summary>
    private readonly CompactList<AccessGrant> _listed = [];

    /// <summary>The number of identities in the plan.</summary>
    private readonly int _count;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessIdentities"/> class.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="grants">All role assignments.</param>
    internal AccessIdentities(HtmlReportContext context, CompactList<AccessGrant> grants)
    {
        _context = context;
        var known = new HashSet<string>(StringComparer.Ordinal);
        Add(grants.FindAll(grant => grant.Action != TerraformActions.NoOp));
        Add(grants);
        _count = known.Count;

        void Add(CompactList<AccessGrant> some) => some.ForEach(grant =>
        {
            if (grant.Identity.Key is { } key && known.Add(key) && _listed.Count < Places)
            {
                _listed.Add(grant);
            }
        });
    }

    /// <summary>
    /// Writes the radio buttons.
    /// </summary>
    /// <param name="html">The writer.</param>
    internal void WriteList(HtmlWriter html)
    {
        var labels = new List<string> { "Everyone" };
        foreach (var grant in _listed)
        {
            var parts = Display(grant, grant.Identity)?.Parts ?? [];
            labels.Add(parts.Count == 0 ? grant.Identity.Value : string.Concat(parts.Select(part => part.Text)));
        }

        // Two identities can have the same name.
        for (var index = 1; index < labels.Count; index++)
        {
            if (labels.IndexOf(labels[index]) != labels.LastIndexOf(labels[index]))
            {
                labels[index] += $" ({_listed[index - 1].Identity.Value})";
            }
        }

        HtmlGeneration.Sections.FormControls.Radios(html, "Show the access of", "access", [.. labels.Select((_, index) => "ax-" + HtmlWriterExtensions.Number(index))], [.. labels]);
        if (_count > _listed.Count)
        {
            html.Element("p", $"The list has {HtmlWriterExtensions.Number(_listed.Count)} of {HtmlWriterExtensions.Number(_count)} identities, those with changes first. The table below has all.");
        }
    }

    /// <summary>
    /// Marks an element with the places of the identities that some role assignments give access.
    /// </summary>
    /// <param name="html">The writer, after the start of the element.</param>
    /// <param name="grants">The role assignments.</param>
    internal void WritePlaces(HtmlWriter html, CompactList<AccessGrant> grants)
    {
        var places = new List<string>();
        for (var index = 0; index < _listed.Count; index++)
        {
            if (grants.Exists(_listed[index].HasSameIdentity))
            {
                places.Add(HtmlWriterExtensions.Number(index + 1));
            }
        }

        if (places.Count > 0)
        {
            html.Attribute("data-r", string.Join(' ', places));
        }
    }

    /// <summary>
    /// Writes a line for each identity with the access that a scope inherits. The reader sees the line of the selected one.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="title">What the line says about the access.</param>
    /// <param name="grants">The role assignments of other scopes.</param>
    /// <param name="writeScope">Writes the name of a scope.</param>
    internal void WriteInherited(HtmlWriter html, string title, CompactList<AccessGrant> grants, Action<AccessScope> writeScope)
    {
        for (var index = 0; index < _listed.Count; index++)
        {
            var own = grants.FindAll(_listed[index].HasSameIdentity);
            if (own.Count == 0)
            {
                continue;
            }

            html.Start("p").Attribute("data-w", HtmlWriterExtensions.Number(index + 1)).Text(title);
            for (var item = 0; item < own.Count && item < Inherited; item++)
            {
                html.Text(item == 0 ? string.Empty : ", ");
                WriteValue(own[item], own[item].Role);
                html.Text(" from ");
                writeScope(own[item].Scope);
            }

            if (own.Count > Inherited)
            {
                html.Text($" and {HtmlWriterExtensions.Number(own.Count - Inherited)} more");
            }

            html.End();
        }
    }

    /// <summary>
    /// Writes an identity or a role with its name.
    /// </summary>
    /// <param name="grant">The role assignment that has it.</param>
    /// <param name="name">The identity or the role.</param>
    /// <param name="edit">The wrapping element, or <c>null</c>.</param>
    internal void WriteValue(AccessGrant grant, AccessName name, string? edit = null)
        => ValueView.WriteValue(_context.Writer, Display(grant, name), name.IsSensitive ? SensitiveValueTokens.Placeholder : name.Value, name.IsSensitive, edit);

    /// <summary>
    /// Finds the readable name of an identity or a role.
    /// </summary>
    /// <param name="grant">The role assignment that has it.</param>
    /// <param name="name">The identity or the role.</param>
    /// <returns>The name, or <c>null</c> if there is only the value.</returns>
    private Reporting.Values.DisplayValue? Display(AccessGrant grant, AccessName name)
        => name.IsSensitive ? null : _context.Values.Format(grant.Assignment, name.Attribute, name.Value);
}
