using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Reporting.States;

/// <summary>
/// A part of a resource's state together with its marks, so that a view that calculates with values always knows whether
/// it may read one.
/// </summary>
/// <remarks>
/// The masked state keeps the length of a sensitive list and the names inside a sensitive object. A drawing or a count
/// made from them would reveal something, so this node hides everything below a mark (R7).
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Rules for all views, 2 and 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads JSON of every kind; most of the coupling is System.Text.Json and its enumerators.")]
internal sealed class StateNode
{
    /// <summary>The value in the masked state, or <c>null</c>.</summary>
    private readonly JsonElement? _value;

    /// <summary>The same part of the sensitivity marks, or <c>null</c>.</summary>
    private readonly JsonElement? _sensitive;

    /// <summary>The same part of <c>after_unknown</c>, or <c>null</c>.</summary>
    private readonly JsonElement? _unknown;

    /// <summary>
    /// Initializes a new instance of the <see cref="StateNode"/> class.
    /// </summary>
    /// <param name="path">The attribute path, as the attribute rows write it.</param>
    /// <param name="value">The masked value.</param>
    /// <param name="sensitive">The sensitivity marks.</param>
    /// <param name="unknown">The marks of values known only after apply.</param>
    private StateNode(string path, JsonElement? value, JsonElement? sensitive, JsonElement? unknown)
    {
        Path = path;
        _value = value is { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } ? null : value;
        _sensitive = sensitive;
        _unknown = unknown;
        var isToken = _value is { ValueKind: JsonValueKind.String } text && SensitiveValueTokens.IsHidden(text.GetString()!);
        if (isToken || sensitive is { ValueKind: JsonValueKind.True })
        {
            Gap = StateGap.Sensitive;
        }
        else if (unknown is { ValueKind: JsonValueKind.True })
        {
            Gap = StateGap.Unknown;
        }
    }

    /// <summary>Gets the attribute path, such as <c>conditions[0].users</c>; empty for the whole state.</summary>
    internal string Path { get; }

    /// <summary>Gets why the value cannot be read.</summary>
    internal StateGap Gap { get; }

    /// <summary>Gets a value indicating whether the state has nothing here: no value, an empty text or an empty list.</summary>
    internal bool IsEmpty => Gap == StateGap.None && (_value ?? _unknown)?.ValueKind switch
    {
        JsonValueKind.String => _value?.GetString() is null or "",
        JsonValueKind.Array => Items().All(item => item.IsEmpty),
        JsonValueKind.Object => Names().All(name => this[name].IsEmpty),
        _ => _value is null,
    };

    /// <summary>Gets the text of a readable text, number or boolean; <c>null</c> for anything else.</summary>
    internal string? Text => Gap == StateGap.None && !IsContainer && _value is { } scalar ? ElementState.Scalar(scalar) : null;

    /// <summary>
    /// Returns the elements of a list.
    /// </summary>
    /// <returns>The elements, or the value itself as the only element; empty when there is none.</returns>
    internal IReadOnlyList<StateNode> Items()
    {
        if (Gap != StateGap.None || _value is { ValueKind: not JsonValueKind.Array })
        {
            return [this];
        }

        // Terraform writes null for an unknown element, but a plan of another tool may leave it out.
        var count = Math.Max(Length(_value), Length(_unknown));
        return Enumerable.Range(0, count)
            .Select(index => new StateNode($"{Path}[{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}]", At(_value, index), At(_sensitive, index), At(_unknown, index)))
            .ToList();
    }

    /// <summary>
    /// Returns the text to show for the value.
    /// </summary>
    /// <param name="otherwise">The text when the value is missing or is not a single one.</param>
    /// <returns>The value, or why it cannot be read.</returns>
    internal string Shown(string otherwise) => Gap switch
    {
        StateGap.Sensitive => SensitiveValueTokens.Placeholder,
        StateGap.Unknown => "(known after apply)",
        _ => Text ?? otherwise,
    };

    /// <summary>
    /// Returns the elements that are not empty.
    /// </summary>
    /// <returns>The elements, as <see cref="Items"/> returns them.</returns>
    internal List<StateNode> Filled() => Items().Where(item => !item.IsEmpty).ToList();

    /// <summary>
    /// Returns the names of an object's attributes, including the ones that are known only after apply.
    /// </summary>
    /// <returns>The names; empty for anything else.</returns>
    internal IReadOnlyList<string> Names()
        => Gap != StateGap.None ? [] : [.. PropertyNames(_value).Union(PropertyNames(_unknown), StringComparer.Ordinal)];

    /// <summary>Gets a value indicating whether the value is an object or a list.</summary>
    internal bool IsContainer => Gap == StateGap.None && (_value ?? _unknown) is { ValueKind: JsonValueKind.Object or JsonValueKind.Array };

    /// <summary>
    /// Gets an attribute. A block is a list with one element in the state, so the only element is entered.
    /// </summary>
    /// <param name="name">The attribute.</param>
    /// <returns>The attribute; below a value that cannot be read, that value itself.</returns>
    internal StateNode this[string name]
    {
        get
        {
            if (Gap != StateGap.None)
            {
                return this;
            }

            if ((_value ?? _unknown) is { ValueKind: JsonValueKind.Array } && Items() is [var only])
            {
                return only[name];
            }

            return new StateNode(Path.Length == 0 ? name : Path + "." + name, Property(_value, name), Property(_sensitive, name), Property(_unknown, name));
        }
    }

    /// <summary>
    /// Reads a side of a change.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="before">Whether to read the state before the change.</param>
    /// <returns>The state, or <c>null</c> if the resource does not exist on that side.</returns>
    internal static StateNode? Of(ResourceChangeModel change, bool before)
    {
        // Terraform only stops managing a forgotten resource, so it still exists after the change.
        var fromBefore = before || change.Action == TerraformActions.Forget;
        var state = fromBefore ? change.MaskedBeforeJson : change.MaskedAfterJson;
        var marks = fromBefore ? change.BeforeSensitive : change.AfterSensitive;
        var unknown = fromBefore ? null : change.AfterUnknown;
        return state is JsonElement { ValueKind: JsonValueKind.Object } json ? new StateNode(string.Empty, json, marks as JsonElement?, unknown as JsonElement?) : null;
    }

    /// <summary>
    /// Returns the state of a resource outside the resource changes, where every value is known.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="sensitive">The marks of the sensitive values.</param>
    /// <returns>The node.</returns>
    internal static StateNode Of(JsonElement state, JsonElement? sensitive) => new(string.Empty, state, sensitive, null);

    /// <summary>
    /// Reads a text that holds JSON, such as one made by <c>jsonencode</c>.
    /// </summary>
    /// <returns>The object inside the text, or this node if it holds none.</returns>
    internal StateNode Decoded()
    {
        if (Text is not { } text || !text.TrimStart().StartsWith('{'))
        {
            return this;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return new StateNode(Path, document.RootElement.Clone(), null, null);
        }
        catch (JsonException)
        {
            return this;
        }
    }

    /// <summary>
    /// Tells whether every part of the value can be read.
    /// </summary>
    /// <returns><c>true</c> if nothing in it is sensitive or known only after apply.</returns>
    internal bool IsReadable()
    {
        if (Gap != StateGap.None || IsEmpty)
        {
            return Gap == StateGap.None;
        }

        var names = Names();
        return names.Count > 0 ? names.All(name => this[name].IsReadable()) : !IsContainer || Items().All(item => item.IsReadable());
    }

    /// <summary>
    /// Tells whether two sides look the same. Sensitive parts are left out of the comparison, because the result would
    /// reveal whether they changed.
    /// </summary>
    /// <param name="before">One side, or <c>null</c>.</param>
    /// <param name="after">The other side, or <c>null</c>.</param>
    /// <returns><c>true</c> if no visible part differs. A value known only after apply differs from every value.</returns>
    internal static bool LookTheSame(StateNode? before, StateNode? after)
    {
        if (before is null || after is null)
        {
            return before is null && after is null;
        }

        var gaps = before.Gap | after.Gap;
        if (gaps != StateGap.None)
        {
            return (gaps & StateGap.Sensitive) != StateGap.None;
        }

        if (before.IsEmpty || after.IsEmpty)
        {
            return before.IsEmpty && after.IsEmpty;
        }

        if (!before.IsContainer || !after.IsContainer)
        {
            return before.IsContainer == after.IsContainer && string.Equals(before.Text, after.Text, StringComparison.Ordinal);
        }

        var names = before.Names().Union(after.Names(), StringComparer.Ordinal).ToList();
        if (names.Count > 0)
        {
            return names.TrueForAll(name => LookTheSame(before[name], after[name]));
        }

        var (left, right) = (before.Items(), after.Items());
        return left.Count == right.Count && left.Zip(right).All(pair => LookTheSame(pair.First, pair.Second));
    }

    /// <summary>
    /// Returns the names of the properties of an object.
    /// </summary>
    /// <param name="json">The object, or anything else.</param>
    /// <returns>The names; empty for anything else.</returns>
    private static IEnumerable<string> PropertyNames(JsonElement? json)
        => json is { ValueKind: JsonValueKind.Object } value ? value.EnumerateObject().Select(property => property.Name) : [];

    /// <summary>
    /// Returns a property.
    /// </summary>
    /// <param name="json">The object, or anything else.</param>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <c>null</c>.</returns>
    private static JsonElement? Property(JsonElement? json, string name)
        => json is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) ? property : null;

    /// <summary>
    /// Returns an element.
    /// </summary>
    /// <param name="json">The array, or anything else.</param>
    /// <param name="index">The position.</param>
    /// <returns>The element, or <c>null</c>.</returns>
    private static JsonElement? At(JsonElement? json, int index) => index < Length(json) ? json!.Value[index] : null;

    /// <summary>
    /// Returns the length of an array.
    /// </summary>
    /// <param name="json">The array, or anything else.</param>
    /// <returns>The length; 0 for anything else.</returns>
    private static int Length(JsonElement? json) => json is { ValueKind: JsonValueKind.Array } array ? array.GetArrayLength() : 0;
}
