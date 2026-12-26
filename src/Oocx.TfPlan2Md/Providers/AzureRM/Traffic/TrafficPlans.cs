using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The security groups of the plan that is being rendered, shared by the cards and the review notes, so a plan is read once.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the traffic model with the cards and notes of the report (docs/features/171-html-output/).")]
internal sealed class TrafficPlans
{
    /// <summary>The model that was read last.</summary>
    private ReportModel? _model;

    /// <summary>The security groups with changed rules.</summary>
    private CompactList<GroupCard> _groups = [];

    /// <summary>
    /// Finds the security group that a card shows as a matrix.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <param name="change">The resource of the card.</param>
    /// <returns>The security group, or <c>null</c> if the card has no matrix.</returns>
    internal SecurityGroup? GroupOf(ReportModel model, ResourceChangeModel change)
        => change.Deposed is null ? Read(model).Find(group => group.Card.Address == change.Address)?.Group : null;

    /// <summary>
    /// Finds the review notes about traffic.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The notes.</returns>
    internal IEnumerable<ReviewNote> Notes(ReportModel model)
    {
        var notes = new List<ReviewNote>();
        Read(model).ForEach(group => notes.AddRange(group.Notes));
        return notes;
    }

    /// <summary>
    /// Finds the resource whose card shows a security group.
    /// </summary>
    /// <param name="group">The security group.</param>
    /// <param name="cards">The addresses of the resources that have a card.</param>
    /// <returns>The group, else its first changed rule with a card, else <c>null</c>.</returns>
    private static ResourceChangeModel? CardOf(SecurityGroup group, HashSet<string> cards)
        => cards.Contains(group.Resource.Address)
            ? group.Resource
            : group.Rules.Find(rule => rule is { IsChanged: true, Resource: { } resource } && cards.Contains(resource.Address))?.Resource;

    /// <summary>
    /// Reads a model unless it is the last one.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The security groups with changed rules.</returns>
    private CompactList<GroupCard> Read(ReportModel model)
    {
        if (!ReferenceEquals(model, _model))
        {
            _model = model;
            _groups = [];
            var groups = SecurityPlan.Read(model);
            var cards = groups.Count == 0 ? [] : ResourceFacetKeys.CardAddresses(model);
            foreach (var group in groups.Cast<SecurityGroup>())
            {
                if (group.Rules.Exists(rule => rule.IsChanged && (rule.After ?? rule.Before) is not { MayApply: true }) && CardOf(group, cards) is { } card)
                {
                    _groups.Add(new GroupCard(group, card));
                }
            }
        }

        return _groups;
    }

    /// <summary>
    /// A security group with its card.
    /// </summary>
    /// <param name="group">The security group.</param>
    /// <param name="card">The resource whose card shows it.</param>
    private sealed class GroupCard(SecurityGroup group, ResourceChangeModel card)
    {
        /// <summary>Gets the security group.</summary>
        internal SecurityGroup Group { get; } = group;

        /// <summary>Gets the resource whose card shows it.</summary>
        internal ResourceChangeModel Card { get; } = card;

        /// <summary>Gets the review notes. Looking for them also finds out if there are too many rules.</summary>
        internal List<ReviewNote> Notes { get; } = TrafficNotes.Find(group, card).ToList();
    }
}
