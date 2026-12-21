namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Shorthands for the element patterns the report repeats. They only combine <see cref="HtmlWriter"/> calls, so
/// everything they write is still encoded.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.4 <c>HtmlWriter</c>, §3.5.2 markup).
/// </remarks>
internal static class HtmlWriterExtensions
{
    /// <summary>
    /// Writes an element that holds only text.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The element name.</param>
    /// <param name="text">The plain text.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Element(this HtmlWriter html, string name, string text)
        => html.Start(name).Text(text).End();

    /// <summary>
    /// Writes an element with a class that holds only text.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The element name.</param>
    /// <param name="cssClass">The class.</param>
    /// <param name="text">The plain text.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Element(this HtmlWriter html, string name, string cssClass, string text)
        => html.Start(name).Attribute("class", cssClass).Text(text).End();

    /// <summary>
    /// Writes a value as data: a <c>&lt;code&gt;</c> element ("Data is Code, Labels are Text").
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The value.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Code(this HtmlWriter html, string text)
        => html.StartCode(text).Text(text).End();

    /// <summary>
    /// Opens a <c>&lt;code&gt;</c> element for a value, with <c>data-wrap</c> when the value may wrap. A short token
    /// (an IP address, CIDR, port, enum value or name) never breaks inside itself; a value with words breaks between
    /// them, and only a value with a very long word may break inside it (171 feedback 2026-12-21).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The text the element will hold, which decides the wrapping.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter StartCode(this HtmlWriter html, string text)
    {
        html.Start("code");
        if (CodeWrap.Of(text) is { } wrap)
        {
            html.Attribute("data-wrap", wrap);
        }

        return html;
    }

    /// <summary>
    /// Opens an element with a class.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The element name.</param>
    /// <param name="cssClass">The class.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Start(this HtmlWriter html, string name, string cssClass)
        => html.Start(name).Attribute("class", cssClass);

    /// <summary>
    /// Writes a heading with an id, so the navigator and <c>aria-labelledby</c> can point at it.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="level">The heading level, 1 to 6.</param>
    /// <param name="id">The element id.</param>
    /// <param name="text">The heading text.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Heading(this HtmlWriter html, int level, string id, string text)
        => html.Start(HeadingName(level)).Attribute("id", id).Text(text).End();

    /// <summary>
    /// Writes an in-page link.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="targetId">The id of the target element.</param>
    /// <param name="text">The link text.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Link(this HtmlWriter html, string targetId, string text)
        => html.Start("a").Attribute("href", "#" + targetId).Text(text).End();

    /// <summary>
    /// Writes a count as text, formatted the same in every culture.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="count">The count.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter Count(this HtmlWriter html, int count)
        => html.Text(count.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    /// Returns the element name of a heading level.
    /// </summary>
    /// <param name="level">The level, 1 to 6.</param>
    /// <returns>The element name.</returns>
    internal static string HeadingName(int level) => level switch
    {
        1 => "h1",
        2 => "h2",
        3 => "h3",
        4 => "h4",
        5 => "h5",
        6 => "h6",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Heading levels are 1 to 6."),
    };

    /// <summary>
    /// Formats a number for an attribute or id.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The invariant digits.</returns>
    internal static string Number(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
