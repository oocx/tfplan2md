using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Shortens the readable form of an Azure resource ID for HTML: the words before a resource group or a subscription
/// (<c>in resource group</c>, <c>of subscription</c>, <c>in subscription</c>) are left out, since the icons say it;
/// each of those icons gets its name as accessible name and tooltip instead.
/// </summary>
/// <remarks>
/// <c>IpGroups 🆔 ipg-app in resource group 📁 rg-hub of subscription 🔑 sub</c> becomes
/// <c>IpGroups 🆔 ipg-app 📁 rg-hub 🔑 sub</c>. A connector is left out only where the next code part starts with the
/// icon it names, so other text stays as it is. Markdown keeps the words.
/// Related feature: docs/features/019-azure-resource-id-formatting, docs/features/171-html-output/decisions.md
/// (Handoff 2026-12-21, second round of preview feedback, item 4).
/// </remarks>
internal static class ScopeParts
{
    /// <summary>The icons that a connector names, with their accessible names.</summary>
    private static readonly (string Icon, string Name, string[] Connectors)[] Icons =
    [
        ("📁", "Resource group", ["in resource group"]),
        ("🔑", "Subscription", ["of subscription", "in subscription", "subscription"]),
    ];

    /// <summary>
    /// Returns the parts to write: the parts of the value with the connectors left out, each resource group and
    /// subscription part of such a value with the accessible name of its leading icon.
    /// </summary>
    /// <param name="display">The formatted value.</param>
    /// <returns>The parts with their icon names.</returns>
    internal static List<(DisplayPart Part, string? IconName)> Of(DisplayValue display)
    {
        var parts = new List<(DisplayPart Part, string? IconName)>(display.Parts.Count);
        var shortened = false;
        for (var index = 0; index < display.Parts.Count; index++)
        {
            var part = display.Parts[index];
            var next = index + 1 < display.Parts.Count ? display.Parts[index + 1] : null;
            if (part.Kind == DisplayPartKind.Text && next is { Kind: DisplayPartKind.Code } && Named(next.Text) is { } icon
                && Shorten(part.Text, icon.Connectors, first: index == 0) is { } text)
            {
                shortened = true;
                if (text.Length > 0)
                {
                    parts.Add((part with { Text = text }, null));
                }

                continue;
            }

            parts.Add((part, null));
        }

        // In a value that lost a connector, every resource group and subscription icon carries its name, also one that
        // had no connector before it (a resource group scope starts with its resource group).
        return !shortened ? parts : parts.ConvertAll(item => item.Part.Kind == DisplayPartKind.Code && Named(item.Part.Text) is { } named ? (item.Part, (string?)named.Name) : item);
    }

    /// <summary>
    /// Writes a code part: its leading icon, when it has a name, as an image with that name.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The code part.</param>
    /// <param name="iconName">The icon's name, or <c>null</c> to write the part as it is.</param>
    internal static void WriteCode(HtmlWriter html, string text, string? iconName)
    {
        var space = text.AsSpan().IndexOfAny(' ', '\u00A0');
        if (iconName is null || space <= 0)
        {
            html.Code(text);
            return;
        }

        html.StartCode(text);
        html.Start("span").Attribute("role", "img").Attribute("aria-label", iconName).Attribute("title", iconName).Text(text[..space]).End();
        html.Text(text[space..]).End();
    }

    /// <summary>
    /// Returns the accessible label of a code part with a named icon: the icon's name, then the part's text.
    /// </summary>
    /// <param name="text">The code part.</param>
    /// <param name="iconName">The icon's name, or <c>null</c>.</param>
    /// <returns>The label.</returns>
    internal static string Label(string text, string? iconName)
    {
        var space = text.AsSpan().IndexOfAny(' ', '\u00A0');
        return iconName is null || space <= 0 ? text : iconName + " " + text[(space + 1)..];
    }

    /// <summary>
    /// Returns the named icon a code part starts with.
    /// </summary>
    /// <param name="code">The code part.</param>
    /// <returns>The icon, or <c>null</c>.</returns>
    private static (string Icon, string Name, string[] Connectors)? Named(string code)
    {
        foreach (var icon in Icons)
        {
            if (code.StartsWith(icon.Icon, StringComparison.Ordinal) && code.Length > icon.Icon.Length && code[icon.Icon.Length] is ' ' or '\u00A0')
            {
                return icon;
            }
        }

        return null;
    }

    /// <summary>
    /// Leaves out the connector a text part ends with.
    /// </summary>
    /// <param name="text">The text part.</param>
    /// <param name="connectors">The connectors, longest first.</param>
    /// <param name="first">Whether the part starts the value, so no space is needed before the icon.</param>
    /// <returns>The text without the connector, or <c>null</c> when it does not end with one.</returns>
    private static string? Shorten(string text, string[] connectors, bool first)
    {
        var trimmed = text.TrimEnd();
        if (trimmed.Length == text.Length)
        {
            return null;
        }

        foreach (var connector in connectors)
        {
            if (!trimmed.EndsWith(connector, StringComparison.Ordinal))
            {
                continue;
            }

            var rest = trimmed[..^connector.Length];
            if (rest.Length > 0 && !char.IsWhiteSpace(rest[^1]))
            {
                continue;
            }

            rest = rest.TrimEnd();
            if (rest.Length > 0)
            {
                return rest + " ";
            }

            return first ? string.Empty : " ";
        }

        return null;
    }
}
