using Oocx.TfPlan2Md.Reporting.SameChanges;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// Connects the findings of single resources to chains.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins findings, nodes and branches (docs/features/171-html-output/).")]
internal sealed class CauseGraph
{
    /// <summary>What the plan says about each resource.</summary>
    private readonly Dictionary<ResourceChangeModel, CauseFinding> _findings = new(ReferenceEqualityComparer.Instance);

    /// <summary>The node of each resource, in the order of first use.</summary>
    private readonly Dictionary<ResourceChangeModel, CauseNode> _single = new(ReferenceEqualityComparer.Instance);

    /// <summary>The nodes that stand for several instances, by the addresses of the instances.</summary>
    private readonly Dictionary<string, CauseNode> _groups = new(StringComparer.Ordinal);

    /// <summary>Every node that is drawn, in plan order.</summary>
    private readonly List<CauseNode> _nodes = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="CauseGraph"/> class.
    /// </summary>
    /// <param name="findings">The findings in plan order.</param>
    internal CauseGraph(IReadOnlyList<(ResourceChangeModel Resource, CauseFinding Finding)> findings)
    {
        foreach (var (resource, finding) in findings)
        {
            _findings[resource] = finding;
        }

        // A resource that is drawn as one of several instances has no node of its own, unless it is a cause by itself.
        var sources = findings.SelectMany(entry => entry.Finding.Causes).Select(cause => cause.Sources).ToList();
        var causesAlone = sources.Where(instances => instances.Count == 1).Select(instances => instances[0]).ToHashSet<ResourceChangeModel>(ReferenceEqualityComparer.Instance);
        foreach (var instances in sources.Where(instances => instances.Count > 1))
        {
            Group(instances, causesAlone);
        }

        foreach (var (resource, finding) in findings.Where(entry => entry.Finding.Causes.Count > 0))
        {
            Connect(Single(resource), finding.Causes);
        }

        foreach (var group in _groups.Values)
        {
            Connect(group, SharedCauses(group.Instances));
        }
    }

    /// <summary>
    /// Builds one tree per start of a chain. Each node is drawn once; a second cause gets a link to it.
    /// </summary>
    /// <returns>The trees that contain a replacement.</returns>
    internal IEnumerable<CauseBranch> Chains()
    {
        var drawn = new HashSet<CauseNode>();
        var starts = _nodes.FindAll(node => !node.IsResult && node.Results.Count > 0);

        // A plan has no circles. If one appears anyway, it starts at its first resource instead of getting lost.
        foreach (var start in starts.Concat(_nodes.Where(node => node.IsResult)))
        {
            if (!drawn.Contains(start) && Leads(start, node => node.Instances.Any(CauseFinder.IsReplaced)))
            {
                yield return Branch(start, [], drawn);
            }
        }

        // An added resource that replaces nothing is drawn only if it is a further cause of something in the chains above.
        while (starts.Find(start => !drawn.Contains(start) && Leads(start, drawn.Contains)) is { } further)
        {
            yield return Branch(further, [], drawn);
        }
    }

    /// <summary>
    /// Tells whether a node, or one that follows from it, meets a condition.
    /// </summary>
    /// <param name="start">The node.</param>
    /// <param name="condition">The condition.</param>
    /// <returns><c>true</c> if at least one of them does.</returns>
    private static bool Leads(CauseNode start, Func<CauseNode, bool> condition)
    {
        var seen = new HashSet<CauseNode> { start };
        var next = new Stack<CauseNode>(seen);
        while (next.TryPop(out var node))
        {
            if (condition(node))
            {
                return true;
            }

            foreach (var result in node.Results.Where(result => seen.Add(result.Node)))
            {
                next.Push(result.Node);
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the replaced resources outside the chains whose cause the plan does not name.
    /// </summary>
    /// <returns>The nodes in plan order.</returns>
    internal IReadOnlyList<CauseNode> Unexplained()
        => [.. _findings
            .Where(entry => CauseFinder.IsReplaced(entry.Key) && entry.Value.HasGap && !_single.ContainsKey(entry.Key))
            .Select(entry => Single(entry.Key))];

    /// <summary>
    /// Draws a node with everything below it.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="attributes">The attributes that get their new value from the node before it.</param>
    /// <param name="drawn">The nodes drawn before.</param>
    /// <returns>The branch, or a link if the node is drawn already.</returns>
    private static CauseBranch Branch(CauseNode node, IReadOnlyList<string> attributes, HashSet<CauseNode> drawn)
        => drawn.Add(node)
            ? new CauseBranch(node, attributes, IsLink: false, [.. node.Results.Select(result => Branch(result.Node, result.Attributes, drawn))])
            : new CauseBranch(node, attributes, IsLink: true, []);

    /// <summary>
    /// Connects a node with its causes.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="causes">The causes.</param>
    private void Connect(CauseNode node, List<(string Attribute, List<ResourceChangeModel> Sources)> causes)
    {
        node.NewValues = [.. causes.Select(cause => cause.Attribute).Distinct(StringComparer.Ordinal)];
        foreach (var (attribute, sources) in causes)
        {
            var source = sources.Count == 1 ? Single(sources[0]) : _groups[Key(sources)];
            if (source == node)
            {
                continue;
            }

            node.IsResult = true;
            if (source.Results.Find(result => result.Node == node) is not { } known)
            {
                source.Results.Add(new CauseResult(node, [attribute]));
            }
            else if (!known.Attributes.Contains(attribute, StringComparer.Ordinal))
            {
                known.Attributes.Add(attribute);
            }
        }
    }

    /// <summary>
    /// Returns the node of a resource.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <returns>The node; for a resource drawn as one of several instances, their node.</returns>
    private CauseNode Single(ResourceChangeModel resource)
    {
        if (!_single.TryGetValue(resource, out var node))
        {
            node = new CauseNode([resource]);
            if (_findings.TryGetValue(resource, out var finding))
            {
                node.Edits = finding.Edits;
                node.Texts = finding.Texts;
            }

            _single[resource] = node;
            _nodes.Add(node);
        }

        return node;
    }

    /// <summary>
    /// Creates the node for several instances of a resource.
    /// </summary>
    /// <param name="instances">The instances.</param>
    /// <param name="causesAlone">The resources that need a node of their own, because they are a cause by themselves.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins findings, nodes and branches (docs/features/171-html-output/).")]
    private void Group(List<ResourceChangeModel> instances, HashSet<ResourceChangeModel> causesAlone)
    {
        var key = Key(instances);
        if (_groups.ContainsKey(key))
        {
            return;
        }

        var node = new CauseNode(instances);
        var findings = instances.ConvertAll(instance => _findings.GetValueOrDefault(instance) ?? new CauseFinding());
        if (findings.TrueForAll(finding => finding.Edits.Select(edit => edit.Attribute).SequenceEqual(findings[0].Edits.Select(edit => edit.Attribute), StringComparer.Ordinal)))
        {
            node.Edits = [.. findings[0].Edits.Select((edit, index) => HasSameValues(findings, index) ? edit : edit with { Row = null })];
        }

        if (findings.TrueForAll(finding => TextOf(finding) == TextOf(findings[0])))
        {
            node.Texts = findings[0].Texts;
        }

        _groups[key] = node;
        _nodes.Add(node);
        var shared = SharedCauses(instances).Count;
        foreach (var instance in instances.Where(instance => !causesAlone.Contains(instance) && (_findings.GetValueOrDefault(instance)?.Causes.Count ?? 0) == shared))
        {
            _single.TryAdd(instance, node);
        }
    }

    /// <summary>
    /// Tells whether an edit has the same visible values in all instances. A sensitive value never counts as the same.
    /// </summary>
    /// <param name="findings">The findings of the instances.</param>
    /// <param name="index">The position of the edit.</param>
    /// <returns><c>true</c> if one instance can stand for all.</returns>
    private static bool HasSameValues(List<CauseFinding> findings, int index)
    {
        var keys = findings.Select(finding => finding.Edits[index].Row is { } row ? ComparedChanges.KeyOf(row) : null).Distinct(StringComparer.Ordinal).ToList();
        return keys is [not null];
    }

    /// <summary>
    /// Returns the causes that all instances have. Whichever of them is meant, these are proven.
    /// </summary>
    /// <param name="instances">The instances.</param>
    /// <returns>The causes.</returns>
    private List<(string Attribute, List<ResourceChangeModel> Sources)> SharedCauses(IReadOnlyList<ResourceChangeModel> instances)
        => (_findings.GetValueOrDefault(instances[0])?.Causes ?? []).FindAll(cause => instances.All(instance =>
            _findings.GetValueOrDefault(instance)?.Causes.Exists(other => other.Attribute == cause.Attribute && Key(other.Sources) == Key(cause.Sources)) == true));

    /// <summary>
    /// Returns the text of all reasons of a finding.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The text.</returns>
    private static string TextOf(CauseFinding finding) => string.Join('\n', finding.Texts.SelectMany(text => text).Select(part => part.Text));

    /// <summary>
    /// Returns the key of several instances.
    /// </summary>
    /// <param name="instances">The instances.</param>
    /// <returns>Their addresses.</returns>
    private static string Key(List<ResourceChangeModel> instances) => string.Join('\n', instances.Select(instance => instance.Address));
}
