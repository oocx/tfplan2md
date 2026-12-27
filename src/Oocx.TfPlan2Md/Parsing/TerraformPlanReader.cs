using static Oocx.TfPlan2Md.Parsing.JsonTypeNames;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reads the JSON text of a Terraform plan into the plan records.
/// </summary>
/// <remarks>
/// Names are compared without case, and the last value wins when a name is repeated.
/// Related feature: docs/features/170-reduce-binary-size/design.md (JSON binding).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Names every section of a plan with its reader (docs/features/171-html-output/).")]
internal static class TerraformPlanReader
{
    /// <summary>Reads an output change.</summary>
    private static readonly JsonRecordBinding<OutputChange> OutputChangeBinding = new(
        Namespace + "OutputChange", new OutputChange(null!), StringComparer.OrdinalIgnoreCase)
    {
        ["actions"] = static (ref reader, output) => output with { Actions = ResourceChangeReader.ReadActions(ref reader)! },
        ["before"] = static (ref reader, output) => output with { Before = reader.ReadOptionalElement() },
        ["after"] = static (ref reader, output) => output with { After = reader.ReadOptionalElement() },
        ["after_unknown"] = static (ref reader, output) => output with { AfterUnknown = reader.ReadOptionalElement() },
        ["before_sensitive"] = static (ref reader, output) => output with { BeforeSensitive = reader.ReadOptionalElement() },
        ["after_sensitive"] = static (ref reader, output) => output with { AfterSensitive = reader.ReadOptionalElement() },
    };

    /// <summary>Reads the plan itself.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Names every section of a plan with its reader.")]
    private static readonly JsonRecordBinding<TerraformPlan> PlanBinding = new(
        Namespace + "TerraformPlan", new TerraformPlan(null!, null!, null!), StringComparer.OrdinalIgnoreCase)
    {
        ["format_version"] = static (ref reader, plan) => plan with { FormatVersion = reader.ReadString()! },
        ["terraform_version"] = static (ref reader, plan) => plan with { TerraformVersion = reader.ReadString()! },
        ["resource_changes"] = static (ref reader, plan) => plan with { ResourceChanges = ResourceChangeReader.ReadResourceChanges(ref reader)! },
        ["planned_values"] = static (ref reader, plan) => plan with { HasPlannedValues = reader.SkipValue() },
        ["timestamp"] = static (ref reader, plan) => plan with { Timestamp = reader.ReadString() },
        ["configuration"] = static (ref reader, plan) => plan with { Configuration = reader.ReadOptionalElement() },
        ["output_changes"] = static (ref reader, plan) => plan with { OutputChanges = ReadOutputChanges(ref reader) },
        ["action_invocations"] = static (ref reader, plan) => plan with { ActionInvocations = TerraformPlanActionReader.ReadActionInvocations(ref reader) },
        ["deferred_action_invocations"] = static (ref reader, plan) => plan with { DeferredActionInvocations = TerraformPlanActionReader.ReadActionInvocations(ref reader) },
        ["resource_drift"] = static (ref reader, plan) => plan with { ResourceDrift = ResourceChangeReader.ReadResourceChanges(ref reader) },
        ["relevant_attributes"] = static (ref reader, plan) => plan with { RelevantAttributes = TerraformPlanActionReader.ReadRelevantAttributes(ref reader) },
        ["applyable"] = static (ref reader, plan) => plan with { Applyable = reader.ReadBoolean() },
        ["complete"] = static (ref reader, plan) => plan with { Complete = reader.ReadBoolean() },
        ["errored"] = static (ref reader, plan) => plan with { Errored = reader.ReadBoolean() },
        ["variables"] = static (ref reader, plan) => plan with
        {
            Variables = reader.ReadMap(Map + "[" + StringType + "," + ElementType + "]", static (ref element) => element.ReadElement()),
        },
        ["checks"] = static (ref reader, plan) => plan with { Checks = CheckResultReader.ReadChecks(ref reader) },
        ["prior_state"] = static (ref reader, plan) => plan with { PriorState = reader.ReadOptionalElement() },
    };

    /// <summary>
    /// Reads a plan.
    /// </summary>
    /// <param name="json">The UTF-8 text without a byte order mark.</param>
    /// <returns>The plan, or <c>null</c> when the document is a JSON <c>null</c>.</returns>
    /// <exception cref="System.Text.Json.JsonException">The text is not valid JSON, or a value has the wrong type.</exception>
    internal static TerraformPlan? Read(ReadOnlySpan<byte> json)
        => JsonBindingReader.ReadDocument(json, static (ref reader) => reader.ReadRecord(PlanBinding));

    /// <summary>Reads the output changes by output name.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The changes, or <c>null</c> for a JSON <c>null</c>.</returns>
    private static Dictionary<string, OutputChange>? ReadOutputChanges(ref JsonBindingReader reader)
        => reader.ReadMap(Map + "[" + StringType + "," + Namespace + "OutputChange]", static (ref element) => element.ReadRecord(OutputChangeBinding)!);
}
