namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Represents a lifecycle action trigger that ties an action invocation to a resource change event.
/// Related feature: docs/features/122-terraform-1-15-support/specification.md.
/// </summary>
public record LifecycleActionTrigger(
    string TriggeringResourceAddress,
    string ActionTriggerEvent,
    int? ActionTriggerBlockIndex = null,
    int? ActionsListIndex = null,
    string? OnFailure = null
);
