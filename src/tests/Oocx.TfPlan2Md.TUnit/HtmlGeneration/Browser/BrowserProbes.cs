using System.Text.Json;
using Microsoft.Playwright;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Reads what a page renders where Playwright's text APIs cannot: CSS generated content such as the live count.
/// </summary>
internal static class BrowserProbes
{
    /// <summary>
    /// Reads the toolbar's live count, a CSS counter in generated content, from Chromium's accessibility tree.
    /// </summary>
    /// <param name="page">The report page.</param>
    /// <returns>The number shown.</returns>
    internal static async Task<int> ShownCountAsync(IPage page)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);
        try
        {
            var document = await cdp.SendAsync("DOM.getDocument");
            var root = document!.Value.GetProperty("root").GetProperty("nodeId").GetInt32();
            var slot = await cdp.SendAsync("DOM.querySelector", new Dictionary<string, object> { ["nodeId"] = root, ["selector"] = "[data-slot=shown]" });
            var tree = await cdp.SendAsync(
                "Accessibility.getPartialAXTree",
                new Dictionary<string, object> { ["nodeId"] = slot!.Value.GetProperty("nodeId").GetInt32(), ["fetchRelatives"] = true });
            foreach (var node in tree!.Value.GetProperty("nodes").EnumerateArray())
            {
                if (node.TryGetProperty("name", out var name) && name.TryGetProperty("value", out var value)
                    && value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var count))
                {
                    return count;
                }
            }

            throw new InvalidOperationException("The live count has no number: " + tree.Value);
        }
        finally
        {
            await cdp.DetachAsync();
        }
    }

    /// <summary>
    /// Counts the elements of a selector that are rendered (not hidden by <c>display: none</c> on them or an ancestor).
    /// </summary>
    /// <param name="page">The report page.</param>
    /// <param name="selector">A CSS selector.</param>
    /// <returns>The number of rendered matches.</returns>
    internal static Task<int> VisibleCountAsync(IPage page, string selector)
        => page.EvaluateAsync<int>(
            "selector => Array.from(document.querySelectorAll(selector)).filter(element => element.checkVisibility()).length",
            selector);

    /// <summary>
    /// Reads a computed style property.
    /// </summary>
    /// <param name="page">The report page.</param>
    /// <param name="selector">A CSS selector; the first match is read.</param>
    /// <param name="property">The CSS property.</param>
    /// <returns>The computed value.</returns>
    internal static Task<string> ComputedStyleAsync(IPage page, string selector, string property)
        => page.EvaluateAsync<string>(
            "([selector, property]) => getComputedStyle(document.querySelector(selector)).getPropertyValue(property)",
            new[] { selector, property });

    /// <summary>
    /// Measures the WCAG contrast ratio of an element's text (or a pseudo-element's) against the background it is
    /// drawn on: the background colours of the pseudo-element, the element and its ancestors, composited in a canvas.
    /// </summary>
    /// <param name="page">The report page.</param>
    /// <param name="selector">A CSS selector; the first match is measured.</param>
    /// <param name="pseudo">A pseudo-element such as <c>::before</c>, or <c>null</c>.</param>
    /// <returns>The contrast ratio, from 1 to 21.</returns>
    internal static Task<double> ContrastAsync(IPage page, string selector, string? pseudo = null)
        => page.EvaluateAsync<double>(
            """
            ([selector, pseudo]) => {
              const element = document.querySelector(selector);
              const canvas = document.createElement("canvas");
              canvas.width = 1;
              canvas.height = 1;
              const context = canvas.getContext("2d", { willReadFrequently: true });
              const paint = color => { context.fillStyle = color; context.fillRect(0, 0, 1, 1); };
              const read = () => Array.from(context.getImageData(0, 0, 1, 1).data.slice(0, 3));
              const layers = [];
              for (let node = element; node; node = node.parentElement) {
                layers.unshift(getComputedStyle(node).backgroundColor);
              }
              if (pseudo) {
                layers.push(getComputedStyle(element, pseudo).backgroundColor);
              }
              paint("white");
              layers.forEach(paint);
              const background = read();
              paint(getComputedStyle(element, pseudo || null).color);
              const text = read();
              const luminance = rgb => {
                const [r, g, b] = rgb.map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4));
                return 0.2126 * r + 0.7152 * g + 0.0722 * b;
              };
              const [light, dark] = [luminance(background), luminance(text)].sort((a, b) => b - a);
              return (light + 0.05) / (dark + 0.05);
            }
            """,
            new[] { selector, pseudo });
}
