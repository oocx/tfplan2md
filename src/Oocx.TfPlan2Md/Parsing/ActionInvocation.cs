using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Represents an action invocation in a Terraform 1.14+ plan.
/// Actions can be triggered by resource lifecycle events or invoked explicitly via -invoke flag.
/// Related feature: docs/features/122-terraform-1-15-support/specification.md.
/// </summary>
public record ActionInvocation(
    string Address,
    string Type,
    string Name,
    string ProviderName,
    JsonElement? ConfigValues = null,
    JsonElement? ConfigSensitive = null,
    JsonElement? ConfigUnknown = null,
    LifecycleActionTrigger? LifecycleActionTrigger = null,
    InvokeActionTrigger? InvokeActionTrigger = null,
    JsonElement? Status = null,
    JsonElement? Diagnostics = null
);
