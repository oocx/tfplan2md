using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// One field of a build definition block: its label, the values from the masked state, and the path that formats them.
/// </summary>
/// <param name="Label">The label.</param>
/// <param name="Attribute">The attribute name that selects the formatting.</param>
/// <param name="Values">The values: one, or the items of a list.</param>
internal sealed record BlockField(string Label, string Attribute, IReadOnlyList<string> Values);

/// <summary>
/// One instance of a build definition block, such as one repository or one job.
/// </summary>
/// <param name="Title">The heading, such as <c>Repository</c> or <c>Job 2</c>.</param>
/// <param name="Fields">The fields.</param>
/// <param name="Rows">The attribute rows the instance shows in full.</param>
internal sealed record BuildDefinitionBlock(string Title, IReadOnlyList<BlockField> Fields, IReadOnlyList<AttributeChangeModel> Rows);

/// <summary>
/// The triggers, schedules, repository and jobs of a build definition that do not change, or that a create or destroy
/// shows on one side: the blocks the markdown view writes as tables of their own.
/// </summary>
/// <remarks>
/// A changed block stays in the attribute table, which shows only its changed rows. Values come from the masked state,
/// and a value known only after apply from its row.
/// Related features: docs/features/094-build-definition-tables, docs/features/171-html-output/architecture.md (§3.7 step 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Flattens the masked state and joins it with the attribute rows (docs/features/171-html-output/).")]
internal static class BuildDefinitionBlocks
{
    /// <summary>The blocks in the order of the markdown view, with their heading and their field labels in order.</summary>
    private static readonly (string Block, string Title, (string Path, string Label)[] Fields)[] Blocks =
    [
        ("ci_trigger", "CI trigger", [("use_yaml", "Use YAML"), ("override", "Branch filters")]),
        ("pull_request_trigger", "Pull request trigger",
            [("use_yaml", "Use YAML"), ("override", "Branch filters"), ("forks.enabled", "Forks enabled"), ("forks.share_secrets", "Share secrets with forks"), ("comment_required", "Comment requirement")]),
        ("schedules", "Schedule",
            [("branch_filter.include", "Included branches"), ("branch_filter.exclude", "Excluded branches"), ("days_to_build", "Days"), ("start_time", "Start time"), ("time_zone", "Time zone"), ("schedule_only_with_changes", "Only with changes")]),
        ("repository", "Repository",
            [("repo_type", "Type"), ("repo_id", "Repository"), ("branch_name", "Branch"), ("yml_path", "YAML path"), ("report_build_status", "Report status"), ("service_connection_id", "Service connection"), ("github_enterprise_url", "GitHub Enterprise URL")]),
        ("jobs", "Job", [("name", "Name"), ("condition", "Condition"), ("timeout_in_minutes", "Timeout (minutes)")]),
    ];

    /// <summary>
    /// Builds the blocks that a view shows.
    /// </summary>
    /// <param name="change">The build definition.</param>
    /// <returns>The blocks.</returns>
    internal static IReadOnlyList<BuildDefinitionBlock> Create(ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var useBefore = change.Action is TerraformActions.Delete or TerraformActions.Forget;
        var masked = change.MaskedResourceChange("variable")?.Change;
        var state = useBefore ? masked?.Before : masked?.After;
        var blocks = new List<BuildDefinitionBlock>();
        foreach (var (block, title, fields) in Blocks)
        {
            if (!AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, block)
                || ElementState.Navigate(state, block) is not { ValueKind: JsonValueKind.Array } array)
            {
                continue;
            }

            var count = array.GetArrayLength();
            for (var index = 0; index < count; index++)
            {
                var path = $"{block}[{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}]";
                var rows = change.AttributeChanges.Where(row => Belongs(change, row, path, useBefore)).ToList();
                var built = Instance(array[index], fields, rows, path);
                if (built.Count > 0)
                {
                    blocks.Add(new BuildDefinitionBlock(count == 1 ? title : $"{title} {(index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}", built, rows));
                }
            }
        }

        return blocks;
    }

    /// <summary>
    /// Returns whether a row belongs to the block instance at a path, by its flat path or, for a named block (a job),
    /// by its element.
    /// </summary>
    private static bool Belongs(ResourceChangeModel change, AttributeChangeModel row, string path, bool useBefore)
        => row.Name.StartsWith(path + ".", StringComparison.Ordinal)
           || (row.ElementPath is { } element && change.NamedElements.Any(named => named.Path == element
               && (useBefore ? named.BeforeSourcePath : named.AfterSourcePath) == path));

    /// <summary>
    /// Builds the fields of one instance: the known fields in the order of the markdown table, then any other one.
    /// </summary>
    private static List<BlockField> Instance(JsonElement instance, (string Path, string Label)[] known, List<AttributeChangeModel> rows, string path)
    {
        var values = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        Flatten(instance, string.Empty, values);
        foreach (var row in rows)
        {
            var relative = row.ElementPath is null ? row.Name[(path.Length + 1)..] : row.RelativeName;
            if (SensitiveValueTokens.KnownAfterApplyLabel(row.After) is { } after)
            {
                values[relative] = [after];
            }
        }

        if (values.TryGetValue("start_hours", out var hours) && values.TryGetValue("start_minutes", out var minutes)
            && int.TryParse(hours[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var hour)
            && int.TryParse(minutes[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var minute))
        {
            values["start_time"] = [$"{hour:D2}:{minute:D2}"];
            values.Remove("start_hours");
            values.Remove("start_minutes");
        }

        var fields = new List<BlockField>();
        foreach (var (key, label) in known)
        {
            if (values.Remove(key, out var found))
            {
                fields.Add(new BlockField(label, Leaf(key), found));
            }
        }

        fields.AddRange(values.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => new BlockField(entry.Key, Leaf(entry.Key), entry.Value)));
        return fields;

        static string Leaf(string key) => key.Split('.')[^1];
    }

    /// <summary>
    /// Flattens a block to leaf paths without list indices; empty values are left out, as they say nothing.
    /// </summary>
    private static void Flatten(JsonElement node, string path, Dictionary<string, List<string>> values)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in node.EnumerateObject())
                {
                    Flatten(property.Value, path.Length == 0 ? property.Name : path + "." + property.Name, values);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in node.EnumerateArray())
                {
                    Flatten(item, path, values);
                }

                break;
            default:
                if (ElementState.Scalar(node) is { Length: > 0 } text)
                {
                    if (!values.TryGetValue(path, out var list))
                    {
                        values[path] = list = [];
                    }

                    list.Add(text);
                }

                break;
        }
    }
}
