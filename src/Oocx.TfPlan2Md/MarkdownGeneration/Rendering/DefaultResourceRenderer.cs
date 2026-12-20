using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Fallback renderer for resource types without a specialized provider renderer.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Default renderer composes shared markdown behaviors for multiple model types in the pure C# rendering pipeline.")]
internal sealed partial class DefaultResourceRenderer : IResourceRenderer
{
    private const string DetailsStyle = " style=\"margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;\"";

    private readonly bool _useResourceTypeForAttributeIcons;
    private readonly bool _suppressNoAttributeChangesForNoOpParents;
    private readonly bool _suppressTagsBadges;
    private readonly Func<ResourceChangeModel, IRenderContext, string?>? _resolveSummary;
    private readonly Func<ResourceChangeModel, IRenderContext, bool>? _shouldOpenDetails;
    private readonly Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? _renderPreTableSection;
    private readonly Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? _renderAdditionalSection;

    /// <summary>Optional section rendered after the identifier legend (feature 147).</summary>
    private readonly Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? _renderTrailingSection;

    /// <summary>Optional context-aware predicate excluding rows and named elements rendered by custom sections.</summary>
    private readonly Func<ResourceChangeModel, IRenderContext, string, bool>? _excludePath;

    /// <summary>Optional predicate suppressing the no-changes message when custom sections rendered primary content.</summary>
    private readonly Func<ResourceChangeModel, IRenderContext, bool>? _suppressNoChangesMessage;

    /// <summary>Optional predicate filtering child resource groups rendered by custom renderers.</summary>
    private readonly Func<ResourceChangeModel, ChildResourceGroup, bool>? _shouldRenderChildGroup;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultResourceRenderer"/> class.
    /// </summary>
    /// <param name="useResourceTypeForAttributeIcons">
    /// When <c>true</c>, resource-type-specific icon lookup is used for attribute tables.
    /// </param>
    /// <param name="suppressNoAttributeChangesForNoOpParents">
    /// When <c>true</c>, the "_No attribute changes._" message is suppressed when child resource groups are present.
    /// </param>
    /// <param name="renderAdditionalSection">Optional provider-neutral section rendered after primary attributes.</param>
    /// <param name="excludePath">
    /// Optional predicate over attribute and element paths. Matching rows and named elements are left out of the
    /// attribute table and the large-value section, because <paramref name="renderAdditionalSection"/> shows them
    /// (docs/features/158-name-matched-object-lists/design.md, section 11).
    /// </param>
    public DefaultResourceRenderer(
        bool useResourceTypeForAttributeIcons = false,
        bool suppressNoAttributeChangesForNoOpParents = false,
        Action<MarkdownWriter, ResourceChangeModel, IRenderContext>? renderAdditionalSection = null,
        Func<string, bool>? excludePath = null)
        : this(new DefaultResourceRendererOptions
        {
            UseResourceTypeForAttributeIcons = useResourceTypeForAttributeIcons,
            SuppressNoAttributeChangesForNoOpParents = suppressNoAttributeChangesForNoOpParents,
            RenderAdditionalSection = renderAdditionalSection,
            ExcludePath = excludePath is null ? null : (_, _, path) => excludePath(path)
        })
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultResourceRenderer"/> class with composition hooks.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
    /// </summary>
    /// <param name="options">Provider-neutral customization options controlling summary, details state, sections, and path exclusions.</param>
    public DefaultResourceRenderer(DefaultResourceRendererOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _useResourceTypeForAttributeIcons = options.UseResourceTypeForAttributeIcons;
        _suppressNoAttributeChangesForNoOpParents = options.SuppressNoAttributeChangesForNoOpParents;
        _suppressTagsBadges = options.SuppressTagsBadges;
        _resolveSummary = options.ResolveSummary;
        _shouldOpenDetails = options.ShouldOpenDetails;
        _renderPreTableSection = options.RenderPreTableSection;
        _renderAdditionalSection = options.RenderAdditionalSection;
        _renderTrailingSection = options.RenderTrailingSection;
        _excludePath = options.ExcludePath;
        _suppressNoChangesMessage = options.SuppressNoChangesMessage;
        _shouldRenderChildGroup = options.ShouldRenderChildGroup;
    }

    /// <inheritdoc />
    public string ResourceType => "*";

    /// <inheritdoc />
    public void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(context);

        var detailsTag = ResolveDetailsTag(change, context, _shouldOpenDetails);
        var summary = ResolveSummary(change, context, _resolveSummary);
        var policy = DefaultResourceRenderPolicy.Resolve(change, context);

        WriteDetailsHeader(writer, detailsTag, summary, policy);
        RenderCodeAnalysisMetadata(writer, change.CodeAnalysisFindings);
        RenderInlineRelevantAttributeAnnotations(writer, change);

        // The "no attribute changes" message is decided on all rows, so a resource whose only changes are shown by the
        // additional section does not print it.
        var hasAnyAttribute = change.AttributeChanges.Count > 0;
        Func<string, bool>? pathExclusion = _excludePath is null
            ? null
            : path => _excludePath(change, context, path);
        var shownAttributes = pathExclusion is null
            ? change.AttributeChanges
            : change.AttributeChanges.Where(attribute => !pathExclusion(attribute.Name)).ToList();
        var smallAttributes = shownAttributes.Where(IsTableAttribute).ToArray();
        var largeAttributes = shownAttributes.Where(attribute => attribute.IsLarge).ToArray();

        ImportPriorStateNoteRenderer.Render(writer, change);
        ForgetActionNoteRenderer.Render(writer, change);
        _renderPreTableSection?.Invoke(writer, change, context);
        RenderAttributeTable(writer, change, smallAttributes, policy.UseKnownAfterApplyFormatting, context.ValueFormatterRegistry, context.IconProviderRegistry, _useResourceTypeForAttributeIcons, context.ShowUnchangedValues, pathExclusion);
        _renderAdditionalSection?.Invoke(writer, change, context);
        if (!_suppressTagsBadges)
        {
            WriteTagsBadgesSection(writer, change);
        }

        var suppressNoChanges = _suppressNoChangesMessage?.Invoke(change, context) == true;
        WriteNoChangesMessage(writer, change, hasAnyAttribute, policy, suppressNoChanges);

        var childGroups = _shouldRenderChildGroup is null
            ? change.ChildResourceGroups
            : change.ChildResourceGroups.Where(group => _shouldRenderChildGroup(change, group)).ToList();
        RenderChildResources(writer, childGroups);
        RenderCodeAnalysisFindings(writer, change);
        var hasSmallOrCustomContent = smallAttributes.Length > 0
            || (!_suppressTagsBadges && !string.IsNullOrWhiteSpace(change.TagsBadges))
            || suppressNoChanges;
        RenderLargeAttributes(writer, change, largeAttributes, hasSmallOrCustomContent, IsTwoSided(change), context, _useResourceTypeForAttributeIcons);

        // The resource's 🆔 Identifiers legend goes here (feature 147); nothing is written when resolution is off.
        writer.IdentityLegendAnchor();
        _renderTrailingSection?.Invoke(writer, change, context);

        RenderInlineActions(writer, change, context);

        if (policy.UseMultilineDetailsSummary)
        {
            writer.BlankLine();
        }

        writer.DetailsClose();
        writer.BlankLine();
    }

    /// <summary>
    /// Renders the inline "🎬 Actions" H4 sub-section listing every Terraform 1.14+
    /// action invocation attached to this resource via <c>lifecycle_action_trigger</c>.
    /// Section is silent when the resource has no attached actions, preserving
    /// pre-feature snapshots for plans without action_invocations.
    /// Related feature: docs/features/122-terraform-1-15-support/adr-003-inline-action-rendering.md.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Render context.</param>
    private static void RenderInlineActions(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        if (change.Actions.Count == 0)
        {
            return;
        }

        writer.ResourceHeading("🎬\u00A0Actions", 4);
        writer.BlankLine();
        foreach (var action in change.Actions)
        {
            ActionInvocationSectionRenderer.Render(writer, action, context);
        }
    }

    /// <summary>Determines the appropriate details opening tag.</summary>
    private static string ResolveDetailsTag(
        ResourceChangeModel change,
        IRenderContext context,
        Func<ResourceChangeModel, IRenderContext, bool>? shouldOpenDetails)
    {
        return context.DetailsDisplayMode switch
        {
            RenderTargets.DetailsDisplayMode.Open => "<details open",
            RenderTargets.DetailsDisplayMode.Closed => "<details",
            _ => change.CodeAnalysisFindings.Count > 0 || shouldOpenDetails?.Invoke(change, context) == true
                ? "<details open"
                : "<details"
        };
    }

    /// <summary>Resolves the HTML summary content for the details block.</summary>
    private static string ResolveSummary(
        ResourceChangeModel change,
        IRenderContext context,
        Func<ResourceChangeModel, IRenderContext, string?>? resolveSummary)
    {
        var customSummary = resolveSummary?.Invoke(change, context);
        if (!string.IsNullOrWhiteSpace(customSummary))
        {
            return customSummary;
        }

        var deposedSuffix = string.IsNullOrWhiteSpace(change.Deposed)
            ? string.Empty
            : $" (deposed {MarkdownHelpers.FormatCodeSummary(change.Deposed)})";

        return string.IsNullOrWhiteSpace(change.SummaryHtml)
            ? $"{change.ActionSymbol}\u00A0{MarkdownHelpers.EscapeMarkdown(change.Type)} {MarkdownHelpers.FormatCodeTable(change.NameWithInstanceSuffix)}{deposedSuffix}"
            : change.SummaryHtml;
    }

    /// <summary>Writes the opening details block including the summary line.</summary>
    private static void WriteDetailsHeader(MarkdownWriter writer, string detailsTag, string summary, DefaultResourceRenderPolicyResult policy)
    {
        writer.Raw(detailsTag + DetailsStyle + (policy.UseMultilineDetailsSummary ? ">\n" : ">"));
        if (policy.UseExtraBlankLineBeforeSummary)
        {
            writer.BlankLine();
        }

        writer.Raw("<summary>");
        writer.Raw(summary);
        writer.Raw("</summary>\n");
        writer.Raw(policy.UseMultilineDetailsSummary ? "<br>\n\n" : "<br>\n");
    }

    /// <summary>Writes the tags badges paragraph when present.</summary>
    private static void WriteTagsBadgesSection(MarkdownWriter writer, ResourceChangeModel change)
    {
        if (!string.IsNullOrWhiteSpace(change.TagsBadges))
        {
            writer.Paragraph(change.TagsBadges);
            writer.BlankLine();
        }
    }

    /// <summary>Writes the "No attribute changes" or "all values known after apply" message when applicable.</summary>
    private void WriteNoChangesMessage(
        MarkdownWriter writer,
        ResourceChangeModel change,
        bool hasAnyAttribute,
        DefaultResourceRenderPolicyResult policy,
        bool suppressNoChanges)
    {
        if (!hasAnyAttribute
            && !suppressNoChanges
            && (change.ChildResourceGroups.Count == 0 || (!policy.IsNoOpParentWithChildren && !_suppressNoAttributeChangesForNoOpParents))
            && (_suppressTagsBadges || string.IsNullOrWhiteSpace(change.TagsBadges)))
        {
            writer.Paragraph(change.HasWholeResourceUnknownAfterApply
                ? "_(all values known after apply)_"
                : "_No attribute changes._");
        }
    }

    /// <summary>
    /// Resolves report-scenario formatting flags from context overrides and resource heuristics.
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Current render context.</param>
    /// <returns>
    /// A tuple containing, in order, outputs-focused formatting and known-after-apply formatting flags.
    /// </returns>
    internal static (bool UseOutputsFocusedFormatting, bool UseKnownAfterApplyFormatting)
        ResolveScenarioFormatting(ResourceChangeModel change, IRenderContext context)
    {
        var policy = DefaultResourceRenderPolicy.Resolve(change, context);
        return (policy.UseOutputsFocusedFormatting, policy.UseKnownAfterApplyFormatting);
    }

}
