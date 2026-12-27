using Oocx.TfPlan2Md.HtmlGeneration.Previews;
using Oocx.TfPlan2Md.Reporting;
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
/// <param name="ids">The element ids.</param>
/// <param name="previews">The resource previews, which take the place of a popover for a value that belongs to another
/// <param name="explanations">The popovers that describe an address, or <c>null</c>.</param>
/// resource of the plan and hold what the popover would; <c>null</c> when that view is off.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes every popover kind of the report with the shared value views (docs/features/171-html-output/).")]
internal sealed partial class ValuePopovers(ElementIds ids, ResourcePreviews? previews = null, ExplanationPopovers? explanations = null)
{
    /// <summary>The popovers of each resource being written, innermost last; nested child resources have their own.</summary>
    private readonly Stack<Frame> _frames = new();

    /// <summary>
    /// Starts collecting for a resource.
    /// </summary>
    /// <param name="change">The resource, or <c>null</c> for values outside a card.</param>
    internal void Begin(ResourceChangeModel? change = null) => _frames.Push(new Frame(change));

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
            // The only copy of the full ID in the report. A compact chip's popover also holds
            // the readable form the chip leaves out: type, resource group and subscription.
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", entry.Id)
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
            // The only copy of the whole reference in the report.
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", unknown.Id)
                .Attribute("role", "group").Attribute("aria-label", "Known after apply: " + unknown.Name);
            html.Start("p").Text("Known after apply: ").StartCode(unknown.Value).Attribute("data-copy").Text(unknown.Value).End().End();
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
        foreach (var (part, iconName) in ScopeParts.Of(display))
        {
            if (part.Kind != DisplayPartKind.Code)
            {
                html.Text(part.Text);
                continue;
            }

            if (part.AddressName is { } name)
            {
                WriteAddress(html, part, name);
                continue;
            }

            if (part.Identity is not { Name: not null, Rows: [var identity, ..] } || !_frames.TryPeek(out var frame))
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
    /// Writes an address with its name, and a popover with what is known about it.
    /// </summary>
    private void WriteAddress(HtmlWriter html, DisplayPart part, string name)
    {
        var explanation = explanations?.FindAddress(part.Address!);
        if (explanation is not null)
        {
            Invoker(html, explanation.Id, label: null);
        }

        html.Code(part.Text);
        AddressNameView.Write(html, name);
        if (explanation is not null)
        {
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

        var id = ResourceIdPopover(frame, raw);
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

        var id = ResourceIdPopover(frame, raw!, display, name);
        if (edit is not null)
        {
            html.Start(edit);
        }

        Invoker(html, id, name + ", show details");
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
        var id = ResourceIdPopover(frame, raw);
        if (edit is not null)
        {
            html.Start(edit);
        }

        Invoker(html, id, name + ", show full ID");
        html.Code(name).End();
        if (edit is not null)
        {
            html.End();
        }

        return true;
    }

    /// <summary>
    /// Gets the popover id of a raw resource ID, allocating it on first use: the preview of the resource when the plan has
    /// it, otherwise a popover with the ID.
    /// </summary>
    /// <param name="frame">The resource's popovers.</param>
    /// <param name="raw">The raw resource ID.</param>
    /// <param name="readable">The readable form, when a compact chip opens the popover; otherwise <c>null</c>.</param>
    /// <param name="name">The compact chip's name, or <c>null</c>.</param>
    /// <returns>The popover id.</returns>
    private string ResourceIdPopover(Frame frame, string raw, DisplayValue? readable = null, string? name = null)
    {
        if (previews?.ById(frame.Change, raw) is { } preview)
        {
            preview.AddResourceId(raw, readable);
            return preview.Id;
        }

        var entry = frame.ResourceIds.Find(candidate => string.Equals(candidate.Value, raw, StringComparison.Ordinal));
        if (entry is null)
        {
            entry = new ResourceIdEntry(raw, ids.Next("rid"));
            frame.ResourceIds.Add(entry);
        }

        entry.Readable ??= readable;
        entry.Name ??= name;
        return entry.Id;
    }

    /// <summary>
    /// Starts the button that opens a popover: on hover and keyboard focus (<c>interestfor</c>), and on click or tap.
    /// The click only shows the popover, so a click after hovering does not close it again.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="popoverId">The popover's id.</param>
    /// <param name="label">The button's accessible name, or <c>null</c> when its content names it.</param>
    internal static void Invoker(HtmlWriter html, string popoverId, string? label)
    {
        html.Start("button").Attribute("type", "button").Attribute("interestfor", popoverId)
            .Attribute("popovertarget", popoverId).Attribute("popovertargetaction", "show");
        if (label is not null)
        {
            html.Attribute("aria-label", label);
        }
    }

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
        if (previews?.ById(frame.Change, identity.Id) is { } preview)
        {
            preview.AddIdentity(identity);
            return preview.Id;
        }

        var index = frame.Identities.FindIndex(entry => DisplayIdentity.SameRow(entry.Identity, identity));
        if (index >= 0)
        {
            return frame.Identities[index].Id;
        }

        var id = ids.Next("idp");
        frame.Identities.Add((identity, id));
        return id;
    }

    /// <summary>
    /// The popovers of one resource.
    /// </summary>
    /// <param name="Change">The resource, or <c>null</c> outside a card.</param>
    private sealed record Frame(ResourceChangeModel? Change)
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
