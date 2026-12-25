namespace Oocx.TfPlan2Md.Reporting.Models;

/// <summary>
/// Says how a config value of an action invocation is shown.
/// </summary>
internal enum ActionConfigValueKind
{
    /// <summary>The value as written in the plan.</summary>
    Value,

    /// <summary>A value Terraform marks sensitive, shown as <c>(sensitive)</c>.</summary>
    Sensitive,

    /// <summary>A value known only after apply.</summary>
    Unknown,
}

/// <summary>
/// One property of an action invocation, such as its trigger.
/// </summary>
/// <param name="Name">The property name.</param>
/// <param name="Value">The value.</param>
/// <param name="IsCode">Whether the value is an address or identifier shown as code.</param>
internal sealed record ActionPropertyRow(string Name, string Value, bool IsCode = false)
{
    /// <summary>
    /// Gets a value indicating whether the value is the address of a resource elsewhere in the report, which HTML links to.
    /// </summary>
    internal bool IsResource { get; init; }
}

/// <summary>
/// One config value of an action invocation. A masked or unknown value holds only its placeholder text.
/// </summary>
/// <param name="Key">The flattened config key.</param>
/// <param name="Value">The value, or the placeholder.</param>
/// <param name="Kind">How the value is shown.</param>
internal sealed record ActionConfigRow(string Key, string Value, ActionConfigValueKind Kind);

/// <summary>
/// The details of a Terraform 1.15 action invocation, without markup and with sensitive config values masked.
/// </summary>
/// <param name="Address">The action address.</param>
/// <param name="Type">The action type.</param>
/// <param name="ProviderName">The provider.</param>
/// <param name="Properties">The trigger and deferral properties.</param>
/// <param name="Config">The config values, flattened.</param>
/// <param name="StatusJson">The status and diagnostics as indented JSON, or <c>null</c> when the plan has neither.</param>
/// <remarks>
/// The markdown report shows the same facts. Related feature: docs/features/130-terraform-1-15-support and
/// docs/features/171-html-output/specification.md (§2.4, report frame).
/// </remarks>
internal sealed record ActionInvocationDetails(
    string Address,
    string Type,
    string ProviderName,
    IReadOnlyList<ActionPropertyRow> Properties,
    IReadOnlyList<ActionConfigRow> Config,
    string? StatusJson);
