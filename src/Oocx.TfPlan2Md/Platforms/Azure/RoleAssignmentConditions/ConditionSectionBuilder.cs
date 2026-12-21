using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Decides what the condition section of one resource shows (spec P2, P5–P8, C1–C5, W2, W5).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 6).
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "The builder is the one place that combines parsing, recognition, resolution, warnings and the change list.")]
internal static class ConditionSectionBuilder
{
    /// <summary>Verdict of a recognised condition.</summary>
    internal const string RecognisedVerdict = "role assignment delegation";

    /// <summary>Verdict of a condition that does not match the delegation pattern.</summary>
    internal const string NotSummarisedVerdict = "not summarised";

    /// <summary>Verdict of an update whose condition text did not change.</summary>
    internal const string UnchangedVerdict = "unchanged";

    /// <summary>Verdict of an update that only reformats or reorders a recognised condition (C4).</summary>
    internal const string ReformattedVerdict = "unchanged (reformatted)";

    /// <summary>
    /// Builds the section model.
    /// </summary>
    /// <param name="input">The condition of the resource change.</param>
    /// <param name="context">The render context (sensitivity and unchanged-value options).</param>
    /// <param name="roleResolver">Role resolver for R1.</param>
    /// <param name="principalMapper">Principal mapper for R2.</param>
    /// <returns>The model, or <c>null</c> when no section is shown (P6, P8).</returns>
    internal static ConditionSectionModel? Build(
        ConditionInput input,
        IRenderContext context,
        IRoleDefinitionResolver roleResolver,
        IPrincipalMapper principalMapper)
        => Build(
            input,
            new ConditionSectionOptions(context.ShowSensitive, context.ShowUnchangedValues, context.ValueFormatterRegistry?.Identity),
            roleResolver,
            principalMapper);

    /// <summary>
    /// Builds the section model for any output format.
    /// </summary>
    /// <param name="input">The condition of the resource change.</param>
    /// <param name="context">The sensitivity and unchanged-value options and the identity services.</param>
    /// <param name="roleResolver">Role resolver for R1.</param>
    /// <param name="principalMapper">Principal mapper for R2.</param>
    /// <returns>The model, or <c>null</c> when no section is shown (P6, P8).</returns>
    internal static ConditionSectionModel? Build(
        ConditionInput input,
        ConditionSectionOptions context,
        IRoleDefinitionResolver roleResolver,
        IPrincipalMapper principalMapper)
    {
        var isCreate = input.Action == TerraformActions.Create;
        var isDelete = input.Action is TerraformActions.Delete or TerraformActions.Forget;
        var before = isCreate ? ConditionSide.Absent : input.Before;
        var after = isDelete ? ConditionSide.Absent : input.After;

        if (!before.HasText && !after.HasText && !after.IsUnknown)
        {
            return null;
        }

        var versionText = FormatVersion(before, after, context);
        if (MaskedVerdict(before, after, context) is { } maskedVerdict)
        {
            return new ConditionSectionModel(versionText, maskedVerdict, [], [], null, null);
        }

        var references = ConditionReferenceResolver.Resolve(
            before.HasText ? before.Text : null,
            after.HasText ? after.Text : null,
            roleResolver,
            principalMapper,
            input.ResourceAddress,
            context.Identity);
        var beforeCondition = Recognize(before);
        var afterCondition = Recognize(after);

        if (isCreate)
        {
            return BuildSingle(afterCondition, after.Text, raiseWarnings: true, versionText, references);
        }

        if (isDelete)
        {
            return BuildSingle(beforeCondition, before.Text, raiseWarnings: false, versionText, references);
        }

        return BuildUpdate(before, after, beforeCondition, afterCondition, versionText, references, context);
    }

    /// <summary>
    /// Builds the section of an update or replace.
    /// </summary>
    /// <param name="before">The before side.</param>
    /// <param name="after">The after side.</param>
    /// <param name="beforeCondition">The recognised before condition, or <c>null</c>.</param>
    /// <param name="afterCondition">The recognised after condition, or <c>null</c>.</param>
    /// <param name="versionText">The heading version text.</param>
    /// <param name="references">The resolved references.</param>
    /// <param name="context">The options.</param>
    /// <returns>The model, or <c>null</c> for an unchanged condition without <c>--show-unchanged-values</c>.</returns>
    private static ConditionSectionModel? BuildUpdate(
        ConditionSide before,
        ConditionSide after,
        DelegationCondition? beforeCondition,
        DelegationCondition? afterCondition,
        string? versionText,
        ConditionReferences references,
        ConditionSectionOptions context)
    {
        var unchangedTable = afterCondition is null ? null : ConditionSummaryTableBuilder.Build(afterCondition, null, references);
        if (before.HasText && after.HasText && string.Equals(before.Text, after.Text, StringComparison.Ordinal))
        {
            var versionChanged = !string.Equals(before.Version, after.Version, StringComparison.Ordinal);
            return versionChanged || context.ShowUnchangedValues
                ? new ConditionSectionModel(versionText, UnchangedVerdict, [], [], unchangedTable, RawView(null, after.Text, references))
                : null;
        }

        List<ConditionWarning> warnings = [];
        if (before.HasText && !after.HasText)
        {
            warnings.Add(ConditionWarnings.ConditionRemoved);
        }

        if (afterCondition is not null)
        {
            warnings.AddRange(ConditionWarnings.ForDelegation(afterCondition, references));
        }

        var bothRecognised = beforeCondition is not null && afterCondition is not null;
        var verdict = (before.HasText, after.HasText) switch
        {
            (false, _) => "added",
            (_, false) => "removed",
            _ when bothRecognised && beforeCondition == afterCondition => ReformattedVerdict,
            _ => "changed",
        };

        var changes = bothRecognised ? ConditionChangeList.Build(beforeCondition!, afterCondition!, references) : [];
        var table = (beforeCondition, afterCondition) switch
        {
            ({ }, { }) => unchangedTable,
            ({ } only, null) => ConditionSummaryTableBuilder.Build(only, "Before the change:", references),
            (null, { } only) => ConditionSummaryTableBuilder.Build(only, "After the change:", references),
            _ => null,
        };

        return new ConditionSectionModel(
            versionText,
            verdict,
            warnings,
            changes,
            table,
            RawView(before.HasText ? before.Text : null, after.HasText ? after.Text : null, references));
    }

    /// <summary>
    /// Recognises the condition of one side.
    /// </summary>
    /// <param name="side">The side.</param>
    /// <returns>The recognised condition, or <c>null</c>.</returns>
    private static DelegationCondition? Recognize(ConditionSide side)
        => side.HasText ? DelegationConditionRecognizer.Recognize(ConditionParser.Parse(side.Text)) : null;

    /// <summary>
    /// Returns the verdict of a section that shows only its heading (P7): a masked or an unknown condition.
    /// </summary>
    /// <param name="before">The before side.</param>
    /// <param name="after">The after side.</param>
    /// <param name="context">The options.</param>
    /// <returns>The verdict, or <c>null</c> when the condition can be shown.</returns>
    private static string? MaskedVerdict(ConditionSide before, ConditionSide after, ConditionSectionOptions context)
    {
        if ((before.IsSensitive || after.IsSensitive) && !context.ShowSensitive)
        {
            return "(sensitive)";
        }

        return after.IsUnknown ? "(known after apply)" : null;
    }

    /// <summary>
    /// Builds the section of a create, delete or forget, which shows a single value (C5).
    /// </summary>
    /// <param name="condition">The recognised condition, or <c>null</c>.</param>
    /// <param name="text">The condition text.</param>
    /// <param name="raiseWarnings">Whether W2 applies (create only).</param>
    /// <param name="versionText">The version text.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>The model.</returns>
    private static ConditionSectionModel BuildSingle(DelegationCondition? condition, string? text, bool raiseWarnings, string? versionText, ConditionReferences references)
    {
        if (condition is null)
        {
            return new(versionText, NotSummarisedVerdict, [], [], null, RawView(null, text, references));
        }

        return new(
            versionText,
            RecognisedVerdict,
            raiseWarnings ? ConditionWarnings.ForDelegation(condition, references) : [],
            [],
            ConditionSummaryTableBuilder.Build(condition, null, references),
            RawView(null, text, references));
    }

    /// <summary>
    /// Builds the raw view.
    /// </summary>
    /// <param name="before">The before text, or <c>null</c>.</param>
    /// <param name="after">The after text, or <c>null</c>.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>The raw view.</returns>
    private static ConditionRawView RawView(string? before, string? after, ConditionReferences references)
        => new(before, after, ConditionSummaryTableBuilder.ReferenceRows(references));

    /// <summary>
    /// Formats the version from the sides that have a condition (P5, G6): one version, an arrow
    /// for two different versions, or <c>null</c> when none is known. A sensitive version is not shown
    /// without <c>--show-sensitive</c>, even when the condition itself is.
    /// </summary>
    /// <param name="before">The before side.</param>
    /// <param name="after">The after side.</param>
    /// <param name="context">The options.</param>
    /// <returns>The version text, or <c>null</c>.</returns>
    private static string? FormatVersion(ConditionSide before, ConditionSide after, ConditionSectionOptions context)
    {
        if (!context.ShowSensitive && Array.Exists([before, after], side => side.IsVersionSensitive && !string.IsNullOrWhiteSpace(side.Version)))
        {
            return "ABAC version (sensitive)";
        }

        var versions = new[] { before, after }
            .Where(side => (side.HasText || side.IsUnknown) && !string.IsNullOrWhiteSpace(side.Version))
            .Select(side => side.Version!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return versions.Count switch
        {
            0 => null,
            1 => $"ABAC v{versions[0]}",
            _ => $"ABAC v{versions[0]} → v{versions[1]}",
        };
    }
}
