using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// The object kind of a plan resource: its icon and the path-hint categories it belongs to.
/// </summary>
/// <param name="Icon">The icon, or <c>null</c>.</param>
/// <param name="Category">The categories.</param>
internal sealed record IdentityKind(string? Icon, IdentityCategory Category);

/// <summary>
/// Supplies object kinds of resource types; implemented by providers that know their identity resources.
/// </summary>
internal interface IIdentityKindProvider
{
    /// <summary>
    /// Returns the kind of a resource.
    /// </summary>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="state">The resource's state, for providers whose kind depends on a value (msgraph <c>url</c>).</param>
    /// <returns>The kind, or <c>null</c> when the provider does not know the type.</returns>
    IdentityKind? GetKind(string resourceType, JsonElement? state);
}

/// <summary>
/// One plan resource indexed under one of its identifiers.
/// </summary>
/// <param name="Address">The full resource address.</param>
/// <param name="ResourceType">The resource type.</param>
/// <param name="Attribute">The attribute the identifier was read from (<c>id</c>, <c>object_id</c> or <c>client_id</c>).</param>
/// <param name="Name">The resource's display identity, or its address when it has none.</param>
/// <param name="Icon">The kind icon, or <c>null</c>.</param>
/// <param name="Category">The kind's categories.</param>
internal sealed record PlanIdentityEntry(string Address, string ResourceType, string Attribute, string Name, string? Icon, IdentityCategory Category)
{
    /// <summary>
    /// Converts the entry to a resolver candidate with a <c>plan: address</c> source.
    /// </summary>
    /// <returns>The candidate.</returns>
    internal IdentityCandidate ToCandidate() => new(Name, Icon, IdentitySourceLabels.Plan(Address), Category);
}

/// <summary>
/// Indexes every resource of <c>prior_state</c> (managed and data, all modules) and every <c>resource_changes</c> entry's
/// <c>before</c> and <c>after</c> under the GUIDs in its <c>id</c>, <c>object_id</c> and <c>client_id</c> attributes,
/// with the display identity its summary line shows.
/// </summary>
/// <remarks>
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 3).
/// </remarks>
internal sealed class PlanIdentityIndex
{
    /// <summary>The indexed attributes.</summary>
    private static readonly string[] IndexedAttributes = ["id", "object_id", "client_id"];

    /// <summary>Entries by lower-case GUID.</summary>
    private readonly Dictionary<string, List<PlanIdentityEntry>> _byId;

    /// <summary>Display identities (name and icon) of resources that have one, by full address.</summary>
    private readonly Dictionary<string, (string Name, string? Icon)> _byAddress;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlanIdentityIndex"/> class.
    /// </summary>
    private PlanIdentityIndex(Dictionary<string, List<PlanIdentityEntry>> byId, Dictionary<string, (string Name, string? Icon)> byAddress)
    {
        _byId = byId;
        _byAddress = byAddress;
    }

    /// <summary>Gets an empty index.</summary>
    internal static PlanIdentityIndex Empty { get; } = new([], []);

    /// <summary>
    /// Finds the plan resources indexed under a GUID (case-insensitive).
    /// </summary>
    /// <param name="id">The GUID.</param>
    /// <returns>The entries in plan order, one per resource and attribute.</returns>
    internal IReadOnlyList<PlanIdentityEntry> Find(string id)
        => _byId.TryGetValue(id.ToLowerInvariant(), out var entries) ? entries : [];

    /// <summary>
    /// Gets the display identity of a resource by full address.
    /// </summary>
    /// <param name="address">The full resource address.</param>
    /// <param name="identity">The name and icon.</param>
    /// <returns><c>true</c> when the resource has a display identity.</returns>
    internal bool TryGetDisplayIdentity(string address, out (string Name, string? Icon) identity)
        => _byAddress.TryGetValue(address, out identity);

    /// <summary>
    /// Builds the index of one plan.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="kinds">The kind provider, or <c>null</c>.</param>
    /// <param name="showSensitive">Whether sensitive values may be shown; masked IDs and names are skipped otherwise.</param>
    /// <param name="nameAttributes">The configured summary name candidate order.</param>
    /// <returns>The index.</returns>
    internal static PlanIdentityIndex Build(
        TerraformPlan plan,
        IIdentityKindProvider? kinds,
        bool showSensitive,
        ImmutableArray<string> nameAttributes)
    {
        var builder = new IndexBuilder(kinds, showSensitive, nameAttributes);
        foreach (var change in plan.ResourceChanges.OrderBy(rc => string.IsNullOrWhiteSpace(rc.Deposed) ? 0 : 1))
        {
            var action = change.Change.Actions.Contains("delete") && !change.Change.Actions.Contains("create") ? TerraformActions.Delete : "update";
            builder.AddChange(change.Address, change.Type, action, change.Change);
        }

        // Drift-only resources (feature 147, drift entries show their display identity).
        foreach (var drift in plan.ResourceDrift ?? [])
        {
            builder.AddChange(drift.Address, drift.Type, "update", drift.Change);
        }

        if (plan.PriorState is { ValueKind: JsonValueKind.Object } priorState
            && priorState.TryGetProperty("values", out var values)
            && values.ValueKind == JsonValueKind.Object
            && values.TryGetProperty("root_module", out var rootModule))
        {
            builder.AddModule(rootModule);
        }

        return builder.ToIndex();
    }

    /// <summary>
    /// Collects entries while building an index.
    /// </summary>
    /// <param name="kinds">The kind provider.</param>
    /// <param name="showSensitive">Whether sensitive values may be shown.</param>
    /// <param name="nameAttributes">The configured summary name candidate order.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Reads plan state, sensitivity and display identities by design.")]
    private sealed class IndexBuilder(IIdentityKindProvider? kinds, bool showSensitive, ImmutableArray<string> nameAttributes)
    {
        /// <summary>Entries by lower-case GUID.</summary>
        private readonly Dictionary<string, List<PlanIdentityEntry>> _byId = [];

        /// <summary>Display identities by address.</summary>
        private readonly Dictionary<string, (string Name, string? Icon)> _byAddress = new(System.StringComparer.Ordinal);

        /// <summary>
        /// The sensitivity marks of the resources that change or drifted, by address. The prior state can lack them, for
        /// example when the plan makes a name sensitive, and must not bring the hidden name back (issue 173).
        /// </summary>
        private readonly Dictionary<string, SensitiveMarkNode> _marksByAddress = new(System.StringComparer.Ordinal);

        /// <summary>
        /// Adds the resources of a state module and, recursively, its child modules.
        /// </summary>
        /// <param name="module">The module element.</param>
        internal void AddModule(JsonElement module)
        {
            if (module.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (module.TryGetProperty("resources", out var resources) && resources.ValueKind == JsonValueKind.Array)
            {
                foreach (var resource in resources.EnumerateArray())
                {
                    if (resource.ValueKind == JsonValueKind.Object
                        && TryGetString(resource, "address", out var address)
                        && TryGetString(resource, "type", out var type)
                        && resource.TryGetProperty("values", out var values))
                    {
                        object? sensitive = resource.TryGetProperty("sensitive_values", out var sensitiveValues) ? sensitiveValues : null;
                        if (_marksByAddress.TryGetValue(address, out var marks))
                        {
                            SensitiveMarkJson.ReadInto(marks, sensitive);
                            sensitive = SensitiveMarkJson.ToJson(marks);
                        }

                        Add(address, type, TerraformActions.Delete, values, null, null, sensitive, null);
                    }
                }
            }

            if (module.TryGetProperty("child_modules", out var children) && children.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in children.EnumerateArray())
                {
                    AddModule(child);
                }
            }
        }

        /// <summary>
        /// Adds the two states of a planned change or a drift, and remembers their marks for the prior state.
        /// </summary>
        internal void AddChange(string address, string type, string action, Change change)
        {
            // A malformed plan can have an entry without an address; no prior state entry belongs to it.
            if (!string.IsNullOrEmpty(address))
            {
                if (!_marksByAddress.TryGetValue(address, out var marks))
                {
                    marks = new SensitiveMarkNode();
                    _marksByAddress[address] = marks;
                }

                SensitiveMarkJson.ReadInto(marks, change.BeforeSensitive);
                SensitiveMarkJson.ReadInto(marks, change.AfterSensitive);
            }

            Add(address, type, action, change.Before, change.After, change.AfterUnknown, change.BeforeSensitive, change.AfterSensitive);
        }

        /// <summary>
        /// Adds one resource under the GUIDs of its indexed attributes, in both states.
        /// </summary>
        private void Add(string address, string type, string action, object? before, object? after, object? afterUnknown, object? beforeSensitive, object? afterSensitive)
        {
            var display = ResourceDisplayIdentityResolver.Resolve(type, action, before, after, afterUnknown, beforeSensitive, afterSensitive, showSensitive, nameAttributes);
            if (string.Equals(display?.Path, "url", StringComparison.OrdinalIgnoreCase))
            {
                // A URL is never a name (docs/issues/168-issue-674-review-fixes/analysis.md, defect 1).
                display = null;
            }

            var state = (after as JsonElement?) is { ValueKind: JsonValueKind.Object } ? (JsonElement?)after : before as JsonElement?;
            var kind = kinds?.GetKind(type, state);
            var name = display?.Value ?? address;
            if (display is not null)
            {
                _byAddress.TryAdd(address, (display.Value, kind?.Icon));
            }

            var beforeSensitiveValues = JsonFlattener.ConvertToFlatDictionary(beforeSensitive);
            var afterSensitiveValues = JsonFlattener.ConvertToFlatDictionary(afterSensitive);
            var category = kind?.Category ?? IdentityCategory.None;
            foreach (var attribute in IndexedAttributes.Where(attribute => showSensitive || !SensitivityHelper.IsSensitiveAttribute(attribute, beforeSensitiveValues, afterSensitiveValues)))
            {
                foreach (var id in ReadGuids(attribute, before, after))
                {
                    AddEntry(id, new PlanIdentityEntry(address, type, attribute, name, kind?.Icon, category));
                }
            }
        }

        /// <summary>
        /// Reads the GUID values of one attribute from both states.
        /// </summary>
        private static IEnumerable<string> ReadGuids(string attribute, object? before, object? after)
        {
            foreach (var candidateState in new[] { before, after })
            {
                if (candidateState is JsonElement { ValueKind: JsonValueKind.Object } element
                    && element.TryGetProperty(attribute, out var value)
                    && value.ValueKind == JsonValueKind.String
                    && GenericIdentityResolver.IsGuid(value.GetString()))
                {
                    yield return value.GetString()!;
                }
            }
        }

        /// <summary>
        /// Builds the index.
        /// </summary>
        /// <returns>The index.</returns>
        internal PlanIdentityIndex ToIndex() => new(_byId, _byAddress);

        /// <summary>
        /// Adds an entry once per resource and identifier.
        /// </summary>
        private void AddEntry(string id, PlanIdentityEntry entry)
        {
            var key = id.ToLowerInvariant();
            if (!_byId.TryGetValue(key, out var entries))
            {
                entries = [];
                _byId[key] = entries;
            }

            if (!entries.Exists(existing => existing.Address == entry.Address && existing.Attribute == entry.Attribute))
            {
                entries.Add(entry);
            }
        }

        /// <summary>
        /// Gets a string property.
        /// </summary>
        private static bool TryGetString(JsonElement element, string name, out string value)
        {
            value = string.Empty;
            if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            value = property.GetString()!;
            return true;
        }
    }
}
