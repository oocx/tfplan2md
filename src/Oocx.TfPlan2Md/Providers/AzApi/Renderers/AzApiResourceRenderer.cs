using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers;

namespace Oocx.TfPlan2Md.Providers.AzApi.Renderers;

/// <summary>
/// Renders <c>azapi_resource</c> resources, with a role assignment condition in its own section.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
/// </summary>
internal sealed class AzApiResourceRenderer : AzApiRendererBase
{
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

        // A role assignment condition gets its own section; its warnings decide whether the resource opens (W6).
        var conditionInput = AzApiRoleAssignmentConditionInput.TryCreate(change, metadata.Type);
        var hasCondition = conditionInput?.HasCondition == true;
        var conditionSection = hasCondition
            ? ConditionSectionBuilder.Build(conditionInput!, context, _roleDefinitionResolver, _principalMapper)
            : null;

        RenderDetailsOpen(writer, change, context, conditionSection?.HasWarnings == true);
        RenderTypeAndDocs(writer, metadata, context);
        ImportPriorStateNoteRenderer.Render(writer, change);
        ForgetActionNoteRenderer.Render(writer, change);
        RenderResourceMetadataTable(writer, metadata, context);
        RenderTags(writer, metadata);
        RenderBody(writer, change, context, hasCondition ? AzApiRoleAssignmentConditionInput.ExcludedPaths : null);
        if (conditionSection is not null)
        {
            writer.BlankLine();
            ConditionSectionRenderer.Render(writer, conditionSection, context);
        }

        RenderOutputValues(writer, change, context);

        writer.BlankLine();
        writer.DetailsClose();
        writer.BlankLine();
    }
}
