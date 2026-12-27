using Oocx.TfPlan2Md.HtmlGeneration.Assets;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// The ids of the toolbar's controls. The stylesheet and the script refer to them by these exact names, so they are
/// fixed and reserved before any id is derived from an address.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.1 interactivity techniques).
/// </remarks>
internal static class ToolbarIds
{
    /// <summary>The popover with the filters.</summary>
    internal const string FiltersPanel = "filters";

    /// <summary>The popover with the view options.</summary>
    internal const string ViewPanel = "view";

    /// <summary>The "only resources with findings" checkbox.</summary>
    internal const string FindingsOnly = "ff";

    /// <summary>The "hide resources with the same change" checkbox.</summary>
    internal const string HideSame = "fs";

    /// <summary>The search field, shown by the script.</summary>
    internal const string Search = "search";

    /// <summary>The "changed attributes only" checkbox.</summary>
    internal const string ChangedOnly = "xc";

    /// <summary>The keyboard help, shown by the script.</summary>
    internal const string KeyboardHelp = "keys";

    /// <summary>The section radios: as rendered, all open, all closed.</summary>
    internal static readonly string[] Sections = ["xs-default", "xs-open", "xs-closed"];

    /// <summary>The diff layout radios: inline, side by side.</summary>
    internal static readonly string[] DiffLayouts = ["xd-inline", "xd-split"];

    /// <summary>The theme radios: auto, light, dark.</summary>
    internal static readonly string[] Themes = ["xt-auto", "xt-light", "xt-dark"];

    /// <summary>Gets every fixed id of the toolbar, the slot ids of the facet filters included.</summary>
    internal static IEnumerable<string> All =>
        new[] { FiltersPanel, ViewPanel, FindingsOnly, HideSame, Search, ChangedOnly, KeyboardHelp }
            .Concat(Sections).Concat(DiffLayouts).Concat(Themes)
            .Concat(ResourceFacetKeys.ActionGroups.Select(Action))
            .Concat(Slots("fm", EmbeddedStylesheet.ModuleSlots))
            .Concat(Slots("fp", EmbeddedStylesheet.ProviderSlots))
            .Concat(Slots("ft", EmbeddedStylesheet.TypeSlots));

    /// <summary>
    /// Gets the id of an action group's checkbox.
    /// </summary>
    /// <param name="group">The action group.</param>
    /// <returns>The id.</returns>
    internal static string Action(string group) => "fa-" + group;

    /// <summary>
    /// Gets the id of a facet slot's checkbox.
    /// </summary>
    /// <param name="prefix">The facet prefix: <c>fm</c>, <c>fp</c> or <c>ft</c>.</param>
    /// <param name="slot">The slot.</param>
    /// <returns>The id.</returns>
    internal static string Slot(string prefix, int slot) => prefix + "-" + HtmlWriterExtensions.Number(slot);

    /// <summary>
    /// Lists the ids of a facet's slots.
    /// </summary>
    /// <param name="prefix">The facet prefix.</param>
    /// <param name="count">The number of slots.</param>
    /// <returns>The ids.</returns>
    private static IEnumerable<string> Slots(string prefix, int count) => Enumerable.Range(0, count).Select(slot => Slot(prefix, slot));
}
