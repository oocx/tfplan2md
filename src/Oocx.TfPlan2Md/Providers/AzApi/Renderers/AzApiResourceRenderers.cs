using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Payloads;

namespace Oocx.TfPlan2Md.Providers.AzApi.Renderers;

/// <summary>
/// Base class for AzApi resource renderers providing shared header, metadata, body, and output helpers.
/// Related features: docs/features/107-remove-scriban/specification.md,
/// docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal abstract class AzApiRendererBase(string resourceType) : IResourceRenderer
{
    /// <summary>Provider used for type formatting in AzAPI metadata.</summary>
    private const string AzApiProviderName = "azapi";

    /// <summary>Attribute name for the resource output payload.</summary>
    private const string OutputPropertyName = "output";

    /// <summary>Heading for output values tables.</summary>
    private const string OutputValuesHeading = "Output Values";

    /// <summary>Action identifier for replace operations.</summary>
    private const string ReplaceAction = "replace";

    /// <summary>Provider used for Azure ID-aware value formatting.</summary>
    private const string AzureRmProviderName = "azurerm";

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc />
    public abstract void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context);

    /// <summary>
    /// Renders common type and API documentation section.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="metadata">Extracted AzAPI metadata.</param>
    /// <param name="context">Render context.</param>
    protected static void RenderTypeAndDocs(MarkdownWriter writer, AzApiMetadata metadata, IRenderContext context)
    {
        if (!string.IsNullOrWhiteSpace(metadata.Type))
        {
            var typeText = MarkdownHelpers.FormatAttributeValueTableWithRegistryResource(
                "type",
                metadata.Type,
                AzApiProviderName,
                null,
                context.ValueFormatterRegistry,
                context.IconProviderRegistry);
            writer.Paragraph($"**Type:** {typeText}");
        }

        var docUrl = AzureApiDocumentationMapper.GetDocumentationUrl(metadata.Type);
        if (!string.IsNullOrWhiteSpace(docUrl))
        {
            writer.BlankLine();
            writer.Paragraph($"📚\u00A0[View API Documentation]({MarkdownHelpers.EscapeMarkdown(docUrl)})");
        }
    }

    /// <summary>
    /// Renders metadata table for azapi_resource, optionally merging single-sided small attributes into the same table.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="metadata">Filtered AzAPI metadata.</param>
    /// <param name="context">Render context.</param>
    /// <param name="change">Optional resource change model when merging extra single-sided small attributes.</param>
    /// <param name="mergePlan">Optional merge plan containing single-sided small attributes to append.</param>
    /// <returns><c>true</c> if a table was written; otherwise <c>false</c>.</returns>
    protected static bool RenderResourceMetadataTable(
        MarkdownWriter writer,
        AzApiMetadata metadata,
        IRenderContext context,
        ResourceChangeModel? change = null,
        AzApiCompositionSupport.AzApiTableMergePlan? mergePlan = null)
    {
        var hasExtras = change is not null && mergePlan is { ExtraSmallAttributes.Count: > 0 };
        if (string.IsNullOrWhiteSpace(metadata.Name)
            && string.IsNullOrWhiteSpace(metadata.ParentId)
            && string.IsNullOrWhiteSpace(metadata.Location)
            && !hasExtras)
        {
            return false;
        }

        writer.BlankLine();
        writer.Raw("| Attribute | Value |\n");
        writer.Raw("|-----------|-------|\n");

        WriteMetadataRow(writer, "name", metadata.Name, AzApiProviderName, context);
        WriteMetadataRow(writer, "parent_id", metadata.ParentId, AzureRmProviderName, context);
        WriteMetadataRow(writer, "location", metadata.Location, AzApiProviderName, context);
        if (hasExtras)
        {
            AzApiCompositionSupport.WriteExtraSingleSidedRows(writer, change!, mergePlan!, context);
        }

        return true;
    }

    /// <summary>
    /// Renders resource_id table for azapi_update_resource, optionally merging single-sided small attributes into the same table.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="metadata">Filtered AzAPI metadata.</param>
    /// <param name="context">Render context.</param>
    /// <param name="change">Optional resource change model when merging extra single-sided small attributes.</param>
    /// <param name="mergePlan">Optional merge plan containing single-sided small attributes to append.</param>
    /// <returns><c>true</c> if a table was written; otherwise <c>false</c>.</returns>
    protected static bool RenderResourceIdTable(
        MarkdownWriter writer,
        AzApiMetadata metadata,
        IRenderContext context,
        ResourceChangeModel? change = null,
        AzApiCompositionSupport.AzApiTableMergePlan? mergePlan = null)
    {
        var hasExtras = change is not null && mergePlan is { ExtraSmallAttributes.Count: > 0 };
        if (string.IsNullOrWhiteSpace(metadata.ResourceId) && !hasExtras)
        {
            return false;
        }

        writer.BlankLine();
        writer.Raw("| Attribute | Value |\n");
        writer.Raw("|-----------|-------|\n");
        WriteMetadataRow(writer, "resource_id", metadata.ResourceId, AzureRmProviderName, context);
        if (hasExtras)
        {
            AzApiCompositionSupport.WriteExtraSingleSidedRows(writer, change!, mergePlan!, context);
        }

        return true;
    }

    /// <summary>
    /// Writes a single AzApi metadata attribute row when non-empty.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="attributeName">Metadata attribute key.</param>
    /// <param name="rawValue">Raw metadata value.</param>
    /// <param name="providerName">Provider name controlling formatter matching.</param>
    /// <param name="context">Render context.</param>
    private static void WriteMetadataRow(
        MarkdownWriter writer,
        string attributeName,
        string? rawValue,
        string providerName,
        IRenderContext context)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return;
        }

        var formatted = MarkdownHelpers.FormatAttributeValueTableWithRegistryResource(
            attributeName,
            rawValue,
            providerName,
            null,
            context.ValueFormatterRegistry,
            context.IconProviderRegistry);
        writer.Raw($"| {attributeName} | {formatted} |\n");
    }

    /// <summary>
    /// Renders tags badge section in multiline format.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="metadata">Extracted AzAPI metadata.</param>
    /// <returns><c>true</c> if tags were written; otherwise <c>false</c>.</returns>
    protected static bool RenderTags(MarkdownWriter writer, AzApiMetadata metadata)
    {
        if (metadata.Tags is null || metadata.Tags.Count == 0)
        {
            return false;
        }

        writer.BlankLine();
        writer.Paragraph("**🏷️\u00A0Tags:**");
        foreach (var (key, value) in metadata.Tags)
        {
            writer.Paragraph($" `{MarkdownHelpers.EscapeMarkdown(key)}: {MarkdownHelpers.EscapeMarkdown(value)}`");
        }

        return true;
    }

    /// <summary>
    /// Renders AzAPI body section according to action.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Render context.</param>
    /// <param name="excludedPaths">Body paths shown in their own section, or <c>null</c>.</param>
    protected static void RenderBody(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context, IReadOnlySet<string>? excludedPaths = null)
    {
        AzApiMetadataExtractor.TryGetProperty(change.AfterJson, "body", out var afterBody);
        AzApiMetadataExtractor.TryGetProperty(change.BeforeJson, "body", out var beforeBody);

        var afterSensitiveBody = AzApiMetadataExtractor.AttributeSensitivity(change.AfterSensitive, "body");
        var beforeSensitiveBody = AzApiMetadataExtractor.AttributeSensitivity(change.BeforeSensitive, "body");

        if (change.Action is ReplaceAction or TerraformActions.ReplaceKeep && beforeBody is not null && afterBody is not null)
        {
            AzApiBodyRenderer.RenderUpdateBody(
                writer,
                "Body (replacing existing resource)",
                beforeBody,
                afterBody,
                beforeSensitiveBody,
                afterSensitiveBody,
                context,
                excludedPaths);
            return;
        }

        if (change.Action is "create" or ReplaceAction or TerraformActions.ReplaceKeep)
        {
            if (afterBody is null)
            {
                writer.Paragraph("*Body: (empty)*");
                return;
            }

            var heading = change.Action is ReplaceAction or TerraformActions.ReplaceKeep ? "Body (replacing existing resource)" : "Body";
            AzApiBodyRenderer.RenderCreateDeleteBody(writer, heading, afterBody, afterSensitiveBody, context, excludedPaths);
            return;
        }

        if (change.Action == "update")
        {
            if (beforeBody is null || afterBody is null)
            {
                writer.Paragraph("*Body: (no changes or missing data)*");
                return;
            }

            AzApiBodyRenderer.RenderUpdateBody(writer, "Body Changes", beforeBody, afterBody, beforeSensitiveBody, afterSensitiveBody, context, excludedPaths);
            return;
        }

        if (change.Action is "delete" or TerraformActions.Forget)
        {
            if (beforeBody is null)
            {
                writer.Paragraph("*Body: (empty)*");
                return;
            }

            var heading = change.Action == TerraformActions.Forget
                ? "Body (removed from state)"
                : "Body (being deleted)";
            AzApiBodyRenderer.RenderCreateDeleteBody(writer, heading, beforeBody, beforeSensitiveBody, context, excludedPaths);
        }
    }

    /// <summary>
    /// Renders output-values section.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Render context.</param>
    [SuppressMessage("Maintainability", "CA1502:Avoid excessive complexity", Justification = "Action-specific output rendering mirrors historical azapi template behavior.")]
    [SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high", Justification = "Preserves template-compatible branch behavior for create/update/delete output-values rendering.")]
    protected static void RenderOutputValues(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        AzApiMetadataExtractor.TryGetProperty(change.BeforeJson, OutputPropertyName, out var beforeOutput);
        AzApiMetadataExtractor.TryGetProperty(change.AfterJson, OutputPropertyName, out var afterOutput);

        var beforeSensitiveOutput = AzApiMetadataExtractor.AttributeSensitivity(change.BeforeSensitive, OutputPropertyName);
        var afterSensitiveOutput = AzApiMetadataExtractor.AttributeSensitivity(change.AfterSensitive, OutputPropertyName);

        AzApiMetadataExtractor.TryGetProperty(change.AfterUnknown, OutputPropertyName, out var outputUnknown);

        var hasBeforeOutput = beforeOutput is not null;
        var hasAfterOutput = afterOutput is not null;

        if (!hasBeforeOutput && !hasAfterOutput)
        {
            return;
        }

        if (change.Action is "create" or ReplaceAction or TerraformActions.ReplaceKeep)
        {
            if (IsUnknown(outputUnknown))
            {
                if (hasBeforeOutput && change.Action is ReplaceAction or TerraformActions.ReplaceKeep)
                {
                    AzApiBodyRenderer.RenderCreateDeleteBody(writer, OutputValuesHeading, beforeOutput!, beforeSensitiveOutput, context);
                    writer.Paragraph("_Output values are not known until after apply._");
                }

                return;
            }

            if (hasBeforeOutput && hasAfterOutput)
            {
                AzApiBodyRenderer.RenderUpdateBody(writer, OutputValuesHeading, beforeOutput!, afterOutput!, beforeSensitiveOutput, afterSensitiveOutput, context);
                return;
            }

            if (hasAfterOutput)
            {
                AzApiBodyRenderer.RenderCreateDeleteBody(writer, OutputValuesHeading, afterOutput!, afterSensitiveOutput, context);
            }

            return;
        }

        if (change.Action == "update")
        {
            if (hasBeforeOutput && hasAfterOutput)
            {
                AzApiBodyRenderer.RenderUpdateBody(writer, OutputValuesHeading, beforeOutput!, afterOutput!, beforeSensitiveOutput, afterSensitiveOutput, context);
            }
            else if (hasAfterOutput)
            {
                AzApiBodyRenderer.RenderCreateDeleteBody(writer, OutputValuesHeading, afterOutput!, afterSensitiveOutput, context);
            }
            else
            {
                AzApiBodyRenderer.RenderCreateDeleteBody(writer, OutputValuesHeading, beforeOutput!, beforeSensitiveOutput, context);
            }

            return;
        }

        if (change.Action is "delete" or TerraformActions.Forget && hasBeforeOutput)
        {
            AzApiBodyRenderer.RenderCreateDeleteBody(writer, OutputValuesHeading, beforeOutput!, beforeSensitiveOutput, context);
        }
    }

    /// <summary>
    /// Checks whether an output-unknown marker is present.
    /// </summary>
    /// <param name="outputUnknown">Output unknown marker value.</param>
    /// <returns><c>true</c> when unknown; otherwise <c>false</c>.</returns>
    private static bool IsUnknown(object? outputUnknown)
    {
        return outputUnknown switch
        {
            true => true,
            bool value => value,
            _ => false
        };
    }
}

/// <summary>
/// Renders <c>azapi_update_resource</c> resources by composing metadata, body, and output sections onto
/// <see cref="DefaultResourceRenderer"/>.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Composes metadata, body and output sections from the shared AzAPI helpers.")]
internal sealed class AzApiUpdateResourceRenderer : AzApiRendererBase
{
    /// <summary>Metadata attributes managed in the pre-table header when small and unchanged.</summary>
    private static readonly HashSet<string> MetadataAttributes = new(StringComparer.Ordinal) { "type", "resource_id" };

    /// <summary>
    /// Initializes a new instance of the <see cref="AzApiUpdateResourceRenderer"/> class.
    /// </summary>
    public AzApiUpdateResourceRenderer()
        : base("azapi_update_resource")
    {
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        var metadata = AzApiMetadataExtractor.Extract(change);
        var delegated = AzApiAttributeOwnership.GetDelegatedTopLevelAttributes(change, MetadataAttributes);
        var filteredMetadata = delegated.Contains("resource_id") ? metadata with { ResourceId = null } : metadata;

        bool BaseExcludePath(string path)
            => PayloadPaths.MatchesPathPrefix(path, "body")
               || PayloadPaths.MatchesPathPrefix(path, "output")
               || (MetadataAttributes.Contains(path) && !delegated.Contains(path));

        var mergePlan = AzApiCompositionSupport.PlanAttributeTableMerge(change, BaseExcludePath);

        var composedRenderer = new DefaultResourceRenderer(new DefaultResourceRendererOptions
        {
            RenderPreTableSection = (w, model, ctx) =>
            {
                RenderTypeAndDocs(w, metadata, ctx);
                var renderedIdTable = RenderResourceIdTable(w, filteredMetadata, ctx, model, mergePlan);
                AzApiCompositionSupport.WritePreTableTransition(
                    w,
                    renderedIdTable,
                    renderedTags: false,
                    !string.IsNullOrWhiteSpace(metadata.Type),
                    mergePlan.HasTwoSidedExtraSmallTable,
                    mergePlan.MergedPaths is not null);
            },
            RenderAdditionalSection = (w, model, ctx) =>
            {
                RenderBody(w, model, ctx);
                RenderOutputValues(w, model, ctx);
            },
            ExcludePath = (_, _, path) => BaseExcludePath(path) || (mergePlan.MergedPaths?.Contains(path) ?? false),
            SuppressNoChangesMessage = (_, _) => true
        });

        composedRenderer.Render(writer, change, context);
    }
}

/// <summary>
/// Renders pseudo output-values rows represented by <c>azapi_output_values</c> via
/// <see cref="DefaultResourceRenderer"/> composition.
/// </summary>
internal sealed class AzApiOutputValuesRenderer : AzApiRendererBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AzApiOutputValuesRenderer"/> class.
    /// </summary>
    public AzApiOutputValuesRenderer()
        : base("azapi_output_values")
    {
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        var composedRenderer = new DefaultResourceRenderer(new DefaultResourceRendererOptions
        {
            RenderAdditionalSection = (w, model, ctx) => RenderOutputValues(w, model, ctx),
            ExcludePath = (_, _, path) => PayloadPaths.MatchesPathPrefix(path, "output"),
            SuppressNoChangesMessage = (_, _) => true
        });

        composedRenderer.Render(writer, change, context);
    }
}
