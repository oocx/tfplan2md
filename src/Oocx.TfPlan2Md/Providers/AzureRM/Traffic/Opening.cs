using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The management ports that a plan opens to the same addresses.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6, review notes).
/// </remarks>
/// <param name="isSure">Whether it is certain that the ports were closed before.</param>
/// <param name="internet">The name of the Internet, or <c>null</c> for single addresses.</param>
/// <param name="sources">The addresses.</param>
internal sealed class Opening(bool isSure, string? internet, List<string> sources)
{
    /// <summary>Whether it is certain that the ports were closed before.</summary>
    private readonly bool _isSure = isSure;

    /// <summary>All addresses in one text.</summary>
    private readonly string _addresses = internet ?? string.Join(' ', sources);

    /// <summary>The ports.</summary>
    private readonly List<string> _ports = [];

    /// <summary>The rules that allow the traffic.</summary>
    private readonly CompactList<RuleState> _rules = [];

    /// <summary>
    /// Finds the addresses to which the plan opens a port. The Internet has all other public addresses, so they matter only if
    /// the plan does not certainly open the port to the Internet.
    /// </summary>
    /// <param name="openings">The list to add to. Ports with the same addresses are together.</param>
    /// <param name="port">The port.</param>
    /// <param name="protocol">The protocol.</param>
    /// <param name="sources">The public addresses, in groups that the rules treat alike.</param>
    /// <param name="find">Finds the results of such a group for everything behind the security group to which the port is opened.</param>
    internal static void Find(CompactList<Opening> openings, int port, string protocol, CompactList<CompactList<Slice>> sources, Func<CompactList<Slice>, CompactList<TrafficCell>> find)
    {
        var name = $"{port.ToString(CultureInfo.InvariantCulture)} ({(protocol == "TCP" ? WellKnownPorts.ShortName(port) : protocol)})";
        var changes = new CompactList<CompactList<TrafficCell>>();
        sources.ForEach(source => changes.Add(find(source)));
        if (Add(true, true))
        {
            return;
        }

        Add(true, false);
        if (!Add(false, true))
        {
            Add(false, false);
        }

        bool Add(bool isSure, bool isInternet)
        {
            var names = new List<string>();
            var hasIpv4 = false;
            var rules = new CompactList<RuleState>();
            for (var index = 0; index < sources.Count; index++)
            {
                var opened = changes[index].FindAll(change => IsSure(change) == isSure);
                if (opened.Count > 0 && (sources[index][0].Kind == SliceKind.Internet) == isInternet && (isSure || !changes[index].Exists(IsSure)))
                {
                    sources[index].ForEach(source => AddNew(names, source.Peer.Text));
                    hasIpv4 |= sources[index].Exists(source => source.Family != IpFamily.V6);
                    opened.ForEach(change => AddRule(rules, change.After!.Rule));
                }
            }

            if (names.Count == 0)
            {
                return false;
            }

            var place = hasIpv4 ? "the Internet" : "the Internet (IPv6)";
            var opening = new Opening(isSure, isInternet ? place : null, names);
            if (openings.Find(opening.IsLike) is { } known)
            {
                opening = known;
            }
            else
            {
                openings.Add(opening);
            }

            opening._ports.Add(name);
            rules.ForEach(rule => AddRule(opening._rules, rule));
            return hasIpv4 || !isInternet;
        }
    }

    /// <summary>
    /// Writes the note.
    /// </summary>
    /// <returns>The text.</returns>
    internal IReadOnlyList<DisplayPart> Note()
    {
        var ports = (_ports.Count == 1 ? "port " : "ports ") + string.Join(", ", _ports);
        var note = new NoteText().Text(_isSure ? $"This plan opens {ports} to " : $"After this plan, it is possible to reach {ports} from ");
        if (internet is not null)
        {
            note.Text(internet);
        }
        else
        {
            note.Text("public addresses: ");
            sources.ForEach(source => note.Item().Address(source));
            note.End(string.Empty);
        }

        note.Text(_isSure ? ". Allowed by " : ". Whether that was so before is not certain. Allowed by ");
        _rules.ForEach(rule => AddRule(note, rule));
        return note.End(".")!;
    }

    /// <summary>
    /// Tells whether a result was certainly another one before the change.
    /// </summary>
    /// <param name="change">The results.</param>
    /// <returns><c>true</c> if it was.</returns>
    private static bool IsSure(TrafficCell change) => change.Before is not { Allowed: null };

    /// <summary>
    /// Tells whether another one is about the same addresses, and as certain.
    /// </summary>
    /// <param name="other">The other one.</param>
    /// <returns><c>true</c> if it is.</returns>
    private bool IsLike(Opening other) => _isSure == other._isSure && _addresses == other._addresses;

    /// <summary>
    /// Adds a rule once.
    /// </summary>
    /// <param name="rules">The list.</param>
    /// <param name="rule">The rule.</param>
    private static void AddRule(CompactList<RuleState> rules, RuleState rule)
    {
        if (!rules.Contains(rule))
        {
            rules.Add(rule);
        }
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
    /// Names a rule.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="rule">The rule.</param>
    internal static void AddRule(NoteText note, RuleState rule) => note.Item().Text($"rule {rule.Number} ").Code(rule.Name);
}
