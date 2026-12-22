using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Collects the popovers of the report: per resource, one per resolved identity (name shown, ID and source in the
/// popover), one per Azure resource ID shown in readable form (the full ID, selectable with one click) and one per
/// reference of a value known only after apply (the whole reference). Every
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
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes every popover kind of the report with the shared value views (docs/features/171-html-output/).")]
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
            html.Start("p").Text("ID ").StartCode(identity.Id).Attribute("data-copy").Text(identity.Id).End().End();
            html.Element("p", "Source: " + identity.Source);
            html.End();
        }

        foreach (var entry in frame.ResourceIds)
        {
            // The only copy of the full ID in the report, so print shows it (data-print). A compact chip's popover also
            // holds the readable form the chip leaves out: type, resource group and subscription.
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", entry.Id).Attribute("data-print")
                .Attribute("role", "group").Attribute("aria-label", entry.Readable is null ? "Full ID" : "Details of " + entry.Name);
            if (entry.Readable is not null)
            {
                html.Start("p");
                ValueView.WriteParts(html, entry.Readable);
                html.End();
            }

            html.Start("p").Text("Full ID ").StartCode(entry.Value).Attribute("data-copy").Text(entry.Value).End().End();
            html.End();
        }

        foreach (var unknown in frame.Unknowns)
        {
            // The only copy of the whole reference in the report, so print shows it (data-print).
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", unknown.Id).Attribute("data-print")
                .Attribute("role", "group").Attribute("aria-label", "Known after apply: " + unknown.Name);
            html.Start("p").Text("Known after apply: ").StartCode(unknown.Value).Attribute("data-copy").Text(unknown.Value).End().End();
            html.End();
        }
    }

    /// <summary>
    /// Writes a value that is known only after apply and references a resource as a compact chip: the reference's short
    /// name (<c>⏳ new_a</c>), whose popover holds the whole reference (171 second round of preview feedback, item 3).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="reference">The reference, such as <c>azurerm_ip_group.new_a</c>.</param>
    /// <returns><c>true</c> when the chip was written; <c>false</c> outside a resource.</returns>
    internal bool TryWriteUnknown(HtmlWriter html, string reference)
    {
        if (!_frames.TryPeek(out var frame))
        {
            return false;
        }

        var entry = frame.Unknowns.Find(candidate => string.Equals(candidate.Value, reference, StringComparison.Ordinal));
        if (entry is null)
        {
            entry = new ResourceIdEntry(reference, ids.Create("kaa", frame.ResourceId + " " + HtmlWriterExtensions.Number(frame.Unknowns.Count)))
            {
                Name = KnownAfterApplyChip.ShortName(reference),
            };
            frame.Unknowns.Add(entry);
        }

        var name = entry.Name!;
        var text = KnownAfterApplyChip.Icon + "\u00A0" + name;
        Invoker(html, entry.Id, name + ", known after apply, show reference");
        html.StartCode(text).Attribute("data-kind", "unknown").Text(text).End().End();
        return true;
    }

    /// <summary>
    /// Writes a formatted value: code parts that show a resolved identity become buttons that open its popover.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="display">The formatted value.</param>
    internal void WriteParts(HtmlWriter html, DisplayValue display)
    {
        foreach (var (part, iconName) in ScopeParts.Of(display))
        {
            if (part.Kind != DisplayPartKind.Code)
            {
                html.Text(part.Text);
                continue;
            }

            var identity = display.Identities.FirstOrDefault(candidate => Shows(part.Text, candidate.Name));
            if (identity is null || !_frames.TryPeek(out var frame))
            {
                ScopeParts.WriteCode(html, part.Text, iconName);
                continue;
            }

            Invoker(html, IdentityPopover(frame, identity), ScopeParts.Label(part.Text, iconName) + ", show ID");
            ScopeParts.WriteCode(html, part.Text, iconName);
            html.End();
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

        var id = ResourceIdPopover(frame, raw).Id;
        html.Text(" ");
        Invoker(html, id, "Show full ID");
        html.Text("🔗").End();
    }

    /// <summary>
    /// Returns the name a compact chip shows for an Azure resource ID in readable form: its first code part, the
    /// resource's own name (<c>🆔 ipg-app</c>), when the readable form has more parts than that.
    /// </summary>
    /// <param name="raw">The value as the plan has it.</param>
    /// <param name="display">The formatted value.</param>
    /// <returns>The chip text, or <c>null</c> when the value is not a resource ID with more than one part.</returns>
    internal static string? CompactName(string? raw, DisplayValue? display)
    {
        if (display is null || string.IsNullOrEmpty(raw) || !IsResourceId(raw)
            || display.Parts.Count(part => part.Kind == DisplayPartKind.Code) < 2)
        {
            return null;
        }

        return display.Parts.First(part => part.Kind == DisplayPartKind.Code).Text;
    }

    /// <summary>
    /// Writes an Azure resource ID as one compact chip, the resource's name, whose popover holds the readable form
    /// (type, resource group, subscription) and the full ID. Rule tables use it, where the readable form is too long
    /// for a cell (171 preview feedback 2026-12-21).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="raw">The value as the plan has it.</param>
    /// <param name="display">The formatted value.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <returns><c>true</c> when the chip was written; <c>false</c> when the value has no compact form.</returns>
    internal bool TryWriteCompact(HtmlWriter html, string? raw, DisplayValue? display, string? edit)
    {
        if (CompactName(raw, display) is not { } name || !_frames.TryPeek(out var frame))
        {
            return false;
        }

        var entry = ResourceIdPopover(frame, raw!);
        entry.Readable ??= display;
        entry.Name ??= name;
        if (edit is not null)
        {
            html.Start(edit);
        }

        Invoker(html, entry.Id, name + ", show details");
        html.Code(name).End();
        if (edit is not null)
        {
            html.End();
        }

        return true;
    }

    /// <summary>
    /// Writes a long ID that no formatter names (an Azure DevOps descriptor) as a chip with its start and end, and the
    /// whole ID in the chip's popover, so it never fills a table cell.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="raw">The ID, which is not masked.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <returns><c>false</c> when the value is short enough to show, or outside a resource.</returns>
    internal bool TryWriteShortened(HtmlWriter html, string raw, string? edit)
    {
        const int shown = 40;
        if (raw.Length <= shown || !_frames.TryPeek(out var frame))
        {
            return false;
        }

        var name = raw[..16] + "…" + raw[^8..];
        var entry = ResourceIdPopover(frame, raw);
        if (edit is not null)
        {
            html.Start(edit);
        }

        Invoker(html, entry.Id, name + ", show full ID");
        html.Code(name).End();
        if (edit is not null)
        {
            html.End();
        }

        return true;
    }

    /// <summary>
    /// Gets the popover of a raw resource ID, allocating it on first use.
    /// </summary>
    /// <param name="frame">The resource's popovers.</param>
    /// <param name="raw">The raw resource ID.</param>
    /// <returns>The popover entry.</returns>
    private ResourceIdEntry ResourceIdPopover(Frame frame, string raw)
    {
        var entry = frame.ResourceIds.Find(candidate => string.Equals(candidate.Value, raw, StringComparison.Ordinal));
        if (entry is null)
        {
            entry = new ResourceIdEntry(raw, ids.Create("rid", frame.ResourceId + " " + HtmlWriterExtensions.Number(frame.ResourceIds.Count)));
            frame.ResourceIds.Add(entry);
        }

        return entry;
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

        /// <summary>Gets the popover of each raw resource ID, in the order of first use.</summary>
        internal List<ResourceIdEntry> ResourceIds { get; } = [];

        /// <summary>Gets the popover id of each reference of a value known only after apply, in the order of first use.</summary>
        internal List<ResourceIdEntry> Unknowns { get; } = [];
    }

    /// <summary>
    /// The popover of one raw resource ID, or of one reference of a value known only after apply.
    /// </summary>
    /// <param name="Value">The raw resource ID or the reference.</param>
    /// <param name="Id">The popover's element id.</param>
    private sealed record ResourceIdEntry(string Value, string Id)
    {
        /// <summary>Gets or sets the readable form, when a compact chip opens the popover; otherwise <c>null</c>.</summary>
        internal DisplayValue? Readable { get; set; }

        /// <summary>Gets or sets the compact chip's name, when a chip opens the popover; otherwise <c>null</c>.</summary>
        internal string? Name { get; set; }
    }
}
