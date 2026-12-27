using static Oocx.TfPlan2Md.Parsing.JsonTypeNames;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reads resource changes for <see cref="TerraformPlanReader"/>.
/// Related feature: docs/features/170-reduce-binary-size/design.md (JSON binding).
/// </summary>
internal static class ResourceChangeReader
{
    /// <summary>The type name in the message for a list of resource changes.</summary>
    private const string ResourceChangesType = List + "[" + Namespace + "ResourceChange]";

    /// <summary>Reads an import.</summary>
    private static readonly JsonRecordBinding<Importing> ImportingBinding = new(Namespace + "Importing", new Importing(), StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = static (ref reader, importing) => importing with { Id = reader.ReadString() },
        ["identity"] = static (ref reader, importing) => importing with { Identity = reader.ReadOptionalElement() },
        ["unknown"] = static (ref reader, importing) => importing with { Unknown = reader.ReadBoolean() },
    };

    /// <summary>Reads the change of a resource.</summary>
    private static readonly JsonRecordBinding<Change> ChangeBinding = new(Namespace + "Change", new Change(null!), StringComparer.OrdinalIgnoreCase)
    {
        ["actions"] = static (ref reader, change) => change with { Actions = ReadActions(ref reader)! },
        ["before"] = static (ref reader, change) => change with { Before = reader.ReadOptionalElement() },
        ["after"] = static (ref reader, change) => change with { After = reader.ReadOptionalElement() },
        ["after_unknown"] = static (ref reader, change) => change with { AfterUnknown = reader.ReadOptionalElement() },
        ["before_sensitive"] = static (ref reader, change) => change with { BeforeSensitive = reader.ReadOptionalElement() },
        ["after_sensitive"] = static (ref reader, change) => change with { AfterSensitive = reader.ReadOptionalElement() },
        ["replace_paths"] = static (ref reader, change) => change with { ReplacePaths = AttributePathReader.ReadPaths(ref reader) },
        ["importing"] = static (ref reader, change) => change with { Importing = reader.ReadRecord(ImportingBinding) },
    };

    /// <summary>Reads a resource change.</summary>
    private static readonly JsonRecordBinding<ResourceChange> ResourceChangeBinding = new(
        Namespace + "ResourceChange", new ResourceChange(null!, null, null!, null!, null!, null!, null!), StringComparer.OrdinalIgnoreCase)
    {
        ["address"] = static (ref reader, resource) => resource with { Address = reader.ReadString()! },
        ["module_address"] = static (ref reader, resource) => resource with { ModuleAddress = reader.ReadString() },
        ["mode"] = static (ref reader, resource) => resource with { Mode = reader.ReadString()! },
        ["type"] = static (ref reader, resource) => resource with { Type = reader.ReadString()! },
        ["name"] = static (ref reader, resource) => resource with { Name = reader.ReadString()! },
        ["provider_name"] = static (ref reader, resource) => resource with { ProviderName = reader.ReadString()! },
        ["change"] = static (ref reader, resource) => resource with { Change = reader.ReadRecord(ChangeBinding)! },
        ["action_reason"] = static (ref reader, resource) => resource with { ActionReason = reader.ReadString() },
        ["previous_address"] = static (ref reader, resource) => resource with { PreviousAddress = reader.ReadString() },
        ["index"] = static (ref reader, resource) => resource with { Index = reader.ReadOptionalElement() },
        ["deposed"] = static (ref reader, resource) => resource with { Deposed = reader.ReadString() },
    };

    /// <summary>Reads a list of resource changes.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The list, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static List<ResourceChange>? ReadResourceChanges(ref JsonBindingReader reader)
        => reader.ReadList(ResourceChangesType, static (ref element) => element.ReadRecord(ResourceChangeBinding)!);

    /// <summary>Reads the action names of a change.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The names, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static List<string>? ReadActions(ref JsonBindingReader reader)
        => reader.ReadList(List + "[" + StringType + "]", static (ref element) => element.ReadString()!);
}
