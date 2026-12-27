using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Encodings.Web;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Builds summary HTML strings and badges for resource changes.
/// </summary>
/// <remarks>
/// Extracted from ReportModelBuilder to reduce class coupling.
/// Related feature: docs/features/024-visual-report-enhancements/specification.md.
/// </remarks>
[SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Builds one line from many aspects of a resource, including resolved names (docs/features/147-guid-display-name-resolution/).")]
internal static class ResourceSummaryHtmlBuilder
{
    /// <summary>
    /// The msgraph body attribute whose resolved value names an msgraph resource on its summary line.
    /// </summary>
    private const string MsGraphDisplayNamePath = "body.displayName";

    /// <summary>
    /// The mark of a replacement that keeps the old object.
    /// </summary>
    private const string OldObjectKept = "*Old object is kept*";

    /// <summary>
    /// Determines whether the resolved display identity of an msgraph resource is its <c>body.displayName</c>.
    /// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 1).
    /// </summary>
    /// <param name="model">Resource change model containing the resolved display identity.</param>
    /// <returns><see langword="true"/> for <c>msgraph_resource</c> and <c>msgraph_update_resource</c> resolved from <c>body.displayName</c>.</returns>
    private static bool IsMsGraphDisplayNameIdentity(ResourceChangeModel model)
    {
        var isMsGraphResource = model.Type.Equals("msgraph_resource", StringComparison.OrdinalIgnoreCase)
            || model.Type.Equals("msgraph_update_resource", StringComparison.OrdinalIgnoreCase);

        return isMsGraphResource
            && string.Equals(model.SummaryDisplayIdentityPath, MsGraphDisplayNamePath, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(model.SummaryDisplayIdentity);
    }

    /// <summary>
    /// Sets the default summary line of a resource: action icon, type, name, location, address space, and changed attributes.
    /// </summary>
    /// <param name="model">The resource.</param>
    internal static void ApplyDefault(ResourceChangeModel model)
    {
        var details = BuildDefaultDetails(model);
        model.SummaryHtml = BuildSummaryHtml(model, details);
        model.SummaryDetails = details;
    }

    /// <summary>
    /// Sets the summary line of a resource from the details its provider shows.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="details">The details after the em dash, or <c>null</c> for none.</param>
    /// <param name="lead">A text right after the resource name, such as an API operation's display name, or <c>null</c>.</param>
    internal static void Apply(ResourceChangeModel model, DisplayValue? details, DisplayValue? lead = null)
    {
        var markers = ResourceValueFormatters.Get(model)?.Identity?.Markers;
        var leadHtml = lead is null ? string.Empty : $" {DisplayValueMarkdown.Summary(lead, markers)}";
        var detailsHtml = details is null ? null : DisplayValueMarkdown.Summary(details, markers);
        model.SummaryHtml = AppendDetails(model, $"{BuildSummaryPrefix(model)}{leadHtml}", detailsHtml);
        model.SummaryDetails = lead is null ? details : new DisplayValue([.. lead.Parts, DisplayPart.Separator, .. details?.Parts ?? []]);
    }

    /// <summary>
    /// Builds a summary-safe HTML string for use inside summary elements, including action icon, type, name, location, address space, and changed attributes.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="model">Resource change model containing the source data.</param>
    /// <returns>HTML string safe for use inside a summary element.</returns>
    public static string BuildSummaryHtml(ResourceChangeModel model) => BuildSummaryHtml(model, BuildDefaultDetails(model));

    /// <summary>
    /// Writes a default summary line: the refactoring marks, the details and the changed attributes, separated by bars.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="details">The details, or <c>null</c>.</param>
    /// <returns>HTML string safe for use inside a summary element.</returns>
    private static string BuildSummaryHtml(ResourceChangeModel model, DisplayValue? details)
    {
        var segments = new[]
        {
            BuildRefactoringContext(model),
            DisplayValueMarkdown.Summary(details, ResourceValueFormatters.Get(model)?.Identity?.Markers),
            model.ChangedAttributesSummary,
        };
        var line = string.Join(DisplayPart.SeparatorText, segments.Where(segment => !string.IsNullOrWhiteSpace(segment)));
        var prefix = BuildSummaryPrefix(model);
        return line.Length == 0 ? prefix : $"{prefix} — {line}";
    }

    /// <summary>
    /// Builds the details of a default summary line, such as name, resource group, location and subscription.
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <returns>The details, or <c>null</c> when the resource has none.</returns>
    [SuppressMessage(
        "Maintainability",
        "CA1502:Avoid excessive complexity",
        Justification = "Feature formatting logic for docs/features/051-display-enhancements/specification.md.")]
    private static DisplayValue? BuildDefaultDetails(ResourceChangeModel model)
    {
        // Sensitive context values (name, resource group, location, ...) are removed, not formatted (docs/issues/167-rendering-fixes/analysis.md, D4).
        var state = model.MaskedAfterJson ?? model.MaskedBeforeJson;
        var flatState = JsonFlattener.ConvertToFlatDictionary(state);

        flatState.TryGetValue("name", out var nameValue);
        flatState.TryGetValue("resource_group_name", out var resourceGroup);
        flatState.TryGetValue("location", out var location);
        flatState.TryGetValue("address_space[0]", out var addressSpace);
        flatState.TryGetValue("subscription", out var subscriptionName);
        flatState.TryGetValue("subscription_id", out var subscriptionId);

        var usedPrincipalNameFallback = false;
        var nameAttributeKey = "name";
        if (model.UsesGenericDisplayIdentityPolicy)
        {
            // Use the shared resolver result so a generic summary cannot expose a masked or computed candidate.
            nameValue = model.SummaryDisplayIdentity;
            nameAttributeKey = model.SummaryDisplayIdentityPath ?? "name";
        }
        else if (IsMsGraphDisplayNameIdentity(model))
        {
            // msgraph keeps its explicit mapping but shows the resolved body.displayName; url is never a name
            // (docs/issues/168-issue-674-review-fixes/analysis.md, defect 1).
            nameValue = model.SummaryDisplayIdentity;
            nameAttributeKey = MsGraphDisplayNamePath;
        }
        else if (string.IsNullOrWhiteSpace(nameValue))
        {
            // Mapped Azure DevOps resources retain the existing principal-name summary behavior.
            flatState.TryGetValue("principal_name", out nameValue);
            usedPrincipalNameFallback = !string.IsNullOrWhiteSpace(nameValue);
            nameAttributeKey = usedPrincipalNameFallback ? "principal_name" : "name";
        }

        var name = Format("name", nameValue, nameAttributeKey);
        var context = new List<DisplayValue?>
        {
            // Provider additions stand around the name, for example the msgraph kind and state (feature 147, decision S3).
            model.SummaryLead,
            DisplayValue.Join(" in ", name, Format("resource_group_name", resourceGroup)),
            Format("location", location),
            model.SummaryTrail,
            Format("address_space[0]", addressSpace),
        };

        var isSubscriptionResource = model.Type.Equals("azurerm_subscription", StringComparison.OrdinalIgnoreCase);
        if (isSubscriptionResource && !string.IsNullOrWhiteSpace(subscriptionName))
        {
            context.Add(Format("subscription", string.IsNullOrWhiteSpace(subscriptionId) ? subscriptionName : $"{subscriptionName} ({subscriptionId})"));
        }
        else
        {
            context.Add(Format("subscription", subscriptionName));
            context.Add(Format("subscription_id", subscriptionId, "subscription_id"));
        }

        var details = DisplayValue.Join(" ", context);

        // When principal_name was used as the primary identifier, include remaining mapped
        // attributes in the summary line so all key fields appear in the details header
        // (e.g., account_license_type and licensing_source for azuredevops_user_entitlement).
        // Related feature: docs/features/115-azuredevops-user-entitlement-summary/specification.md.
        return details is not null && usedPrincipalNameFallback && string.IsNullOrWhiteSpace(model.ChangedAttributesSummary)
            ? new DisplayValue([.. details.Parts, .. RemainingMappedAttributes(flatState, model)])
            : details;

        // An identity path names an attribute whose ID shows the name of its table cell.
        DisplayValue? Format(string attribute, string? value, string? identityPath = null)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return identityPath is null ? SummaryDisplay(attribute, value) : FormatIdentityOrValue(model, identityPath, value);
        }
    }

    /// <summary>
    /// Adds the details of a provider's own summary line to its prefix, after the mark of a replacement that keeps the old
    /// object: a collapsed resource must not look like an ordinary replacement.
    /// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 1).
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="prefix">The action, type and name.</param>
    /// <param name="details">The details, or <c>null</c> for none.</param>
    /// <returns>The summary line.</returns>
    internal static string AppendDetails(ResourceChangeModel model, string prefix, string? details)
        => (model.Action == TerraformActions.ReplaceKeep, details) switch
        {
            (true, null) => $"{prefix} — {OldObjectKept}",
            (true, _) => $"{prefix} — {OldObjectKept}{DisplayPart.SeparatorText}{details}",
            (false, null) => prefix,
            _ => $"{prefix} — {details}",
        };

    /// <summary>
    /// Builds the leading <c>&lt;summary&gt;</c> prefix containing action icon, encoded type, local name with suffix,
    /// and any <c>(deposed &lt;code&gt;key&lt;/code&gt;)</c> marker distinguishing deposed objects from live instances.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 7).
    /// </summary>
    /// <param name="model">Resource change model.</param>
    /// <returns>The HTML-safe summary prefix.</returns>
    internal static string BuildSummaryPrefix(ResourceChangeModel model)
    {
        var encodedType = HtmlEncoder.Default.Encode(model.Type);
        var displayName = model.NameWithInstanceSuffix;
        var deposedSuffix = string.IsNullOrWhiteSpace(model.Deposed)
            ? string.Empty
            : $" (deposed {FormatCodeSummary(model.Deposed)})";
        return $"{model.ActionSymbol}{NonBreakingSpace}{encodedType} <b>{FormatCodeSummary(displayName)}</b>{deposedSuffix}";
    }

    /// <summary>
    /// Builds the refactoring annotation for summary lines when import, moved, or forget metadata is present.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    /// <param name="model">Resource change model containing refactoring metadata.</param>
    /// <returns>Formatted refactoring annotation or empty string when not applicable.</returns>
    private static string BuildRefactoringContext(ResourceChangeModel model)
    {
        var isForget = string.Equals(model.Action, "forget", StringComparison.Ordinal);
        var keepsOldObject = model.Action == TerraformActions.ReplaceKeep;
        if (!model.HasImport && model.MovedFromAddress is null && !isForget && !keepsOldObject)
        {
            return string.Empty;
        }

        var parts = new List<string>();

        if (model.HasImport)
        {
            parts.Add($"📥{NonBreakingSpace}*Imported*{BuildAlreadyAppliedSuffix(model, "Import")}");
        }

        if (model.MovedFromAddress is not null)
        {
            var movedFrom = FormatCodeSummary(model.MovedFromAddress);
            parts.Add($"🔀{NonBreakingSpace}*Moved from* {movedFrom}{BuildAlreadyAppliedSuffix(model, "Move")}");
        }

        if (isForget)
        {
            parts.Add("*Removed from state*");
        }

        if (keepsOldObject)
        {
            parts.Add(OldObjectKept);
        }

        return string.Join(" | ", parts);
    }

    /// <summary>
    /// Builds the suffix for already-applied refactoring warnings.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    /// <param name="model">Resource change model indicating already-applied status.</param>
    /// <param name="operation">The refactoring operation name (Import or Move) used to pick consistent warning wording.</param>
    /// <returns>Warning suffix or empty string when not applicable.</returns>
    private static string BuildAlreadyAppliedSuffix(ResourceChangeModel model, string operation)
    {
        var isAlreadyApplied = operation.Equals("Import", StringComparison.OrdinalIgnoreCase)
            ? model.IsImportAlreadyApplied
            : operation.Equals("Move", StringComparison.OrdinalIgnoreCase) && model.IsMoveAlreadyApplied;

        if (!isAlreadyApplied)
        {
            return string.Empty;
        }

        var warning = "already applied";
        if (operation.Equals("Import", StringComparison.OrdinalIgnoreCase))
        {
            warning = "already imported";
        }
        else if (operation.Equals("Move", StringComparison.OrdinalIgnoreCase))
        {
            warning = "already moved";
        }

        return $" (⚠️{NonBreakingSpace}*{warning}*)";
    }

    /// <summary>
    /// Builds a concise changed-attributes summary for update operations (e.g., "2 🔧 attr1, attr2, +N more").
    /// Elements of name-matched lists are named once each, for example <c>➕ http_listener &lt;code&gt;x&lt;/code&gt;</c>
    /// (docs/features/158-name-matched-object-lists/design.md, section 8).
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="model">The resource change.</param>
    /// <returns>Summary string for changed attributes, or empty if not an update.</returns>
    public static string BuildChangedAttributesSummary(ResourceChangeModel model)
    {
        return NamedElementSummaryNames.BuildChangedAttributesSummary(model);
    }

    /// <summary>
    /// Builds inline tag badges for create/delete/forget operations, keeping templates free from tag formatting logic.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="model">The resource change. Its visible state leaves out sensitive tags (docs/issues/167-rendering-fixes/analysis.md, D4).</param>
    /// <returns>Tags badge string, or null if no tags or on updates.</returns>
    public static string? BuildTagsBadges(ResourceChangeModel model)
    {
        var action = model.Action;
        var isDeleteOrForget = string.Equals(action, "delete", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "forget", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(action, "create", StringComparison.OrdinalIgnoreCase)
            && !isDeleteOrForget)
        {
            return null;
        }

        var state = isDeleteOrForget ? model.MaskedBeforeJson : model.MaskedAfterJson;
        var flat = JsonFlattener.ConvertToFlatPathDictionary(state);

        var tags = flat
            .Where(kvp => kvp.Key.Segments.Length >= 2
                && kvp.Key.Segments[0].Kind == Parsing.AttributePathSegmentKind.Property
                && string.Equals(kvp.Key.Segments[0].Name, "tags", StringComparison.OrdinalIgnoreCase))
            .Select(kvp => new
            {
                Key = FormatTagBadgeKey(kvp.Key),
                kvp.Value
            })
            .OrderBy(tag => tag.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (tags.Count == 0)
        {
            return null;
        }

        var badges = tags.Select(tag => FormatCodeTable($"{tag.Key}: {tag.Value}"));
        return $"**🏷️{NonBreakingSpace}Tags:**\n{string.Join('\n', badges.Select(badge => $" {badge}"))}";
    }

    /// <summary>
    /// Formats a tag path beneath <c>tags</c> for inline badge display, keeping single-level literal tag keys
    /// unquoted (for example <c>kubernetes.io/app</c>).
    /// </summary>
    private static string FormatTagBadgeKey(Parsing.AttributePath tagPath)
        => tagPath.Segments.Length == 2 && tagPath.Segments[1].Kind == Parsing.AttributePathSegmentKind.Property
            ? tagPath.Segments[1].Name!
            : tagPath.RelativeTo(new Parsing.AttributePath([tagPath.Segments[0]])).FormatDisplay();

    /// <summary>
    /// Formats a context value: an ID that its table cell names shows that name, every other value keeps its text.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Summary lines of existing resource types).
    /// </summary>
    /// <param name="model">The resource.</param>
    /// <param name="attributePath">The attribute path.</param>
    /// <param name="value">The value.</param>
    /// <returns>The value for the summary line.</returns>
    private static DisplayValue FormatIdentityOrValue(ResourceChangeModel model, string attributePath, string value)
        => SummaryLineIdentity.TryFormat(model, attributePath, value)
            ?? SummaryDisplay(attributePath, value).WithIdentity(SummaryLineIdentity.Ambiguity(model, attributePath, value));

    /// <summary>
    /// Returns the remaining resource-type-specific mapped attributes, skipping the primary identifier key
    /// (principal_name) already used as the summary context.
    /// </summary>
    /// <remarks>
    /// Used when a resource type has no "name" attribute and uses a non-standard primary
    /// identifier (e.g., principal_name for azuredevops_user_entitlement). The remaining
    /// mapped keys (e.g., account_license_type, licensing_source) are added to the detail
    /// parts so they appear in the summary line of the details block.
    /// Related feature: docs/features/115-azuredevops-user-entitlement-summary/specification.md.
    /// </remarks>
    /// <param name="flatState">The flattened resource state dictionary.</param>
    /// <param name="model">The resource.</param>
    /// <returns>The parts, each attribute after a separator.</returns>
    private static IEnumerable<DisplayPart> RemainingMappedAttributes(Dictionary<string, string?> flatState, ResourceChangeModel model)
        => ResourceSummaryMappings.ResolveKeys(model.Type)
            .Where(key => !key.Equals("principal_name", StringComparison.OrdinalIgnoreCase))
            .Select(key => (Key: key, Value: flatState.GetValueOrDefault(key)))
            .Where(attribute => !string.IsNullOrWhiteSpace(attribute.Value))
            .SelectMany(attribute => new[] { DisplayPart.Separator }.Concat(FormatIdentityOrValue(model, attribute.Key, attribute.Value!).Parts));
}
