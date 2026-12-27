using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Reads the access tree of a report the way the style sheet does: a scope is marked for a selected identity if it or a
/// list item around it has the place of the identity.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 7).
/// </summary>
internal sealed partial class AccessTreePage
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AccessTreePage"/> class.
    /// </summary>
    /// <param name="html">The report.</param>
    internal AccessTreePage(string html)
    {
        var start = html.IndexOf("<section class=\"access-tree\"", StringComparison.Ordinal);
        IsShown = start >= 0;
        if (!IsShown)
        {
            return;
        }

        var section = html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
        Text = InsightPlans.Text(section);
        Identities = LabelRegex().Matches(section).Select(match => InsightPlans.Text(match.Groups[1].Value)).ToList();
        var open = new Stack<Scope?>();
        var around = new Stack<string>([string.Empty]);
        foreach (Match match in NodeRegex().Matches(section[..section.IndexOf("<details", StringComparison.Ordinal)]))
        {
            if (match.Value == "</li>")
            {
                open.Pop();
                around.Pop();
            }
            else if (match.Value.StartsWith("<li", StringComparison.Ordinal))
            {
                open.Push(null);
                around.Push(around.Peek() + " " + match.Groups[1].Value);
            }
            else
            {
                open.Pop();
                var scope = new Scope(match.Groups[3].Value, (around.Peek() + " " + match.Groups[2].Value).Split(' ', StringSplitOptions.RemoveEmptyEntries), open.Count == 0 ? null : open.Peek());
                open.Push(scope);
                Scopes.Add(scope);
            }
        }
    }

    /// <summary>Gets a value indicating whether the report has the tree.</summary>
    internal bool IsShown { get; }

    /// <summary>Gets the text of the section.</summary>
    internal string Text { get; } = string.Empty;

    /// <summary>Gets the names in the list, "Everyone" first.</summary>
    internal List<string> Identities { get; } = [];

    /// <summary>Gets the scopes in their order.</summary>
    internal List<Scope> Scopes { get; } = [];

    /// <summary>
    /// Finds a scope.
    /// </summary>
    /// <param name="name">The first line.</param>
    /// <returns>The only scope with this name.</returns>
    internal Scope Find(string name) => Scopes.Single(scope => scope.Name == name);

    /// <summary>
    /// Returns the names of the scopes that are marked for an identity.
    /// </summary>
    /// <param name="identity">The name in the list.</param>
    /// <returns>The names.</returns>
    internal List<string> Marked(string identity) => Scopes.Where(scope => scope.Places.Contains(Place(identity))).Select(scope => scope.Name).ToList();

    /// <summary>
    /// Returns the lines about inherited access that the reader sees after selecting an identity.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="identity">The name in the list.</param>
    /// <returns>The lines.</returns>
    internal List<string> Inherited(Scope scope, string identity)
        => LineRegex().Matches(scope.Markup).Where(match => match.Groups[1].Value == Place(identity)).Select(match => InsightPlans.Text(match.Groups[2].Value)).ToList();

    /// <summary>Returns the place of an identity.</summary>
    private string Place(string identity) => Identities.IndexOf(identity) is > 0 and var index ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : throw new ArgumentException(identity + " is not in the list: " + string.Join(", ", Identities), nameof(identity));

    [GeneratedRegex("<label[^>]*>(.*?)</label>", RegexOptions.Singleline, 1000)]
    private static partial Regex LabelRegex();

    [GeneratedRegex("<li(?: data-r=\"([^\"]*)\")?>|</li>|<div class=\"scope\"(?: data-r=\"([^\"]*)\")?>(.*?)</div>", RegexOptions.Singleline, 1000)]
    private static partial Regex NodeRegex();

    [GeneratedRegex("<p data-w=\"([0-9]+)\">(.*?)</p>", RegexOptions.Singleline, 1000)]
    private static partial Regex LineRegex();

    [GeneratedRegex("<p data-action=\"([^\"]*)\">(.*?)</p>", RegexOptions.Singleline, 1000)]
    private static partial Regex GrantRegex();

    /// <summary>
    /// A scope of the tree.
    /// </summary>
    /// <param name="markup">What it contains.</param>
    /// <param name="places">The places of the identities for which it is marked.</param>
    /// <param name="parent">The scope around it.</param>
    internal sealed class Scope(string markup, string[] places, Scope? parent)
    {
        /// <summary>Gets what it contains.</summary>
        internal string Markup { get; } = markup;

        /// <summary>Gets the places of the identities for which it is marked.</summary>
        internal string[] Places { get; } = places;

        /// <summary>Gets the scope around it.</summary>
        internal Scope? Parent { get; } = parent;

        /// <summary>Gets the name with its kind, without icons.</summary>
        internal string Name { get; } = NoIcons(InsightPlans.Text(markup[..markup.IndexOf("</p>", StringComparison.Ordinal)]).Split('\n')[0]);

        /// <summary>Gets the role assignments: the action, the identity and the role.</summary>
        internal List<string> Grants { get; } = GrantRegex().Matches(markup).Select(match => match.Groups[1].Value + ": " + NoIcons(InsightPlans.Text(match.Groups[2].Value).Replace('\n', ' '))).ToList();

        /// <summary>Removes the icons.</summary>
        private static string NoIcons(string text)
            => string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => word.Any(char.IsAscii)));
    }
}
