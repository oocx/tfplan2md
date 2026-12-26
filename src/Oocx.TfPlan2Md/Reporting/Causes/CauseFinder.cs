using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// Finds why a resource is replaced, and which changed attributes of a resource get their new value from a replaced or
/// added resource.
/// </summary>
/// <param name="tracer">Follows the references of the configuration.</param>
/// <remarks>
/// A cause counts only if the plan proves it. Otherwise the finding has a text that says what the plan does not name.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins replacement paths, unknown values and references (docs/features/171-html-output/).")]
internal sealed class CauseFinder(ReferenceTracer tracer)
{
    /// <summary>
    /// Finds the causes of a replacement or a change.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>What the plan says.</returns>
    internal CauseFinding Find(ResourceChangeModel change)
    {
        var finding = new CauseFinding();
        var block = tracer.Configuration(change);
        if (change.Action == TerraformActions.Update)
        {
            foreach (var path in PlannedUnknown.Paths(change))
            {
                FindSource(finding, change, block, path, ReplacePathText.Format(ReplacePathText.Visible(change, path)));
            }

            // Why a changed resource gets some other new value is not part of a chain.
            if (!finding.HasGap)
            {
                finding.Texts.Clear();
            }

            return finding;
        }

        foreach (var path in change.ReplacePaths ?? [])
        {
            var name = ReplacePathText.Format(ReplacePathText.Visible(change, path));
            if (name.Length == 0)
            {
                continue;
            }

            if (PlannedUnknown.Count(change, path) == 0)
            {
                AddEdit(finding, change, name);
            }
            else
            {
                FindSource(finding, change, block, path, name);
            }
        }

        // A source that is read during apply or changed in place is named, but not why it has a new value.
        finding.HasGap |= finding.Texts.Count > 0;
        AddReason(finding, change);
        return finding;
    }

    /// <summary>
    /// Tells whether a resource gets a new object, so that others that refer to it get new values.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns><c>true</c> if it is replaced or added.</returns>
    internal static bool IsNew(ResourceChangeModel change) => IsReplaced(change) || change.Action == TerraformActions.Create;

    /// <summary>
    /// Tells whether a resource is replaced.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns><c>true</c> for both kinds of replacement.</returns>
    internal static bool IsReplaced(ResourceChangeModel change) => change.Action is TerraformActions.Replace or TerraformActions.ReplaceKeep;

    /// <summary>
    /// Adds the reason that is no attribute.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="change">The replaced resource.</param>
    private static void AddReason(CauseFinding finding, ResourceChangeModel change)
    {
        switch (change.ResourceChange?.ActionReason)
        {
            case "replace_by_triggers":
                finding.HasGap = true;
                finding.AddText("Because of ", "replace_triggered_by", ". The plan does not name the resource.");
                break;
            case "replace_because_tainted":
                finding.AddText("The resource is tainted.");
                break;
            case "replace_by_request":
                finding.AddText("Replaced on request (", "-replace", ").");
                break;
            default:
                if (finding is { Edits.Count: 0, Causes.Count: 0, Texts.Count: 0 })
                {
                    AddUnknownCause(finding);
                }

                break;
        }
    }

    /// <summary>
    /// Adds the text for a cause that the plan does not contain, such as a reference in a <c>dynamic</c> block.
    /// </summary>
    /// <param name="finding">The finding.</param>
    private static void AddUnknownCause(CauseFinding finding)
    {
        finding.HasGap = true;
        finding.AddText("The plan does not name the cause.");
    }

    /// <summary>
    /// Adds an edit of the resource itself.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="change">The replaced resource.</param>
    /// <param name="name">The attribute path as the card shows it.</param>
    private static void AddEdit(CauseFinding finding, ResourceChangeModel change, string name)
    {
        if (!finding.Edits.Exists(edit => edit.Attribute == name))
        {
            finding.Edits.Add(new CauseEdit(name, Rows(change).FirstOrDefault(row => row.SourcePath == name || row.Name == name)));
        }
    }

    /// <summary>
    /// Finds the source of a value that is known only after apply.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="change">The resource.</param>
    /// <param name="block">Its configuration, or <c>null</c>.</param>
    /// <param name="path">The attribute path.</param>
    /// <param name="name">The path as the card shows it.</param>
    private void FindSource(CauseFinding finding, ResourceChangeModel change, ConfigurationBlock? block, IReadOnlyList<object> path, string name)
    {
        var unknownValues = PlannedUnknown.Count(change, path);
        if (unknownValues == 0)
        {
            return;
        }

        var expression = ConfigurationExpression.Find(block?.Expressions, path, change.AfterJson as JsonElement?);
        var trace = expression is null ? null : tracer.Trace(change, block!, expression);
        if (trace is null || (trace.Sources.Count == 0 && trace.Unresolved.Count == 0))
        {
            // A block can have an edit and a computed value at the same time.
            if (Rows(change).Any(row => row.SourcePath.StartsWith(name, StringComparison.Ordinal) && !row.IsUnchanged && row.After is { } after
                && Masking.SensitiveValueTokens.KnownAfterApplyLabel(after) is null))
            {
                AddEdit(finding, change, name);
            }
            else if (change.Action != TerraformActions.Update)
            {
                AddUnknownCause(finding);
            }

            return;
        }

        if (!IsProven(trace, unknownValues))
        {
            AddGap(finding, trace, name);
            return;
        }

        foreach (var (address, instances) in trace.Sources)
        {
            AddSource(finding, name, address, instances);
        }
    }

    /// <summary>
    /// Tells whether the attribute gets a value from every source that was found.
    /// </summary>
    /// <param name="trace">The sources.</param>
    /// <param name="unknownValues">How many values of the attribute are known only after apply.</param>
    /// <returns>
    /// <c>true</c> for a single source, unless the value can also come from something that the plan does not explain:
    /// <c>var.x ? test.a.id : local.b</c> has the same references as a text with both. Several sources count only if the
    /// attribute itself refers to them and has a new value for each reference.
    /// </returns>
    private static bool IsProven(ReferenceTrace trace, int unknownValues) => trace.Unresolved.Count == 0 && trace.Sources.Count switch
    {
        0 => false,
        1 => true,
        _ => trace is { IsPart: false, IsIndirect: false } && unknownValues >= trace.Values,
    };

    /// <summary>
    /// Adds the text for a chain that the plan does not let us follow.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="trace">The sources.</param>
    /// <param name="name">The attribute path as the card shows it.</param>
    private static void AddGap(CauseFinding finding, ReferenceTrace trace, string name)
    {
        finding.HasGap = true;
        if (trace.Sources.Count == 0)
        {
            foreach (var reference in trace.Unresolved)
            {
                finding.AddText("Through ", reference, ". The plan does not say what it refers to.");
            }

            return;
        }

        var parts = new List<string> { string.Empty, name, " can come from " };
        foreach (var address in trace.Sources.Keys.Concat(trace.Unresolved).Distinct(StringComparer.Ordinal))
        {
            parts.Add(address);
            parts.Add(" or ");
        }

        parts[^1] = ". The plan does not say which one.";
        finding.AddText(parts);
    }

    /// <summary>
    /// Adds a proven source, or the text for one that is no replacement.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="name">The attribute path as the card shows it.</param>
    /// <param name="address">The address of the source without an index.</param>
    /// <param name="instances">Its instances whose value is known only after apply.</param>
    private static void AddSource(CauseFinding finding, string name, string address, List<ResourceChangeModel> instances)
    {
        var created = instances.Count(IsNew);
        if (created == instances.Count)
        {
            finding.Causes.Add((name, instances));
        }
        else if (created > 0)
        {
            finding.HasGap = true;
            finding.AddText("Through ", address, ". The plan does not say which instance.");
        }
        else
        {
            var isRead = instances[0].Action is TerraformActions.Read or TerraformActions.Open;
            finding.AddText("Through ", instances.Count == 1 ? instances[0].Address : address, isRead ? ", which is read during apply." : ", which is changed in place.");
        }
    }

    /// <summary>
    /// Returns the attribute rows of a resource, also those that its card shows in a table of their own.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The rows.</returns>
    private static IEnumerable<AttributeChangeModel> Rows(ResourceChangeModel change)
        => change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Concat(change.SecondaryAttributeChanges);
}
