using static Oocx.TfPlan2Md.Parsing.JsonTypeNames;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reads the plan sections about actions and relevant attributes for <see cref="TerraformPlanReader"/>.
/// Related feature: docs/features/122-terraform-1-15-support/specification.md.
/// </summary>
internal static class TerraformPlanActionReader
{
    /// <summary>Reads the trigger of an action that a resource change starts.</summary>
    private static readonly JsonRecordBinding<LifecycleActionTrigger> LifecycleTriggerBinding = new(
        Namespace + "LifecycleActionTrigger", new LifecycleActionTrigger(null!, null!), StringComparer.OrdinalIgnoreCase)
    {
        ["triggering_resource_address"] = static (ref reader, trigger) => trigger with { TriggeringResourceAddress = reader.ReadString()! },
        ["action_trigger_event"] = static (ref reader, trigger) => trigger with { ActionTriggerEvent = reader.ReadString()! },
        ["action_trigger_block_index"] = static (ref reader, trigger) => trigger with { ActionTriggerBlockIndex = reader.ReadInt32() },
        ["actions_list_index"] = static (ref reader, trigger) => trigger with { ActionsListIndex = reader.ReadInt32() },
        ["on_failure"] = static (ref reader, trigger) => trigger with { OnFailure = reader.ReadString() },
    };

    /// <summary>Reads the trigger of an action that the command line starts.</summary>
    private static readonly JsonRecordBinding<InvokeActionTrigger> InvokeTriggerBinding = new(
        Namespace + "InvokeActionTrigger", new InvokeActionTrigger(), StringComparer.OrdinalIgnoreCase)
    {
        ["reason"] = static (ref reader, trigger) => trigger with { Reason = reader.ReadString() },
        ["calling_resource_address"] = static (ref reader, trigger) => trigger with { CallingResourceAddress = reader.ReadString() },
    };

    /// <summary>Reads an action invocation.</summary>
    private static readonly JsonRecordBinding<ActionInvocation> ActionInvocationBinding = new(
        Namespace + "ActionInvocation", new ActionInvocation(null!, null!, null!, null!), StringComparer.OrdinalIgnoreCase)
    {
        ["address"] = static (ref reader, action) => action with { Address = reader.ReadString()! },
        ["type"] = static (ref reader, action) => action with { Type = reader.ReadString()! },
        ["name"] = static (ref reader, action) => action with { Name = reader.ReadString()! },
        ["provider_name"] = static (ref reader, action) => action with { ProviderName = reader.ReadString()! },
        ["config_values"] = static (ref reader, action) => action with { ConfigValues = reader.ReadOptionalElement() },
        ["config_sensitive"] = static (ref reader, action) => action with { ConfigSensitive = reader.ReadOptionalElement() },
        ["config_unknown"] = static (ref reader, action) => action with { ConfigUnknown = reader.ReadOptionalElement() },
        ["lifecycle_action_trigger"] = static (ref reader, action) => action with { LifecycleActionTrigger = reader.ReadRecord(LifecycleTriggerBinding) },
        ["invoke_action_trigger"] = static (ref reader, action) => action with { InvokeActionTrigger = reader.ReadRecord(InvokeTriggerBinding) },
        ["status"] = static (ref reader, action) => action with { Status = reader.ReadOptionalElement() },
        ["diagnostics"] = static (ref reader, action) => action with { Diagnostics = reader.ReadOptionalElement() },
    };

    /// <summary>Reads a relevant attribute.</summary>
    private static readonly JsonRecordBinding<RelevantAttribute> RelevantAttributeBinding = new(
        Namespace + "RelevantAttribute", new RelevantAttribute(null!, null!), StringComparer.OrdinalIgnoreCase)
    {
        ["resource"] = static (ref reader, attribute) => attribute with { Resource = reader.ReadString()! },
        ["attribute"] = static (ref reader, attribute) => attribute with { Attribute = AttributePathReader.ReadPath(ref reader)! },
    };

    /// <summary>Reads a list of action invocations.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The list, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static List<ActionInvocation>? ReadActionInvocations(ref JsonBindingReader reader)
        => reader.ReadList(List + "[" + Namespace + "ActionInvocation]", static (ref element) => element.ReadRecord(ActionInvocationBinding)!);

    /// <summary>Reads the attributes that influenced other resources.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The list, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static List<RelevantAttribute>? ReadRelevantAttributes(ref JsonBindingReader reader)
        => reader.ReadList(List + "[" + Namespace + "RelevantAttribute]", static (ref element) => element.ReadRecord(RelevantAttributeBinding)!);
}
