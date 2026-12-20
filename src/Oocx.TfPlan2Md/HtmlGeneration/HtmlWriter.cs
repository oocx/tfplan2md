using System.Text;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Writes an HTML document element by element. Text and attribute values are always encoded, so plan data can never
/// become markup; there is no method that appends a caller's string unchanged except <see cref="TrustedRaw"/>, which
/// only the embedded assets may call (an architecture test enforces this).
/// </summary>
/// <remarks>
/// The writer also refuses the parts of HTML the report must never contain (R4, R7): elements that load or run
/// something (<c>script</c>, <c>style</c>, <c>link</c>, <c>iframe</c>, …), event handler attributes, inline
/// <c>style</c> attributes (the CSP allows only the hashed stylesheet) and URLs other than in-page fragment links.
/// Sensitive-value tokens are resolved to <c>(sensitive)</c> before encoding, so no rendering path can forget it.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, <c>HtmlWriter</c> and Security).
/// </remarks>
internal sealed class HtmlWriter
{
    /// <summary>The document being written.</summary>
    private readonly StringBuilder _html = new();

    /// <summary>The names of the elements that are open, innermost last, so <see cref="End"/> writes the right end tag.</summary>
    private readonly List<string> _openElements = [];

    /// <summary>Whether the last start tag still waits for its closing <c>&gt;</c>, so attributes can be added.</summary>
    private bool _startTagPending;

    /// <summary>
    /// Writes the HTML5 doctype. It must come first, because anything before it switches browsers to quirks mode.
    /// </summary>
    /// <returns>This writer.</returns>
    /// <exception cref="InvalidOperationException">Something was written already.</exception>
    internal HtmlWriter Doctype()
    {
        if (_html.Length > 0)
        {
            throw new InvalidOperationException("The doctype must be the first thing in the document.");
        }

        _html.Append("<!DOCTYPE html>");
        return this;
    }

    /// <summary>
    /// Opens an element with content. Close it with <see cref="End"/>.
    /// </summary>
    /// <param name="name">A lowercase element name.</param>
    /// <returns>This writer.</returns>
    /// <exception cref="ArgumentException">The name is invalid, refused or a void element.</exception>
    internal HtmlWriter Start(string name)
    {
        ValidateElementName(name);
        if (IsVoidElement(name))
        {
            throw new ArgumentException($"<{name}> has no content; write it with {nameof(Void)}.", nameof(name));
        }

        WriteStartTag(name);
        _openElements.Add(name);
        return this;
    }

    /// <summary>
    /// Writes a void element (such as <c>meta</c> or <c>br</c>), which has attributes but no content or end tag.
    /// </summary>
    /// <param name="name">A lowercase void element name.</param>
    /// <returns>This writer.</returns>
    /// <exception cref="ArgumentException">The name is invalid, refused or not a void element.</exception>
    internal HtmlWriter Void(string name)
    {
        ValidateElementName(name);
        if (!IsVoidElement(name))
        {
            throw new ArgumentException($"<{name}> is not a void element; write it with {nameof(Start)} and {nameof(End)}.", nameof(name));
        }

        WriteStartTag(name);
        return this;
    }

    /// <summary>
    /// Adds an attribute to the element just started. The value is encoded.
    /// </summary>
    /// <param name="name">A lowercase attribute name.</param>
    /// <param name="value">The attribute value, as plain text.</param>
    /// <returns>This writer.</returns>
    /// <exception cref="ArgumentException">The attribute or its value is refused.</exception>
    /// <exception cref="InvalidOperationException">No start tag is open.</exception>
    internal HtmlWriter Attribute(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateAttribute(name, value);
        _html.Append(' ').Append(name).Append("=\"");
        Encode(value, attribute: true);
        _html.Append('"');
        return this;
    }

    /// <summary>
    /// Adds a boolean attribute (such as <c>open</c> or <c>hidden</c>) to the element just started.
    /// </summary>
    /// <param name="name">A lowercase attribute name.</param>
    /// <returns>This writer.</returns>
    /// <exception cref="ArgumentException">The attribute is refused.</exception>
    /// <exception cref="InvalidOperationException">No start tag is open.</exception>
    internal HtmlWriter Attribute(string name)
    {
        ValidateAttribute(name, value: null);
        _html.Append(' ').Append(name);
        return this;
    }

    /// <summary>
    /// Writes text content, encoded.
    /// </summary>
    /// <param name="text">Plain text, which may come from the plan.</param>
    /// <returns>This writer.</returns>
    internal HtmlWriter Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        CloseStartTag();
        Encode(text, attribute: false);
        return this;
    }

    /// <summary>
    /// Closes the innermost open element.
    /// </summary>
    /// <returns>This writer.</returns>
    /// <exception cref="InvalidOperationException">No element is open.</exception>
    internal HtmlWriter End()
    {
        if (_openElements.Count == 0)
        {
            throw new InvalidOperationException("There is no open element to end.");
        }

        CloseStartTag();
        var name = _openElements[^1];
        _openElements.RemoveAt(_openElements.Count - 1);
        _html.Append("</").Append(name).Append('>');
        return this;
    }

    /// <summary>
    /// Writes markup unchanged. Only <c>HtmlGeneration.Assets</c> may call this, for the embedded stylesheet and (later)
    /// scripts and SVG, whose content is fixed at build time; an architecture test fails for any other caller.
    /// </summary>
    /// <param name="markup">Markup built into the binary, never plan data.</param>
    /// <returns>This writer.</returns>
    internal HtmlWriter TrustedRaw(string markup)
    {
        ArgumentNullException.ThrowIfNull(markup);
        CloseStartTag();
        _html.Append(markup);
        return this;
    }

    /// <summary>
    /// Returns the document. Every element must be closed, so a renderer bug cannot produce a truncated document.
    /// </summary>
    /// <returns>The HTML text.</returns>
    /// <exception cref="InvalidOperationException">Elements are still open.</exception>
    internal string Finish()
    {
        if (_openElements.Count > 0)
        {
            throw new InvalidOperationException($"Elements are still open: {string.Join(", ", _openElements)}.");
        }

        CloseStartTag();
        return _html.ToString();
    }

    /// <summary>
    /// Checks whether an element is void: it has no content and no end tag.
    /// </summary>
    /// <param name="name">A lowercase element name.</param>
    /// <returns><c>true</c> for a void element.</returns>
    private static bool IsVoidElement(string name)
        => name is "area" or "br" or "col" or "hr" or "img" or "input" or "meta" or "source" or "track" or "wbr";

    /// <summary>
    /// Refuses element names that are not plain lowercase names, and elements that would run or load something, or
    /// whose content is raw text that encoding cannot make safe.
    /// </summary>
    /// <param name="name">The element name.</param>
    /// <exception cref="ArgumentException">The name is invalid or refused.</exception>
    private static void ValidateElementName(string name)
    {
        if (!IsName(name))
        {
            throw new ArgumentException($"'{name}' is not a valid element name.", nameof(name));
        }

        if (name is "script" or "style" or "link" or "base" or "iframe" or "frame" or "frameset" or "object" or "embed" or "noscript")
        {
            throw new ArgumentException($"<{name}> is not allowed in the report.", nameof(name));
        }
    }

    /// <summary>
    /// Checks whether a string is a lowercase ASCII name: a letter, then letters, digits or hyphens. This covers every
    /// element and attribute the report needs (<c>data-*</c> and <c>aria-*</c> included) and nothing that could break
    /// out of a tag.
    /// </summary>
    /// <param name="name">The name to check.</param>
    /// <returns><c>true</c> when the name is valid.</returns>
    private static bool IsName(string name)
    {
        return !string.IsNullOrEmpty(name)
            && name[0] is >= 'a' and <= 'z'
            && name.All(static c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');
    }

    /// <summary>
    /// Refuses attributes that would run script, bypass the CSP or point outside the document, and attributes that come
    /// after the start tag was closed.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The attribute value, or <c>null</c> for a boolean attribute.</param>
    /// <exception cref="ArgumentException">The attribute or its value is refused.</exception>
    /// <exception cref="InvalidOperationException">No start tag is open.</exception>
    private void ValidateAttribute(string name, string? value)
    {
        if (!_startTagPending)
        {
            throw new InvalidOperationException($"Attribute '{name}' must directly follow {nameof(Start)} or {nameof(Void)}.");
        }

        if (!IsName(name))
        {
            throw new ArgumentException($"'{name}' is not a valid attribute name.", nameof(name));
        }

        if (name.StartsWith("on", StringComparison.Ordinal) || name is "style" or "src" or "srcset" or "srcdoc" or "action" or "formaction" or "poster" or "ping")
        {
            throw new ArgumentException($"Attribute '{name}' is not allowed in the report.", nameof(name));
        }

        if (name == "href" && value?.StartsWith('#') != true)
        {
            throw new ArgumentException("Only in-page links ('#…') are allowed in the report.", nameof(value));
        }
    }

    /// <summary>
    /// Writes the start of a start tag; attributes may follow until the next content.
    /// </summary>
    /// <param name="name">The validated element name.</param>
    private void WriteStartTag(string name)
    {
        CloseStartTag();
        _html.Append('<').Append(name);
        _startTagPending = true;
    }

    /// <summary>
    /// Ends a pending start tag with <c>&gt;</c>.
    /// </summary>
    private void CloseStartTag()
    {
        if (_startTagPending)
        {
            _html.Append('>');
            _startTagPending = false;
        }
    }

    /// <summary>
    /// Appends text with sensitive-value tokens resolved and the characters that HTML gives meaning encoded. Characters
    /// HTML does not allow at all (controls, lone surrogates, noncharacters) become U+FFFD, so the output always parses
    /// and validates; a value made of them cannot be shown faithfully in HTML anyway.
    /// </summary>
    /// <param name="value">The text to append.</param>
    /// <param name="attribute">Whether the text is a double-quoted attribute value, which also needs <c>"</c> encoded.</param>
    private void Encode(string value, bool attribute)
    {
        var text = SensitiveValueTokens.Resolve(value)!;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '&':
                    _html.Append("&amp;");
                    break;
                case '<':
                    _html.Append("&lt;");
                    break;
                case '>':
                    _html.Append("&gt;");
                    break;
                case '"' when attribute:
                    _html.Append("&quot;");
                    break;
                case '\t' or '\n' or '\r':
                    _html.Append(c);
                    break;
                case < ' ' or (>= '\u007F' and <= '\u009F') or (>= '\uFDD0' and <= '\uFDEF') or '\uFFFE' or '\uFFFF':
                    _html.Append('\uFFFD');
                    break;
                case >= '\uD800' and <= '\uDBFF' when i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]):
                    _html.Append(c).Append(text[++i]);
                    break;
                case >= '\uD800' and <= '\uDFFF':
                    _html.Append('\uFFFD');
                    break;
                default:
                    _html.Append(c);
                    break;
            }
        }
    }
}
