using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Represents a Terraform plan JSON structure.
/// </summary>
public record TerraformPlan(
    string FormatVersion,
    string TerraformVersion,
    IReadOnlyList<ResourceChange> ResourceChanges,
    string? Timestamp = null,
    JsonElement? Configuration = null,
    IReadOnlyDictionary<string, OutputChange>? OutputChanges = null,
    IReadOnlyList<ActionInvocation>? ActionInvocations = null,
    IReadOnlyList<ActionInvocation>? DeferredActionInvocations = null,
    IReadOnlyList<ResourceChange>? ResourceDrift = null,
    IReadOnlyList<RelevantAttribute>? RelevantAttributes = null,
    bool? Applyable = null,
    bool? Complete = null,
    bool? Errored = null,
    IReadOnlyDictionary<string, JsonElement>? Variables = null,
    JsonElement? PriorState = null,
    IReadOnlyList<CheckResult>? Checks = null
)
{
    /// <summary>
    /// Gets a value indicating whether the JSON has a <c>planned_values</c> section. Every plan has one, so it tells a
    /// plan from other JSON. The section itself is not needed.
    /// Related feature: docs/features/170-reduce-binary-size/specification.md (Input without resource_changes).
    /// </summary>
    internal bool HasPlannedValues { get; init; }
}

/// <summary>
/// Represents a resource change in the Terraform plan.
/// </summary>
public record ResourceChange(
    string Address,
    string? ModuleAddress,
    string Mode,
    string Type,
    string Name,
    string ProviderName,
    Change Change,
    string? ActionReason = null,
    string? PreviousAddress = null,
    string? Deposed = null,
    JsonElement? Index = null
);

/// <summary>
/// Represents the change details for a resource.
/// </summary>
public record Change
{
    /// <summary>
    /// Gets the the ordered list of actions applied to the resource.
    /// Related feature: docs/spec.md.
    /// </summary>
    public IReadOnlyList<string> Actions { get; init; }

    /// <summary>
    /// Gets the optional state before the change.
    /// Related feature: docs/spec.md.
    /// </summary>
    public object? Before { get; init; }

    /// <summary>
    /// Gets the optional state after the change.
    /// Related feature: docs/spec.md.
    /// </summary>
    public object? After { get; init; }

    /// <summary>
    /// Gets the Attributes with unknown values after the change.
    /// Related feature: docs/spec.md.
    /// </summary>
    public object? AfterUnknown { get; init; }

    /// <summary>
    /// Gets the Sensitive values before the change.
    /// Related feature: docs/spec.md.
    /// </summary>
    public object? BeforeSensitive { get; init; }

    /// <summary>
    /// Gets the Sensitive values after the change.
    /// Related feature: docs/spec.md.
    /// </summary>
    public object? AfterSensitive { get; init; }

    /// <summary>
    /// Gets the Paths that require replacement due to the change.
    /// Related feature: docs/spec.md.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<object>>? ReplacePaths { get; init; }

    /// <summary>
    /// Gets the import metadata when a resource is being imported.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public Importing? Importing { get; init; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Change"/> class with all values.
    /// Related feature: docs/spec.md.
    /// </summary>
    /// <param name="actions">The ordered list of actions applied to the resource.</param>
    /// <param name="before">Optional state before the change.</param>
    /// <param name="after">Optional state after the change.</param>
    /// <param name="afterUnknown">Attributes with unknown values after the change.</param>
    /// <param name="beforeSensitive">Sensitive values before the change.</param>
    /// <param name="afterSensitive">Sensitive values after the change.</param>
    /// <param name="replacePaths">Paths that require replacement due to the change.</param>
    /// <param name="importing">Import metadata for resources managed via import blocks.</param>
    public Change(
        IReadOnlyList<string> actions,
        object? before,
        object? after,
        object? afterUnknown,
        object? beforeSensitive,
        object? afterSensitive,
        IReadOnlyList<IReadOnlyList<object>>? replacePaths = null,
        Importing? importing = null)
    {
        Actions = actions;
        Before = before;
        After = after;
        AfterUnknown = afterUnknown;
        BeforeSensitive = beforeSensitive;
        AfterSensitive = afterSensitive;
        ReplacePaths = replacePaths;
        Importing = importing;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Change"/> class with only actions specified.
    /// Related feature: docs/spec.md.
    /// </summary>
    /// <param name="actions">The ordered list of actions applied to the resource.</param>
    public Change(IReadOnlyList<string> actions)
        : this(actions, null, null, null, null, null, null, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Change"/> class with before/after state.
    /// Related feature: docs/spec.md.
    /// </summary>
    /// <param name="actions">The ordered list of actions applied to the resource.</param>
    /// <param name="before">Optional state before the change.</param>
    /// <param name="after">Optional state after the change.</param>
    public Change(IReadOnlyList<string> actions, object? before, object? after)
        : this(actions, before, after, null, null, null, null, null)
    {
    }
}

/// <summary>
/// Represents import metadata for a resource change.
/// </summary>
public record Importing
{
    /// <summary>
    /// Gets the import identifier used by Terraform.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public string? Id { get; init; }

    /// <summary>
    /// Gets the optional structured resource identity payload emitted for identity-based imports.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    public JsonElement? Identity { get; init; }

    /// <summary>
    /// Gets a value indicating whether Terraform deferred import resolution because the target identity or ID is unknown until apply.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    public bool? Unknown { get; init; }
}

/// <summary>
/// Represents an output value change in the Terraform plan.
/// Related feature: docs/features/097-terraform-outputs/specification.md.
/// </summary>
public record OutputChange
{
    /// <summary>
    /// Gets the ordered list of actions applied to the output.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public IReadOnlyList<string> Actions { get; init; }

    /// <summary>
    /// Gets the optional value before the change.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public object? Before { get; init; }

    /// <summary>
    /// Gets the optional value after the change.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public object? After { get; init; }

    /// <summary>
    /// Gets a value indicating whether the value is unknown/computed after the change.
    /// This may be a plain boolean (<c>true</c>/<c>false</c>) or an object (<c>{}</c>) in Terraform plan JSON.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public object? AfterUnknown { get; init; }

    /// <summary>
    /// Gets whether the value was sensitive before the change.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public object? BeforeSensitive { get; init; }

    /// <summary>
    /// Gets whether the value is sensitive after the change.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    public object? AfterSensitive { get; init; }

    /// <summary>
    /// Initializes a new instance of the <see cref="OutputChange"/> class.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    /// <param name="actions">The ordered list of actions applied to the output.</param>
    /// <param name="before">Optional value before the change.</param>
    /// <param name="after">Optional value after the change.</param>
    /// <param name="afterUnknown">Whether the value is unknown/computed after the change. May be a boolean or object.</param>
    /// <param name="beforeSensitive">Whether the value was sensitive before the change.</param>
    /// <param name="afterSensitive">Whether the value is sensitive after the change.</param>
    public OutputChange(
        IReadOnlyList<string> actions,
        object? before = null,
        object? after = null,
        object? afterUnknown = null,
        object? beforeSensitive = null,
        object? afterSensitive = null)
    {
        Actions = actions;
        Before = before;
        After = after;
        AfterUnknown = afterUnknown;
        BeforeSensitive = beforeSensitive;
        AfterSensitive = afterSensitive;
    }
}
