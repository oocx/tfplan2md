using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// The state shared by the sections of one HTML report: the writer, the model and the element ids.
/// </summary>
/// <remarks>
/// Module and resource ids are assigned up front in report order, so the navigator at the top can link to sections
/// written later.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.4).
/// </remarks>
internal sealed class HtmlReportContext
{
    /// <summary>The id of each resource, by resource model.</summary>
    private readonly Dictionary<ResourceChangeModel, string> _resourceIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each module section, by module.</summary>
    private readonly Dictionary<ModuleChangeGroup, string> _moduleIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="HtmlReportContext"/> class and assigns the module and resource ids.
    /// </summary>
    /// <param name="writer">The document writer.</param>
    /// <param name="model">The masked review model.</param>
    /// <param name="specialisedResourceTypes">The resource types that have a provider view in the markdown report.</param>
    internal HtmlReportContext(HtmlWriter writer, ReportModel model, IReadOnlySet<string> specialisedResourceTypes)
    {
        Writer = writer;
        Model = model;
        SpecialisedResourceTypes = specialisedResourceTypes;
        foreach (var module in model.ModuleChanges)
        {
            _moduleIds[module] = Ids.Create("m", string.IsNullOrEmpty(module.ModuleAddress) ? "root" : module.ModuleAddress);
            foreach (var change in module.Changes)
            {
                AssignResourceIds(change);
            }
        }
    }

    /// <summary>Gets the document writer.</summary>
    internal HtmlWriter Writer { get; }

    /// <summary>Gets the masked review model.</summary>
    internal ReportModel Model { get; }

    /// <summary>Gets the element id generator.</summary>
    internal ElementIds Ids { get; } = new();

    /// <summary>Gets the resource types that have a provider view in the markdown report, which HTML does not have yet.</summary>
    internal IReadOnlySet<string> SpecialisedResourceTypes { get; }

    /// <summary>
    /// Returns the id of a resource's article.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The id.</returns>
    internal string ResourceId(ResourceChangeModel change) => _resourceIds[change];

    /// <summary>
    /// Returns the id of a module's section.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <returns>The id.</returns>
    internal string ModuleId(ModuleChangeGroup module) => _moduleIds[module];

    /// <summary>
    /// Assigns the ids of a resource and of the child resources merged into it.
    /// </summary>
    /// <param name="change">The resource.</param>
    private void AssignResourceIds(ResourceChangeModel change)
    {
        var key = string.IsNullOrWhiteSpace(change.Deposed) ? change.Address : change.Address + " deposed " + change.Deposed;
        _resourceIds[change] = Ids.Create("r", key);
        foreach (var child in change.MergedChildResources)
        {
            AssignResourceIds(child);
        }
    }
}
