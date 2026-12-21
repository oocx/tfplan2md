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
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "The report-wide state every section reads: model, writer, ids, values, facets and popovers (docs/features/171-html-output/).")]
internal sealed class HtmlReportContext
{
    /// <summary>The fixed ids of the report's sections, reserved before any id is derived from an address.</summary>
    private static readonly string[] FixedIds =
    [
        "navigator-heading", "summary-heading", "code-analysis-heading", "changes-heading", "other-findings-heading",
        "other-actions-heading", "drift-heading", "plan-inputs-heading", "refactoring-heading", "debug-heading",
    ];

    /// <summary>The id of each resource, by resource model.</summary>
    private readonly Dictionary<ResourceChangeModel, string> _resourceIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each module section, by module.</summary>
    private readonly Dictionary<ModuleChangeGroup, string> _moduleIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each module heading, by module.</summary>
    private readonly Dictionary<ModuleChangeGroup, string> _moduleHeadingIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The large rows of each resource in display order, by resource model.</summary>
    private readonly Dictionary<ResourceChangeModel, List<AttributeChangeModel>> _largeRows = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each large value, by attribute row.</summary>
    private readonly Dictionary<AttributeChangeModel, string> _largeValueIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each large value's hover preview, by attribute row.</summary>
    private readonly Dictionary<AttributeChangeModel, string> _largePreviewIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The popovers, created on first use.</summary>
    private Views.ValuePopovers? _popovers;

    /// <summary>The port explanations, created on first use.</summary>
    private Views.PortPopovers? _ports;

    /// <summary>
    /// Initializes a new instance of the <see cref="HtmlReportContext"/> class and assigns the module and resource ids.
    /// </summary>
    /// <param name="writer">The document writer.</param>
    /// <param name="model">The masked review model.</param>
    /// <param name="specialisedResourceTypes">The resource types that have a provider view in the markdown report.</param>
    /// <param name="values">The value formatting and provider secret rules.</param>
    /// <param name="views">The provider HTML views, by resource type; <c>null</c> for none.</param>
    /// <remarks>
    /// Every id the document uses is reserved or created here, through one <see cref="ElementIds"/>, so an id derived
    /// from one address can never equal an id derived from another.
    /// </remarks>
    internal HtmlReportContext(
        HtmlWriter writer,
        ReportModel model,
        IReadOnlySet<string> specialisedResourceTypes,
        HtmlValues values,
        IReadOnlyDictionary<string, Views.IHtmlResourceView>? views = null)
    {
        Writer = writer;
        Views = views ?? new Dictionary<string, Views.IHtmlResourceView>(StringComparer.OrdinalIgnoreCase);
        Values = values;
        Model = model;
        SpecialisedResourceTypes = specialisedResourceTypes;
        // The toolbar's fixed ids (Sections.ToolbarIds) need no reservation: every derived id starts with a prefix of its
        // own (r-, m-, mh-, lv-, lvd-, lvp-, idp-, rid-, fnd-, pt-) that no toolbar id uses.
        foreach (var fixedId in FixedIds)
        {
            Ids.Reserve(fixedId);
        }

        Facets = new ReportFacets(model);

        foreach (var module in model.ModuleChanges)
        {
            var moduleKey = string.IsNullOrEmpty(module.ModuleAddress) ? "root" : module.ModuleAddress;
            _moduleIds[module] = Ids.Create("m", moduleKey);
            _moduleHeadingIds[module] = Ids.Create("mh", moduleKey);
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

    /// <summary>Gets the value formatting and identifier legends.</summary>
    internal HtmlValues Values { get; }

    /// <summary>Gets the element id generator.</summary>
    internal ElementIds Ids { get; } = new();

    /// <summary>Gets the provider HTML views, by resource type.</summary>
    internal IReadOnlyDictionary<string, Views.IHtmlResourceView> Views { get; }

    /// <summary>Gets the resource types that have a provider view in the markdown report, which HTML does not have yet.</summary>
    internal IReadOnlySet<string> SpecialisedResourceTypes { get; }

    /// <summary>Gets the identity, full-ID and findings popovers of the resource being written.</summary>
    internal Views.ValuePopovers Popovers => _popovers ??= new Views.ValuePopovers(Ids);

    /// <summary>Gets the port explanations, written once at the end of the report.</summary>
    internal Views.PortPopovers Ports => _ports ??= new Views.PortPopovers(Ids);

    /// <summary>Gets the filter values of the report and the slot of each module, provider and type.</summary>
    internal ReportFacets Facets { get; }

    /// <summary>
    /// Writes the filter attributes of a resource card and starts collecting its popovers, which
    /// <see cref="Views.IdentityLegendView"/> writes after the legend.
    /// </summary>
    /// <param name="change">The resource change whose article start tag is open.</param>
    /// <param name="id">The article's id.</param>
    internal void BeginResource(ResourceChangeModel change, string id)
    {
        ResourceFacetKeys.WriteAttributes(Writer, Facets, change);
        Popovers.Begin(id);
    }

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
    /// Returns the id of a module's heading.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <returns>The id.</returns>
    internal string ModuleHeadingId(ModuleChangeGroup module) => _moduleHeadingIds[module];

    /// <summary>
    /// Returns whether a value must show as <c>(sensitive)</c>: Terraform marks it sensitive, or a provider always hides
    /// it.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="row">The attribute row.</param>
    /// <returns><c>true</c> when the value is hidden.</returns>
    internal bool IsMasked(ResourceChangeModel change, AttributeChangeModel row)
        => Values.IsMasked(change, row);

    /// <summary>
    /// Returns the large rows of a resource in display order. A hidden value is never large: its row shows
    /// <c>(sensitive)</c> in the table.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The rows.</returns>
    internal IReadOnlyList<AttributeChangeModel> LargeRows(ResourceChangeModel change) => _largeRows[change];

    /// <summary>
    /// Returns the id of a large value's element.
    /// </summary>
    /// <param name="row">The large attribute row.</param>
    /// <returns>The id.</returns>
    internal string LargeValueId(AttributeChangeModel row) => _largeValueIds[row];

    /// <summary>
    /// Returns the id of a large value's hover preview, which the attribute table's links show.
    /// </summary>
    /// <param name="row">The large attribute row.</param>
    /// <returns>The id.</returns>
    internal string LargePreviewId(AttributeChangeModel row) => _largePreviewIds[row];

    /// <summary>
    /// Assigns the ids of a resource and of the child resources merged into it.
    /// </summary>
    /// <param name="change">The resource.</param>
    private void AssignResourceIds(ResourceChangeModel change)
    {
        var key = string.IsNullOrWhiteSpace(change.Deposed) ? change.Address : change.Address + " deposed " + change.Deposed;
        _resourceIds[change] = Ids.Create("r", key);
        AssignLargeValueIds(change, key);

        foreach (var child in change.MergedChildResources)
        {
            AssignResourceIds(child);
        }
    }

    /// <summary>
    /// Assigns the ids of a resource's large values.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="key">The text the ids are derived from.</param>
    private void AssignLargeValueIds(ResourceChangeModel change, string key)
    {
        var largeRows = change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Concat(change.SecondaryAttributeChanges)
            .Where(row => row.IsLarge && !IsMasked(change, row))
            .ToList();
        _largeRows[change] = largeRows;
        for (var index = 0; index < largeRows.Count; index++)
        {
            var rowKey = key + " " + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _largeValueIds.TryAdd(largeRows[index], Ids.Create("lv", rowKey));
            _largePreviewIds.TryAdd(largeRows[index], Ids.Create("lvp", rowKey));
        }
    }

    /// <summary>
    /// Registers another form of a resource, such as one with a JSON text attribute expanded into rows, so a provider view
    /// can write its rows with the shared views: it belongs to the same card, and its large values get ids of their own.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="expanded">Its other form.</param>
    internal void RegisterExpanded(ResourceChangeModel change, ResourceChangeModel expanded)
    {
        _resourceIds[expanded] = ResourceId(change);
        AssignLargeValueIds(expanded, change.Address + " expanded");
    }
}
