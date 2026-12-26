using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.States;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// Finds changes that make a Conditional Access policy weaker: new exclusions, a policy that is no longer enforced, and
/// grant controls that are removed.
/// </summary>
/// <remarks>
/// An exclusion overrides an inclusion. Source, checked on 2026-12-26:
/// https://learn.microsoft.com/entra/identity/conditional-access/concept-conditional-access-users-groups.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8, review notes).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the policy with the notes of the report (docs/features/171-html-output/).")]
internal static class PolicyNotes
{
    /// <summary>
    /// Finds the notes of a plan.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <param name="read">Reads a policy; <c>null</c> for another resource.</param>
    /// <returns>The notes.</returns>
    internal static IEnumerable<ReviewNote> Find(ReportModel model, Func<ResourceChangeModel, PolicyFlow?> read)
    {
        UnknownSources? sources = null;
        foreach (var card in model.ModuleChanges.SelectMany(module => module.Changes).SelectMany(ResourceFacetKeys.WithMergedChildren))
        {
            if (card.Deposed is not null || read(card) is not { Before: not null, After: not null } flow)
            {
                continue;
            }

            sources ??= new UnknownSources(model.PlanResources, model.Configuration);
            if (Excluded(flow, sources) is { } excluded)
            {
                yield return new ReviewNote(card, excluded);
            }

            if (SwitchedOff(flow) is { } off)
            {
                yield return new ReviewNote(card, [DisplayPart.Plain(off)]);
            }

            if (Removed(flow) is { } removed)
            {
                yield return new ReviewNote(card, removed);
            }
        }
    }

    /// <summary>
    /// Notes the people who are newly excluded.
    /// </summary>
    /// <param name="flow">The policy.</param>
    /// <param name="sources">Names the resources behind values known only after apply.</param>
    /// <returns>The note, or <c>null</c>.</returns>
    private static IReadOnlyList<DisplayPart>? Excluded(PolicyFlow flow, UnknownSources sources)
    {
        var note = new NoteText().Text("Newly excluded: ");
        foreach (var items in flow.Conditions(PolicyStep.Who, isExclusion: true, onlyPeople: true))
        {
            Add(note, flow.WithSources(items, sources).Added());
        }

        return note.End(". This policy does not apply to them, even if it also includes them.");
    }

    /// <summary>
    /// Notes that a policy is no longer enforced.
    /// </summary>
    /// <param name="flow">The policy.</param>
    /// <returns>The note, or <c>null</c>.</returns>
    private static string? SwitchedOff(PolicyFlow flow)
        => (PolicyFlow.StateOf(flow.Before), PolicyFlow.StateOf(flow.After)) switch
        {
            (PolicyState.On, PolicyState.Off) => "This policy was on and is switched off. It no longer has an effect.",
            (PolicyState.On, PolicyState.ReportOnly) => "This policy was on and is switched to report-only. It no longer blocks anything.",
            _ => null,
        };

    /// <summary>
    /// Notes the grant controls that are removed.
    /// </summary>
    /// <param name="flow">The policy.</param>
    /// <returns>The note, or <c>null</c>.</returns>
    private static IReadOnlyList<DisplayPart>? Removed(PolicyFlow flow)
    {
        var removed = flow.Controls.Removed();
        var note = new NoteText().Text(removed.Count == 1 ? "Grant control removed: " : "Grant controls removed: ");
        Add(note, removed);

        // Without one of several alternatives, a policy can also be stricter than before.
        var wasAlternative = flow.Before!.Controls.Count > 1 && flow.Before.Operator.Text == "OR";
        return note.End(wasAlternative ? ". Before, one of several controls was enough." : ".");
    }

    /// <summary>
    /// Adds values to the list of a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="items">The values.</param>
    private static void Add(NoteText note, List<PolicyItem> items)
    {
        foreach (var item in items)
        {
            note.Item().Text(item.Label.Length > 0 ? item.Label + " " : string.Empty);
            _ = item switch
            {
                { Words: { } words } => note.Text(words),
                { Source: { } source } => note.Code(source),
                { Gap: StateGap.Unknown } => note.Text("a value known only after apply"),
                _ => note.Code(item.Value, item.Path),
            };
        }
    }
}
