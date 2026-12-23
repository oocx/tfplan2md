using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// A resource change with editable marks, for <see cref="SensitiveChildMarks"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal sealed class SensitiveChildResource
{
    /// <summary>Whether both states are older than the planned change.</summary>
    private readonly bool _isDrift;

    /// <summary>The original change.</summary>
    private readonly ResourceChange _resource;

    /// <summary>The state before the change.</summary>
    private readonly SensitiveState _before;

    /// <summary>The state after the change.</summary>
    private readonly SensitiveState _after;

    /// <summary>
    /// Initializes a new instance of the <see cref="SensitiveChildResource"/> class.
    /// </summary>
    /// <param name="index">The position in the plan.</param>
    /// <param name="resource">The resource change.</param>
    /// <param name="isDrift">Whether the change is a drift, so that both states are older than the planned change.</param>
    internal SensitiveChildResource(int index, ResourceChange resource, bool isDrift = false)
    {
        _isDrift = isDrift;
        Index = index;
        _resource = resource;
        _before = SensitiveState.Before(resource.Change, resource.Type);
        _after = SensitiveState.After(resource.Change, resource.Type);
        States = Array.FindAll([_before, _after], state => state.Exists);
        HasMarks = Array.Exists(States, state => state.Marks.HasMarks);
    }

    /// <summary>Gets the position in the plan.</summary>
    internal int Index { get; }

    /// <summary>Gets the resource type.</summary>
    internal string Type => _resource.Type ?? string.Empty;

    /// <summary>Gets the states in which the resource exists.</summary>
    internal SensitiveState[] States { get; }

    /// <summary>
    /// Returns whether a state is the one after the planned change.
    /// </summary>
    /// <param name="state">One of <see cref="States"/>.</param>
    /// <returns><see langword="true"/> for the state after the change.</returns>
    internal bool IsAfter(SensitiveState state) => !_isDrift && ReferenceEquals(state, _after);

    /// <summary>Gets a value indicating whether the planned change creates the resource.</summary>
    internal bool IsNew => !_before.Exists;

    /// <summary>Gets a value indicating whether the plan marks a value of the resource.</summary>
    internal bool HasMarks { get; }

    /// <summary>
    /// Returns the texts that an attribute has in the states of the resource.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The different texts, ignoring case.</returns>
    internal IEnumerable<string> Texts(string attribute)
        => States.Select(state => Text(state.Value, attribute)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns whether another resource can be in the same scope, such as the resource group. Parents in different scopes
    /// can have the same name.
    /// </summary>
    /// <param name="other">The other resource.</param>
    /// <param name="attribute">The attribute with the scope, if the relationship has one.</param>
    /// <returns><see langword="false"/> when both have a scope and the scopes differ.</returns>
    internal bool IsInScopeOf(SensitiveChildResource other, string? attribute)
    {
        if (attribute is null)
        {
            return true;
        }

        var own = Texts(attribute).ToList();
        var others = other.Texts(attribute).ToList();
        return own.Count == 0 || others.Count == 0 || own.Intersect(others, StringComparer.OrdinalIgnoreCase).Any();
    }

    /// <summary>
    /// Returns the change with the shared marks.
    /// </summary>
    /// <returns>The resource change.</returns>
    internal ResourceChange Result()
    {
        SensitiveState.HideOldValues([_before, _after]);
        return _resource with { Change = SensitivePlanMarks.Apply(_resource.Change, _before, _after) };
    }

    /// <summary>
    /// Returns the text of an attribute.
    /// </summary>
    /// <param name="value">The object with the attribute.</param>
    /// <param name="attribute">The attribute name.</param>
    /// <returns>The text, or <see langword="null"/> when there is none.</returns>
    internal static string? Text(JsonElement value, string attribute)
        => value.TryGetProperty(attribute, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
}
