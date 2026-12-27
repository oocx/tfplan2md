using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// The references of one module of the plan's <c>configuration</c>: what its resources, module calls and outputs refer to.
/// </summary>
/// <remarks>
/// Constants are never read, because the configuration has no marks for sensitive values. Data of an unexpected kind is
/// left out. Terraform leaves out the content of <c>locals</c>, <c>dynamic</c> blocks and the targets of
/// <c>replace_triggered_by</c>.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal sealed class ConfigurationModule
{
    /// <summary>Gets the resources and data sources by address without module, such as <c>azurerm_subnet.app</c>.</summary>
    internal Dictionary<string, ConfigurationBlock> Resources { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the module calls by name.</summary>
    internal Dictionary<string, (ConfigurationBlock Block, ConfigurationModule Module)> Calls { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the references of each output.</summary>
    internal Dictionary<string, IReadOnlyList<string>> Outputs { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the root module.
    /// </summary>
    /// <param name="configuration">The <c>configuration</c> of the plan.</param>
    /// <returns>The module; empty if the plan has none.</returns>
    internal static ConfigurationModule Read(JsonElement? configuration)
        => ReadModule(ConfigurationExpression.Property(configuration, "root_module"));

    /// <summary>
    /// Reads a module with the modules it calls.
    /// </summary>
    /// <param name="json">The JSON object of the module.</param>
    /// <returns>Its references.</returns>
    private static ConfigurationModule ReadModule(JsonElement? json)
    {
        var module = new ConfigurationModule();
        if (ConfigurationExpression.Property(json, "resources") is { ValueKind: JsonValueKind.Array } resources)
        {
            foreach (var resource in resources.EnumerateArray())
            {
                if (ConfigurationExpression.Property(resource, "address") is { ValueKind: JsonValueKind.String } address)
                {
                    module.Resources.TryAdd(address.GetString()!, ReadBlock(resource));
                }
            }
        }

        foreach (var call in ConfigurationExpression.Properties(ConfigurationExpression.Property(json, "module_calls")))
        {
            module.Calls.TryAdd(call.Name, (ReadBlock(call.Value), ReadModule(ConfigurationExpression.Property(call.Value, "module"))));
        }

        foreach (var output in ConfigurationExpression.Properties(ConfigurationExpression.Property(json, "outputs")))
        {
            module.Outputs.TryAdd(output.Name, ConfigurationExpression.ReferencesOf(ConfigurationExpression.Property(output.Value, "expression")));
        }

        return module;
    }

    /// <summary>
    /// Reads a resource or a module call.
    /// </summary>
    /// <param name="json">The JSON object of the resource or the call.</param>
    /// <returns>Its expressions and the references of its <c>for_each</c>.</returns>
    private static ConfigurationBlock ReadBlock(JsonElement json)
        => new(ConfigurationExpression.Property(json, "expressions"), ConfigurationExpression.ReferencesOf(ConfigurationExpression.Property(json, "for_each_expression")));
}

/// <summary>
/// A resource or a module call of the configuration.
/// </summary>
/// <param name="expressions">Its <c>expressions</c>, or <c>null</c>.</param>
/// <param name="forEach">The references of its <c>for_each</c>, which <c>each.value</c> stands for.</param>
internal sealed class ConfigurationBlock(JsonElement? expressions, IReadOnlyList<string> forEach)
{
    /// <summary>Gets the <c>expressions</c>, or <c>null</c>.</summary>
    internal JsonElement? Expressions { get; } = expressions;

    /// <summary>Gets the references of the <c>for_each</c>.</summary>
    internal IReadOnlyList<string> ForEach { get; } = forEach;
}
