using System.Globalization;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Builds the details of an action invocation with the rules of the markdown report: the same properties, the same
/// flattened config with sensitive and unknown values replaced, and the same status JSON.
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/specification.md (§2.4, Terraform 1.15 actions).</remarks>
internal static class ActionInvocationDetailsFactory
{
    /// <summary>
    /// Builds the details.
    /// </summary>
    /// <param name="invocation">The parsed invocation.</param>
    /// <param name="isDeferred">Whether the invocation runs on a later apply.</param>
    /// <param name="showSensitive">Whether sensitive config values are shown.</param>
    /// <returns>The details.</returns>
    internal static ActionInvocationDetails Build(ActionInvocation invocation, bool isDeferred, bool showSensitive)
        => new(
            invocation.Address,
            invocation.Type,
            invocation.ProviderName,
            Properties(invocation, isDeferred),
            Config(invocation, showSensitive),
            ActionStatusJson.Write(invocation));

    /// <summary>
    /// Returns the trigger and deferral properties.
    /// </summary>
    /// <param name="invocation">The invocation.</param>
    /// <param name="isDeferred">Whether the invocation is deferred.</param>
    /// <returns>The properties.</returns>
    private static List<ActionPropertyRow> Properties(ActionInvocation invocation, bool isDeferred)
    {
        var rows = new List<ActionPropertyRow>();
        if (invocation.LifecycleActionTrigger is { } trigger)
        {
            rows.Add(new ActionPropertyRow("Trigger", trigger.ActionTriggerEvent ?? "(lifecycle)"));
            if (trigger.TriggeringResourceAddress is { Length: > 0 } address)
            {
                rows.Add(new ActionPropertyRow("Triggered by", address, IsCode: true));
            }

            if (ActionFailureText.For(trigger.OnFailure) is { } effect)
            {
                rows.Add(new ActionPropertyRow("If it fails", effect));
            }

            if (trigger.ActionTriggerBlockIndex is { } blockIndex)
            {
                rows.Add(new ActionPropertyRow("Action block index", blockIndex.ToString(CultureInfo.InvariantCulture)));
            }

            if (trigger.ActionsListIndex is { } listIndex)
            {
                rows.Add(new ActionPropertyRow("Actions list index", listIndex.ToString(CultureInfo.InvariantCulture)));
            }
        }
        else if (invocation.InvokeActionTrigger is { } invoke)
        {
            rows.Add(new ActionPropertyRow("Trigger", "invoke"));
            if (invoke.CallingResourceAddress is { Length: > 0 } caller)
            {
                rows.Add(new ActionPropertyRow("Called for", caller, IsCode: true) { IsResource = true });
            }
        }

        if (isDeferred)
        {
            rows.Add(new ActionPropertyRow("Deferred", "Yes"));
        }

        return rows;
    }

    /// <summary>
    /// Returns the flattened config values; a sensitive value holds only <c>(sensitive)</c>.
    /// </summary>
    /// <param name="invocation">The invocation.</param>
    /// <param name="showSensitive">Whether sensitive values are shown.</param>
    /// <returns>The config rows.</returns>
    private static List<ActionConfigRow> Config(ActionInvocation invocation, bool showSensitive)
    {
        var rows = new List<ActionConfigRow>();
        if (invocation.ConfigValues is not { } config)
        {
            return rows;
        }

        var sensitive = invocation.ConfigSensitive is { } sensitiveElement ? JsonFlattener.ConvertToFlatDictionary(sensitiveElement) : [];
        var unknown = invocation.ConfigUnknown is { } unknownElement ? JsonFlattener.ConvertToFlatDictionary(unknownElement) : [];
        var noSensitive = new Dictionary<string, string?>();
        foreach (var (key, value) in JsonFlattener.ConvertToFlatDictionary(config))
        {
            if (unknown.TryGetValue(key, out var isUnknown) && isUnknown == "true")
            {
                rows.Add(new ActionConfigRow(key, "(known after apply)", ActionConfigValueKind.Unknown));
            }
            else if (!showSensitive && SensitivityHelper.IsSensitiveAttribute(key, sensitive, noSensitive))
            {
                rows.Add(new ActionConfigRow(key, "(sensitive)", ActionConfigValueKind.Sensitive));
            }
            else
            {
                rows.Add(new ActionConfigRow(key, value ?? string.Empty, ActionConfigValueKind.Value));
            }
        }

        return rows;
    }
}
