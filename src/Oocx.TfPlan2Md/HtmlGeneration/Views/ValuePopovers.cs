using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Collects the popovers of the report: per resource, one per resolved identity (name shown, ID and source in the
/// popover) and one per Azure resource ID shown in readable form (the full ID, selectable with one click). Every
/// popover invoker of the report is written by <see cref="Invoker"/>.
/// </summary>
/// <remarks>
/// A value cell writes only the invoker button; the resource's popovers are written once per resource, after the
/// identity legend, so a name that appears in several rows costs one popover. Each invoker opens its popover on hover and on keyboard focus (<c>interestfor</c>) and on click or tap
/// (<c>popovertarget</c> with <c>popovertargetaction="show"</c>, so a click after hovering keeps it open). The popover
/// is placed next to its invoker with anchor positioning. All of it works without scripts. Values reach this class
/// only after masking: a masked value is never formatted, so it never gets a popover (R7).
/// Related feature: docs/features/171-html-output/specification.md (§2.5 identity chips and hover popovers),
/// architecture.md (§3.5.1).
/// </remarks>
internal sealed class ValuePopovers(ElementIds ids)
{
    /// <summary>The popovers of each resource being written, innermost last; nested child resources have their own.</summary>
    private readonly Stack<Frame> _frames = new();

    /// <summary>
    /// Starts collecting for a resource.
    /// </summary>
    /// <param name="resourceId">The resource's element id.</param>
    internal void Begin(string resourceId) => _frames.Push(new Frame(resourceId));

    /// <summary>
    /// Writes the popovers collected for the innermost resource since <see cref="Begin"/>.
    /// </summary>
    /// <param name="html">The writer.</param>
    internal void End(HtmlWriter html)
    {
        var frame = _frames.Pop();
        foreach (var (identity, id) in frame.Identities)
        {
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", id).Attribute("role", "group")
                .Attribute("aria-label", "ID of " + identity.Name);
            html.Start("p").Start("strong").Text(identity.Name).End().End();
            html.Start("p").Text("ID ").Start("code").Attribute("data-copy").Text(identity.Id).End().End();
            html.Element("p", "Source: " + identity.Source);
            html.End();
        }

        foreach (var (value, id) in frame.ResourceIds)
        {
            // The only copy of the full ID in the report, so print shows it (data-print).
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", id).Attribute("data-print")
                .Attribute("role", "group").Attribute("aria-label", "Full ID");
            html.Start("p").Text("Full ID ").Start("code").Attribute("data-copy").Text(value).End().End();
            html.End();
        }
    }

    /// <summary>
    /// Writes a formatted value: code parts that show a resolved identity become buttons that open its popover.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="display">The formatted value.</param>
    internal void WriteParts(HtmlWriter html, DisplayValue display)
    {
        foreach (var part in display.Parts)
        {
            if (part.Kind != DisplayPartKind.Code)
            {
                html.Text(part.Text);
                continue;
            }

            var identity = display.Identities.FirstOrDefault(candidate => Shows(part.Text, candidate.Name));
            if (identity is null || !_frames.TryPeek(out var frame))
            {
                html.Code(part.Text);
                continue;
            }

            Invoker(html, IdentityPopover(frame, identity), part.Text + ", show ID");
            html.Code(part.Text).End();
        }
    }

    /// <summary>
    /// Writes the button for the full form of a value shown in readable form, such as an Azure resource ID, when the
    /// readable form leaves part of it out.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="raw">The value as the plan has it.</param>
    /// <param name="display">The formatted value.</param>
    internal void WriteFullValueButton(HtmlWriter html, string? raw, DisplayValue display)
    {
        if (!_frames.TryPeek(out var frame) || string.IsNullOrEmpty(raw) || !IsResourceId(raw)
            || display.Parts.Any(part => part.Text.Contains(raw, StringComparison.Ordinal)))
        {
            return;
        }

        var index = frame.ResourceIds.FindIndex(entry => string.Equals(entry.Value, raw, StringComparison.Ordinal));
        var id = index >= 0 ? frame.ResourceIds[index].Id : ids.Create("rid", frame.ResourceId + " " + HtmlWriterExtensions.Number(frame.ResourceIds.Count));
        if (index < 0)
        {
            frame.ResourceIds.Add((raw, id));
        }

        html.Text(" ");
        Invoker(html, id, "Show full ID");
        html.Text("🔗").End();
    }

    /// <summary>
    /// Starts the button that opens a popover: on hover and keyboard focus (<c>interestfor</c>), and on click or tap.
    /// The click only shows the popover, so a click after hovering does not close it again.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="popoverId">The popover's id.</param>
    /// <param name="label">The button's accessible name.</param>
    internal static void Invoker(HtmlWriter html, string popoverId, string label)
        => html.Start("button").Attribute("type", "button").Attribute("interestfor", popoverId)
            .Attribute("popovertarget", popoverId).Attribute("popovertargetaction", "show").Attribute("aria-label", label);

    /// <summary>
    /// Checks whether a code part shows an identity's name, alone or after its icon.
    /// </summary>
    /// <param name="text">The code part.</param>
    /// <param name="name">The identity name.</param>
    /// <returns><c>true</c> when the part is the name, or an icon, white space and the name.</returns>
    internal static bool Shows(string text, string name)
        => name.Length > 0
            && (string.Equals(text, name, StringComparison.Ordinal)
                || (text.EndsWith(name, StringComparison.Ordinal) && text.Length > name.Length && char.IsWhiteSpace(text[text.Length - name.Length - 1])));

    /// <summary>
    /// Checks whether a value is an Azure resource ID.
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <returns><c>true</c> for a path that starts at a subscription or a provider.</returns>
    private static bool IsResourceId(string value)
        => value.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase) || value.StartsWith("/providers/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the popover id of an identity, allocating it on first use.
    /// </summary>
    /// <param name="frame">The resource's popovers.</param>
    /// <param name="identity">The identity.</param>
    /// <returns>The popover id.</returns>
    private string IdentityPopover(Frame frame, DisplayIdentity identity)
    {
        var index = frame.Identities.FindIndex(entry => DisplayIdentity.SameRow(entry.Identity, identity));
        if (index >= 0)
        {
            return frame.Identities[index].Id;
        }

        var id = ids.Create("idp", frame.ResourceId + " " + HtmlWriterExtensions.Number(frame.Identities.Count));
        frame.Identities.Add((identity, id));
        return id;
    }

    /// <summary>
    /// The popovers of one resource.
    /// </summary>
    /// <param name="ResourceId">The resource's element id, which the popover ids derive from.</param>
    private sealed record Frame(string ResourceId)
    {
        /// <summary>Gets the popover id of each identity, in the order of first use.</summary>
        internal List<(DisplayIdentity Identity, string Id)> Identities { get; } = [];

        /// <summary>Gets the popover id of each raw resource ID, in the order of first use.</summary>
        internal List<(string Value, string Id)> ResourceIds { get; } = [];
    }
}
