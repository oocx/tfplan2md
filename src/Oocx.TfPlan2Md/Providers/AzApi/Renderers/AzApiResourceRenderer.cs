using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;

namespace Oocx.TfPlan2Md.Providers.AzApi.Renderers;

/// <summary>
/// Renders <c>azapi_resource</c> resources by composing metadata, tags, body, ABAC condition, and output sections
/// onto <see cref="DefaultResourceRenderer"/> so unconsumed top-level attributes (<c>response_export_values</c>,
/// <c>locks</c>, <c>schema_validation_enabled</c>), changed metadata/tags diffs, top-level large attributes,
/// code analysis findings, inline annotations, and Terraform actions are never dropped.
/// Related features: docs/features/159-abac-condition-display/design.md (section 7),
/// docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Composes AzAPI metadata, tags, body, ABAC condition, and output sections onto DefaultResourceRenderer.")]
internal sealed class AzApiResourceRenderer : AzApiRendererBase
{
    /// <summary>
    /// Top-level metadata attributes handled in the custom pre-table block when unchanged and small.
    /// </summary>
    private static readonly HashSet<string> MetadataAttributes = new(StringComparer.Ordinal)
    {
        "type",
        "name",
        "parent_id",
        "location"
    };

    /// <summary>Mapper for principal GUIDs in role assignment conditions.</summary>
    private readonly IPrincipalMapper _principalMapper;

    /// <summary>Resolver for role GUIDs in role assignment conditions.</summary>
    private readonly IRoleDefinitionResolver _roleDefinitionResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzApiResourceRenderer"/> class.
    /// </summary>
    /// <param name="principalMapper">Optional run-scoped principal mapper for condition GUIDs.</param>
    /// <param name="roleDefinitionResolver">Optional run-scoped role resolver for condition GUIDs.</param>
    public AzApiResourceRenderer(IPrincipalMapper? principalMapper = null, IRoleDefinitionResolver? roleDefinitionResolver = null)
        : base("azapi_resource")
    {
        _principalMapper = principalMapper ?? new NullPrincipalMapper();
        _roleDefinitionResolver = roleDefinitionResolver ?? AzureRoleDefinitionResolver.CreateBuiltIn();
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        var metadata = AzApiMetadataExtractor.Extract(change);
        var conditionSection = AzApiConditionSupport.TryBuildConditionSection(
            change, metadata.Type, context, _roleDefinitionResolver, _principalMapper);

        var delegatedMetadata = AzApiCompositionSupport.GetDelegatedTopLevelAttributes(change, MetadataAttributes);
        var filteredMetadata = metadata with
        {
            Name = delegatedMetadata.Contains("name") ? null : metadata.Name,
            ParentId = delegatedMetadata.Contains("parent_id") ? null : metadata.ParentId,
            Location = delegatedMetadata.Contains("location") ? null : metadata.Location
        };

        var renderCustomTags = !change.HasMaskedValuesUnder("tags")
            && (!AzApiCompositionSupport.IsTwoSidedAction(change.Action)
                || !AzApiCompositionSupport.HasChangedOrLargeUnderPrefix(change, "tags", requireDiffForSmall: true));

        bool BaseExcludePath(string path)
            => AzApiCompositionSupport.ShouldExcludeResourcePath(change, path, MetadataAttributes, delegatedMetadata, renderCustomTags);

        var mergePlan = AzApiCompositionSupport.PlanAttributeTableMerge(change, BaseExcludePath);

        var composedRenderer = new DefaultResourceRenderer(new DefaultResourceRendererOptions
        {
            SuppressTagsBadges = true,
            ShouldOpenDetails = (_, _) => conditionSection?.HasWarnings == true,
            RenderPreTableSection = (w, model, ctx) =>
            {
                RenderTypeAndDocs(w, metadata, ctx);
                var renderedTable = RenderResourceMetadataTable(w, filteredMetadata, ctx, model, mergePlan);
                var renderedTags = renderCustomTags && RenderTags(w, metadata);
                AzApiCompositionSupport.WritePreTableTransition(
                    w,
                    renderedTable,
                    renderedTags,
                    !string.IsNullOrWhiteSpace(metadata.Type),
                    mergePlan.HasTwoSidedExtraSmallTable,
                    mergePlan.MergedPaths is not null);
            },
            RenderAdditionalSection = (w, model, ctx) =>
            {
                RenderBody(w, model, ctx, AzApiConditionSupport.GetExcludedBodyPaths(conditionSection));
                AzApiConditionSupport.RenderOptionalConditionSection(w, conditionSection, ctx);
                RenderOutputValues(w, model, ctx);
            },
            ExcludePath = (_, _, path) => BaseExcludePath(path) || (mergePlan.MergedPaths?.Contains(path) ?? false),
            SuppressNoChangesMessage = (_, _) => true
        });

        composedRenderer.Render(writer, change, context);
    }
}
