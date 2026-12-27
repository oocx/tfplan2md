using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Links;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// Follows the references of an attribute through module inputs, module outputs and <c>for_each</c> to the resources
/// whose values it uses.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the configuration with the resources of the plan (docs/features/171-html-output/).")]
internal sealed class ReferenceTracer
{
    /// <summary>The start of a module address and of a reference to a module output.</summary>
    private const string ModuleSegment = "module";

    /// <summary>The root module of the configuration.</summary>
    private readonly ConfigurationModule _root;

    /// <summary>The instances of each resource, by module instance and address without the resource's own index.</summary>
    private readonly Dictionary<(string Module, string Address), List<ResourceChangeModel>> _instances = [];

    /// <summary>The module instances of the plan, by their address without the last index.</summary>
    private readonly Dictionary<string, SortedSet<string>> _moduleInstances = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="ReferenceTracer"/> class.
    /// </summary>
    /// <param name="root">The root module of the configuration.</param>
    /// <param name="resources">Every resource of the plan.</param>
    internal ReferenceTracer(ConfigurationModule root, IEnumerable<ResourceChangeModel> resources)
    {
        _root = root;
        foreach (var resource in resources.Where(resource => resource.Deposed is null))
        {
            var module = resource.ModuleAddress ?? string.Empty;
            var key = (module, WithoutIndex(resource.ModuleRelativeAddress));
            if (!_instances.TryGetValue(key, out var instances))
            {
                _instances[key] = instances = [];
            }

            instances.Add(resource);
            AddModuleInstances(module);
        }
    }

    /// <summary>
    /// Returns the configuration of a resource.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <returns>The configuration, or <c>null</c>.</returns>
    internal ConfigurationBlock? Configuration(ResourceChangeModel resource)
        => ModuleAt(resource.ModuleAddress ?? string.Empty)?.Resources.GetValueOrDefault(WithoutIndex(resource.ModuleRelativeAddress));

    /// <summary>
    /// Follows the references of an attribute.
    /// </summary>
    /// <param name="resource">The resource that has the attribute.</param>
    /// <param name="block">Its configuration.</param>
    /// <param name="expression">The expression of the attribute.</param>
    /// <returns>Where its value can come from.</returns>
    internal ReferenceTrace Trace(ResourceChangeModel resource, ConfigurationBlock block, ConfigurationExpression expression)
    {
        var trace = new ReferenceTrace { IsPart = expression.IsPart };
        Follow(trace, resource.ModuleAddress ?? string.Empty, block, expression.References, []);
        return trace;
    }

    /// <summary>
    /// Returns an address without its own index: <c>a.b["x"]</c> becomes <c>a.b</c>.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The address; an index of a module in it stays.</returns>
    internal static string WithoutIndex(string address)
        => TerraformResourceAddressFormatter.GetFinalResourceInstanceSuffix(address) is { Length: > 0 } suffix ? address[..^suffix.Length] : address;

    /// <summary>
    /// Follows a list of references.
    /// </summary>
    /// <param name="trace">The result.</param>
    /// <param name="module">The module instance in which the references are written.</param>
    /// <param name="block">The resource or module call that has them, for <c>each.value</c>; <c>null</c> for an output.</param>
    /// <param name="references">The references.</param>
    /// <param name="visited">The references already followed, so a configuration with a circle ends.</param>
    private void Follow(ReferenceTrace trace, string module, ConfigurationBlock? block, IEnumerable<string> references, HashSet<(string Module, ConfigurationBlock? Block, string Reference)> visited)
    {
        foreach (var reference in references.Where(reference => visited.Add((module, block, reference))))
        {
            var segments = TerraformReference.Segments(reference);
            switch (segments[0])
            {
                case "var":
                    FollowInput(trace, module, segments, visited);
                    break;
                case ModuleSegment:
                    FollowOutput(trace, module, reference, segments, visited);
                    break;
                case "each" when segments.Count > 1 && Name(segments[1]) == "value":
                    trace.IsPart = true;
                    trace.IsIndirect = true;
                    Follow(trace, module, block, block?.ForEach ?? [], visited);
                    break;

                // Known when the plan is made: Terraform refuses an unknown count or an unknown for_each key.
                case "each" or "count" or "path" or "terraform" or "self":
                    break;
                case "local" or "ephemeral":
                    trace.Unresolved.Add(reference);
                    break;
                default:
                    AddResource(trace, module, segments);
                    break;
            }
        }
    }

    /// <summary>
    /// Follows a module input to the module call. The inputs of the root module are known.
    /// </summary>
    /// <param name="trace">The result.</param>
    /// <param name="module">The module instance that has the input.</param>
    /// <param name="segments">The reference, such as <c>var.subnet_id</c>.</param>
    /// <param name="visited">The references already followed.</param>
    private void FollowInput(ReferenceTrace trace, string module, List<string> segments, HashSet<(string Module, ConfigurationBlock? Block, string Reference)> visited)
    {
        if (module.Length == 0 || segments.Count < 2)
        {
            return;
        }

        var path = TerraformReference.Segments(module);
        var parent = string.Join('.', path.Take(path.Count - 2));
        var name = Name(segments[1]);
        trace.IsIndirect = true;
        trace.IsPart |= segments.Count > 2 || name.Length < segments[1].Length;
        if (ModuleAt(parent)?.Calls.TryGetValue(Name(path[^1]), out var call) == true)
        {
            // An input without an expression has its default, which is known.
            Follow(trace, parent, call.Block, ConfigurationExpression.ReferencesOf(ConfigurationExpression.Property(call.Block.Expressions, name)), visited);
        }
        else
        {
            trace.Unresolved.Add(string.Join('.', segments));
        }
    }

    /// <summary>
    /// Follows a module output to its expression inside the module.
    /// </summary>
    /// <param name="trace">The result.</param>
    /// <param name="module">The module instance that uses the output.</param>
    /// <param name="reference">The reference, such as <c>module.network.subnet_id</c>.</param>
    /// <param name="segments">Its segments.</param>
    /// <param name="visited">The references already followed.</param>
    private void FollowOutput(ReferenceTrace trace, string module, string reference, List<string> segments, HashSet<(string Module, ConfigurationBlock? Block, string Reference)> visited)
    {
        var name = segments.Count < 2 ? string.Empty : Name(segments[1]);
        var address = Join(module, ModuleSegment + "." + name);
        if (segments.Count < 3 || ModuleAt(address)?.Outputs.TryGetValue(Name(segments[2]), out var output) != true)
        {
            // Terraform names no output when the instance of the module is an expression, as in module.a[each.key].id.
            trace.Unresolved.Add(reference);
            return;
        }

        trace.IsIndirect = true;
        trace.IsPart |= segments.Count > 3 || Name(segments[2]).Length < segments[2].Length;
        var instances = name.Length < segments[1].Length ? [Join(module, ModuleSegment + "." + segments[1])] : _moduleInstances.GetValueOrDefault(address) ?? [];
        foreach (var instance in instances)
        {
            Follow(trace, instance, block: null, output!, visited);
        }
    }

    /// <summary>
    /// Adds the instances of a resource whose referenced value is known only after apply.
    /// </summary>
    /// <param name="trace">The result.</param>
    /// <param name="module">The module instance that has the reference.</param>
    /// <param name="segments">The reference, such as <c>azurerm_subnet.app[0].id</c>.</param>
    private void AddResource(ReferenceTrace trace, string module, List<string> segments)
    {
        var length = segments[0] == "data" ? 3 : 2;
        if (segments.Count < length)
        {
            trace.Unresolved.Add(string.Join('.', segments));
            return;
        }

        var address = string.Join('.', segments.Take(length));
        var key = WithoutIndex(address);
        foreach (var instance in _instances.GetValueOrDefault((module, key)) ?? [])
        {
            if ((key.Length == address.Length || instance.ModuleRelativeAddress == address) && PlannedUnknown.Has(instance, segments.Skip(length)))
            {
                var source = Join(string.Join('.', TerraformReference.Segments(module).Select(Name)), key);
                if (!trace.Sources.TryGetValue(source, out var found))
                {
                    trace.Sources[source] = found = [];
                }

                trace.Values++;
                if (!found.Contains(instance))
                {
                    found.Add(instance);
                }
            }
        }
    }

    /// <summary>
    /// Returns the configuration of a module instance.
    /// </summary>
    /// <param name="address">The address, empty for the root module.</param>
    /// <returns>The module, or <c>null</c>.</returns>
    private ConfigurationModule? ModuleAt(string address)
    {
        var module = (ConfigurationModule?)_root;
        if (address.Length == 0)
        {
            return module;
        }

        var segments = TerraformReference.Segments(address);
        for (var index = 1; index < segments.Count && module is not null; index += 2)
        {
            module = module.Calls.GetValueOrDefault(Name(segments[index])).Module;
        }

        return module;
    }

    /// <summary>
    /// Registers a module instance and the ones around it.
    /// </summary>
    /// <param name="module">The address of the instance.</param>
    private void AddModuleInstances(string module)
    {
        var segments = module.Length == 0 ? [] : TerraformReference.Segments(module);
        for (var count = 2; count <= segments.Count; count += 2)
        {
            var instance = string.Join('.', segments.Take(count));
            var address = Join(string.Join('.', segments.Take(count - 2)), ModuleSegment + "." + Name(segments[count - 1]));
            if (!_moduleInstances.TryGetValue(address, out var instances))
            {
                _moduleInstances[address] = instances = new SortedSet<string>(StringComparer.Ordinal);
            }

            instances.Add(instance);
        }
    }

    /// <summary>
    /// Returns a segment without its index.
    /// </summary>
    /// <param name="segment">The segment, such as <c>app["x"]</c>.</param>
    /// <returns>The name.</returns>
    private static string Name(string segment) => segment.Split('[')[0];

    /// <summary>
    /// Joins a module address and an address inside it.
    /// </summary>
    /// <param name="module">The module, empty for the root module.</param>
    /// <param name="address">The address.</param>
    /// <returns>The whole address.</returns>
    private static string Join(string module, string address) => module.Length == 0 ? address : module + "." + address;
}
