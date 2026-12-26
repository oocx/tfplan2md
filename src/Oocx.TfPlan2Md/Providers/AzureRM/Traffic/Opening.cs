using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The management ports that a plan opens to some addresses.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, review notes).
/// </remarks>
internal sealed class Opening
{
    /// <summary>The ports.</summary>
    private readonly List<string> _ports = [];

    /// <summary>The rules that allow the traffic.</summary>
    private readonly CompactList<RuleState> _rules = [];

    /// <summary>Whether it is not certain that all ports were closed before.</summary>
    private bool _isUnsure;

    /// <summary>Gets the addresses.</summary>
    internal List<string> Sources { get; } = [];

    /// <summary>
    /// Adds a port.
    /// </summary>
    /// <param name="port">The port.</param>
    /// <param name="sources">The addresses.</param>
    /// <param name="change">The results.</param>
    internal void Add(int port, CompactList<Slice> sources, TrafficCell change)
    {
        _isUnsure = _isUnsure || change.Before is { Allowed: null };
        AddNew(_ports, $"{port.ToString(CultureInfo.InvariantCulture)} ({WellKnownPorts.ShortName(port)})");
        if (!_rules.Contains(change.After!.Rule))
        {
            _rules.Add(change.After.Rule);
        }

        sources.ForEach(source => AddNew(Sources, source.Peer.Text));
    }

    /// <summary>
    /// Writes the note.
    /// </summary>
    /// <param name="sources">The addresses, or <c>null</c> for the Internet.</param>
    /// <returns>The text, or <c>null</c> if no port is opened.</returns>
    internal IReadOnlyList<DisplayPart>? Note(List<string>? sources)
    {
        if (_ports.Count == 0)
        {
            return null;
        }

        var ports = (_ports.Count == 1 ? "port " : "ports ") + string.Join(", ", _ports);
        var note = new NoteText().Text(_isUnsure ? $"After this plan, it is possible to reach {ports} from " : $"This plan opens {ports} to ");
        if (sources is null)
        {
            note.Text("the Internet");
        }
        else
        {
            note.Text("public addresses: ");
            sources.ForEach(source => note.Item().Code(source));
            note.End(string.Empty);
        }

        note.Text(_isUnsure ? ". Whether that was so before is not certain. Allowed by " : ". Allowed by ");
        AddRules(note, _rules);
        return note.End(".");
    }

    /// <summary>
    /// Adds a value once.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="value">The value.</param>
    private static void AddNew(List<string> list, string value)
    {
        if (!list.Contains(value))
        {
            list.Add(value);
        }
    }

    /// <summary>
    /// Names rules.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="rules">The rules.</param>
    internal static void AddRules(NoteText note, CompactList<RuleState> rules)
        => rules.ForEach(rule => note.Item().Text($"rule {rule.Number} ").Code(rule.Name));
}
