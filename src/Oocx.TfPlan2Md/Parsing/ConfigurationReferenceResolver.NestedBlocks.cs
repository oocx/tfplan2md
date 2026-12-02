using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reference index for attributes inside nested blocks with constant names.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11, F10).
/// </summary>
internal sealed partial class ConfigurationReferenceResolver
{
    /// <summary>The expression property name carrying a nested block's constant identifier.</summary>
    private const string BlockNameProperty = "name";

    /// <summary>
    /// Builds an index of references made by attributes inside nested blocks. A block is keyed by its constant
    /// <c>name</c> in Terraform key form, so the path matches the name-keyed attribute paths of name-matched lists,
    /// for example <c>network_rule_collection["c"].rule["r"].destination_ip_groups</c>. Blocks without a constant name
    /// (such as dynamic blocks) are skipped. References keep their source order without duplicates. This is a
    /// separate index from <see cref="BuildReferenceIndex"/>, whose consumers iterate a resource's references.
    /// </summary>
    /// <param name="configuration">The optional configuration block from the plan.</param>
    /// <returns>References keyed by resource address (case-insensitive), then by keyed attribute path.</returns>
    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> BuildNestedBlockReferenceIndex(
        JsonElement? configuration)
    {
        var index = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>(StringComparer.OrdinalIgnoreCase);
        if (configuration is not { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty("root_module", out var rootModule)
            || rootModule.ValueKind != JsonValueKind.Object)
        {
            return index;
        }

        AddNestedModule(rootModule, string.Empty, index);
        return index;
    }

    /// <summary>
    /// Walks a configuration module and its child module calls to index nested-block attribute references.
    /// </summary>
    /// <param name="moduleElement">The JSON module object.</param>
    /// <param name="modulePrefix">The module address prefix for resources inside this module.</param>
    /// <param name="index">The destination index keyed by full resource address.</param>
    private static void AddNestedModule(
        JsonElement moduleElement,
        string modulePrefix,
        Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> index)
    {
        if (moduleElement.TryGetProperty("resources", out var resources) && resources.ValueKind == JsonValueKind.Array)
        {
            foreach (var resource in resources.EnumerateArray())
            {
                if (!TryGetString(resource, "address", out var address)
                    || !resource.TryGetProperty("expressions", out var expressions)
                    || expressions.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var references = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
                AddBlockReferences(expressions, string.Empty, modulePrefix, references, topLevel: true);
                if (references.Count > 0)
                {
                    index[string.Concat(modulePrefix, address)] = references;
                }
            }
        }

        if (moduleElement.TryGetProperty("module_calls", out var moduleCalls) && moduleCalls.ValueKind == JsonValueKind.Object)
        {
            foreach (var moduleCall in moduleCalls.EnumerateObject())
            {
                if (moduleCall.Value.ValueKind == JsonValueKind.Object
                    && moduleCall.Value.TryGetProperty("module", out var nestedModule)
                    && nestedModule.ValueKind == JsonValueKind.Object)
                {
                    AddNestedModule(nestedModule, string.Concat(modulePrefix, "module.", moduleCall.Name, "."), index);
                }
            }
        }
    }

    /// <summary>
    /// Records the references of one block's attributes and descends into its nested blocks. Top-level attributes are
    /// not recorded, because the existing index already holds them.
    /// </summary>
    /// <param name="block">The current expressions block JSON object.</param>
    /// <param name="blockPath">The keyed path to the current block, or empty at resource root.</param>
    /// <param name="modulePrefix">The module address prefix for normalizing reference addresses.</param>
    /// <param name="references">The destination map of keyed attribute paths to ordered references.</param>
    /// <param name="topLevel"><c>true</c> at the resource expressions root; <c>false</c> inside nested blocks.</param>
    private static void AddBlockReferences(
        JsonElement block,
        string blockPath,
        string modulePrefix,
        Dictionary<string, IReadOnlyList<string>> references,
        bool topLevel)
    {
        foreach (var property in block.EnumerateObject())
        {
            var attributePath = blockPath.Length == 0 ? property.Name : $"{blockPath}.{property.Name}";
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var nested in property.Value.EnumerateArray())
                {
                    if (TryGetConstantName(nested, out var name))
                    {
                        AddBlockReferences(nested, attributePath + TerraformKeyPath.FormatKey(name), modulePrefix, references, topLevel: false);
                    }
                }
            }
            else if (!topLevel
                && property.Value.ValueKind == JsonValueKind.Object
                && property.Value.TryGetProperty("references", out var referenceArray)
                && referenceArray.ValueKind == JsonValueKind.Array)
            {
                var ordered = new List<string>();
                foreach (var reference in referenceArray.EnumerateArray())
                {
                    if (TryGetString(reference, out var value))
                    {
                        var normalized = NormalizeReferenceAddress(value, modulePrefix);
                        if (!ordered.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                        {
                            ordered.Add(normalized);
                        }
                    }
                }

                if (ordered.Count > 0)
                {
                    references[attributePath] = ordered;
                }
            }
        }
    }

    /// <summary>
    /// Extracts a block's constant string <c>name</c> expression when present.
    /// </summary>
    /// <param name="block">The nested block JSON object.</param>
    /// <param name="name">The resolved constant name when available.</param>
    /// <returns><c>true</c> when the block has a non-null constant string <c>name</c>; otherwise <c>false</c>.</returns>
    private static bool TryGetConstantName(JsonElement block, out string name)
    {
        name = string.Empty;
        return block.ValueKind == JsonValueKind.Object
            && block.TryGetProperty(BlockNameProperty, out var nameExpression)
            && nameExpression.ValueKind == JsonValueKind.Object
            && nameExpression.TryGetProperty("constant_value", out var constant)
            && constant.ValueKind == JsonValueKind.String
            && TryGetString(constant, out name);
    }
}
