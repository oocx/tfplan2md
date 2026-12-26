using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Finds the references of an attribute in the <c>expressions</c> of a resource.
/// </summary>
/// <param name="References">The references, without those that are the start of a longer one.</param>
/// <param name="IsPart">
/// Whether the attribute is only a part of the expression, or one of several blocks, so that a reference may belong to
/// another part.
/// </param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal sealed record ConfigurationExpression(IReadOnlyList<string> References, bool IsPart)
{
    /// <summary>
    /// Finds the expression of an attribute.
    /// </summary>
    /// <param name="expressions">The <c>expressions</c> of the resource.</param>
    /// <param name="path">The attribute path: names, list positions, and values that select an element of a set.</param>
    /// <param name="planned">The planned state of the resource, which has the real number of blocks.</param>
    /// <returns>
    /// The expression, or <c>null</c> if the configuration does not tell. That includes a list of blocks whose length
    /// differs from the plan: some of its blocks are <c>dynamic</c>, and Terraform writes nothing about those.
    /// </returns>
    internal static ConfigurationExpression? Find(JsonElement? expressions, IReadOnlyList<object> path, JsonElement? planned)
    {
        var node = expressions;
        for (var index = 0; index < path.Count && node is { } current; index++)
        {
            if (IsExpression(current))
            {
                return new ConfigurationExpression(ReferencesOf(current), IsPart: true);
            }

            if (current.ValueKind == JsonValueKind.Array)
            {
                if (planned is not { } blocks || !IsComplete(current, planned) || path[index] is string)
                {
                    return null;
                }

                if (current.GetArrayLength() != 1)
                {
                    return InAnyBlock(current, [.. path.Skip(index + 1)], blocks);
                }

                node = current[0];
                planned = blocks[0];
                continue;
            }

            node = path[index] is string name ? Property(current, name) : null;
            planned = path[index] is string plannedName ? Property(planned, plannedName) : null;
        }

        return node is { } found ? Whole(found, planned) : null;
    }

    /// <summary>
    /// Finds an attribute in a list of several blocks. The order of a set in the plan is not the order in the
    /// configuration, so every block can be meant.
    /// </summary>
    /// <param name="blocks">The blocks of the configuration.</param>
    /// <param name="path">The path inside a block.</param>
    /// <param name="planned">The blocks of the planned state.</param>
    /// <returns>The references of all blocks, or <c>null</c> if none has the attribute.</returns>
    private static ConfigurationExpression? InAnyBlock(JsonElement blocks, IReadOnlyList<object> path, JsonElement planned)
    {
        var all = blocks.EnumerateArray().Zip(planned.EnumerateArray(), (block, plannedBlock) => Find(block, path, plannedBlock)).OfType<ConfigurationExpression>().ToList();
        return all.Count == 0 ? null : new ConfigurationExpression(Longest(all.SelectMany(expression => expression.References)), IsPart: true);
    }

    /// <summary>
    /// Returns an expression, or everything that a block refers to.
    /// </summary>
    /// <param name="node">The expression, the block or the list of blocks.</param>
    /// <param name="planned">The same part of the planned state.</param>
    /// <returns>The references, or <c>null</c> if the configuration does not tell.</returns>
    private static ConfigurationExpression? Whole(JsonElement node, JsonElement? planned)
    {
        if (IsExpression(node))
        {
            return new ConfigurationExpression(ReferencesOf(node), IsPart: false);
        }

        var inside = IsComplete(node, planned) ? Inside(node).ToList() : [];
        return inside.Count == 0 ? null : new ConfigurationExpression(Longest(inside), IsPart: true);
    }

    /// <summary>
    /// Returns the references of an expression.
    /// </summary>
    /// <param name="expression">The expression, or <c>null</c>.</param>
    /// <returns>The references, without those that are the start of a longer one.</returns>
    internal static IReadOnlyList<string> ReferencesOf(JsonElement? expression) => Longest(Raw(expression));

    /// <summary>
    /// Returns a property of a JSON object.
    /// </summary>
    /// <param name="json">The object.</param>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <c>null</c> if there is none.</returns>
    internal static JsonElement? Property(JsonElement? json, string name)
        => json is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) ? property : null;

    /// <summary>
    /// Returns the properties of a JSON object.
    /// </summary>
    /// <param name="json">The object.</param>
    /// <returns>The properties; none for another kind of value.</returns>
    internal static IEnumerable<JsonProperty> Properties(JsonElement? json)
        => json is { ValueKind: JsonValueKind.Object } value ? value.EnumerateObject() : Enumerable.Empty<JsonProperty>();

    /// <summary>
    /// Tells an expression from a nested block.
    /// </summary>
    /// <param name="json">The node.</param>
    /// <returns><c>true</c> for an expression.</returns>
    private static bool IsExpression(JsonElement json)
        => json.ValueKind == JsonValueKind.Object && (Property(json, "references") is { ValueKind: JsonValueKind.Array } || !json.EnumerateObject().Any()
            || (json.TryGetProperty("constant_value", out _) && json.EnumerateObject().Count() == 1));

    /// <summary>
    /// Tells whether the configuration has all blocks of the planned state. A block that is missing is <c>dynamic</c>.
    /// </summary>
    /// <param name="configured">The block or list of blocks in the configuration.</param>
    /// <param name="planned">The same part of the planned state.</param>
    /// <returns><c>true</c> if no block is missing.</returns>
    private static bool IsComplete(JsonElement configured, JsonElement? planned)
    {
        if (configured.ValueKind == JsonValueKind.Array)
        {
            return planned is { ValueKind: JsonValueKind.Array } blocks && blocks.GetArrayLength() == configured.GetArrayLength()
                && configured.EnumerateArray().Zip(blocks.EnumerateArray()).All(pair => IsComplete(pair.First, pair.Second));
        }

        return Properties(planned)
            .Where(property => property.Value.ValueKind == JsonValueKind.Array && property.Value.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object))
            .All(property => Property(configured, property.Name) is { } block && (IsExpression(block) || IsComplete(block, property.Value)));
    }

    /// <summary>
    /// Collects the references of all expressions inside blocks.
    /// </summary>
    /// <param name="json">The block or list of blocks.</param>
    /// <returns>The references.</returns>
    private static IEnumerable<string> Inside(JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.Object when IsExpression(json) => Raw(json),
        JsonValueKind.Object => json.EnumerateObject().SelectMany(property => Inside(property.Value)),
        JsonValueKind.Array => json.EnumerateArray().SelectMany(Inside),
        _ => [],
    };

    /// <summary>
    /// Reads the list of references of an expression.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The references as Terraform writes them.</returns>
    private static IEnumerable<string> Raw(JsonElement? expression)
        => Property(expression, "references") is { ValueKind: JsonValueKind.Array } references
            ? references.EnumerateArray().Where(reference => reference.ValueKind == JsonValueKind.String).Select(reference => reference.GetString()!)
            : [];

    /// <summary>
    /// Leaves out the start of a longer reference: Terraform lists <c>a.b[0].id</c> together with <c>a.b[0]</c> and <c>a.b</c>.
    /// </summary>
    /// <param name="references">The references.</param>
    /// <returns>The longest ones.</returns>
    private static List<string> Longest(IEnumerable<string> references)
    {
        var all = references.Distinct(StringComparer.Ordinal).ToList();
        return all.FindAll(reference => !all.Exists(other => other.Length > reference.Length
            && other.StartsWith(reference, StringComparison.Ordinal) && (other[reference.Length] is '.' or '[')));
    }
}
