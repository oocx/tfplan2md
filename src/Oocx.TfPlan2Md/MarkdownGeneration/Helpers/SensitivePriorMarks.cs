using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Brings the marks of the plan's <c>prior_state</c> to the changes and the drift of the same resources.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitivePriorMarks
{
    /// <summary>
    /// Reads the marks of the resources in the prior state.
    /// </summary>
    /// <param name="priorState">The <c>prior_state</c> element.</param>
    /// <returns>The marks by address. Resources without marks are left out.</returns>
    internal static IReadOnlyDictionary<string, JsonElement> Read(JsonElement? priorState)
    {
        var marks = new Dictionary<string, JsonElement>(System.StringComparer.Ordinal);
        if (priorState is { ValueKind: JsonValueKind.Object } state
            && state.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Object
            && values.TryGetProperty("root_module", out var root))
        {
            Read(root, marks);
        }

        return marks;
    }

    /// <summary>
    /// Reads the marks of one module and its child modules.
    /// </summary>
    private static void Read(JsonElement module, Dictionary<string, JsonElement> marks)
    {
        foreach (var resource in Items(module, "resources"))
        {
            if (resource.TryGetProperty("address", out var address) && address.ValueKind == JsonValueKind.String
                && resource.TryGetProperty("sensitive_values", out var own) && SensitiveStateMasker.HasTrueMark(own))
            {
                marks[address.GetString()!] = own;
            }
        }

        foreach (var child in Items(module, "child_modules"))
        {
            Read(child, marks);
        }
    }

    /// <summary>
    /// Returns the objects in a list property.
    /// </summary>
    private static List<JsonElement> Items(JsonElement module, string name)
        => module.ValueKind == JsonValueKind.Object && module.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object)]
            : [];

    /// <summary>
    /// Adds the marks of the prior state to the state of a resource that equals it: the end of a drift, or the start of a
    /// planned change. The marks are unchanged when they already contain them.
    /// </summary>
    /// <param name="resource">The drifted or changed resource.</param>
    /// <param name="priorMarks">The marks from <see cref="Read(JsonElement?)"/>.</param>
    /// <param name="isDrift">Whether the resource is a drift.</param>
    /// <returns>The resource with complete marks.</returns>
    internal static ResourceChange AddTo(ResourceChange resource, IReadOnlyDictionary<string, JsonElement> priorMarks, bool isDrift)
    {
        if (!string.IsNullOrEmpty(resource.Deposed)
            || resource.Address is null
            || !(priorMarks.TryGetValue(resource.Address, out var marks)
                || (resource.PreviousAddress is not null && priorMarks.TryGetValue(resource.PreviousAddress, out marks))))
        {
            return resource;
        }

        var own = isDrift ? resource.Change.AfterSensitive : resource.Change.BeforeSensitive;
        var all = SensitiveMarkJson.Read(own);
        var count = all.CountMarks();
        SensitiveMarkJson.ReadInto(all, (object)marks);
        if (all.CountMarks() == count)
        {
            return resource;
        }

        var json = SensitiveMarkJson.ToJson(all);
        return resource with { Change = isDrift ? resource.Change with { AfterSensitive = json } : resource.Change with { BeforeSensitive = json } };
    }
}
