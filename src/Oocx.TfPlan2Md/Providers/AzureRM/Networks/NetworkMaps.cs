using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// The networks of the plan that is being rendered, shared by the cards and the review notes, so a plan is read once.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
internal sealed class NetworkMaps
{
    /// <summary>The model that was read last.</summary>
    private ReportModel? _model;

    /// <summary>The networks of that model.</summary>
    private IReadOnlyList<VirtualNetwork> _networks = [];

    /// <summary>The addresses of the resources of that model that have a card.</summary>
    private HashSet<string> _cards = [];

    /// <summary>The map that each card shows.</summary>
    private Dictionary<string, VirtualNetwork> _maps = [];

    /// <summary>
    /// Finds the network that a card shows as a map.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <param name="change">The resource of the card.</param>
    /// <returns>The network, or <c>null</c> if the card has no map.</returns>
    internal VirtualNetwork? MapOf(ReportModel model, ResourceChangeModel change)
    {
        Read(model);
        return change.Deposed is null ? _maps.GetValueOrDefault(change.Address) : null;
    }

    /// <summary>
    /// Finds the review notes about networks.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The notes.</returns>
    internal IEnumerable<ReviewNote> Notes(ReportModel model)
    {
        Read(model);
        return NetworkNotes.Find(_networks, _cards);
    }

    /// <summary>
    /// Reads a model unless it is the last one.
    /// </summary>
    /// <param name="model">The model.</param>
    private void Read(ReportModel model)
    {
        if (ReferenceEquals(model, _model))
        {
            return;
        }

        _model = model;
        _networks = NetworkPlan.Read(model);
        _cards = _networks.Count == 0
            ? []
            : model.ModuleChanges.SelectMany(module => module.Changes).SelectMany(ResourceFacetKeys.WithMergedChildren).Where(card => card.Deposed is null).Select(card => card.Address).ToHashSet(StringComparer.Ordinal);
        _maps = new Dictionary<string, VirtualNetwork>(StringComparer.Ordinal);
        foreach (var network in _networks.Where(network => network.HasMap))
        {
            if (NetworkNotes.CardOf(network, _cards) is { } card)
            {
                _maps.TryAdd(card.Address, network);
            }
        }
    }
}
