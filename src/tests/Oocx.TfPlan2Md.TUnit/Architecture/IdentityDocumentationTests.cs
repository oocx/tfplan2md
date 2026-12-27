using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.TUnit.Architecture;

/// <summary>
/// Guards the documentation of identity resolution: options, mapping sections and the lookup script are described, and
/// no statement about the abandoned opt-in option or the inline formats used before the feature remains.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Documentation).
/// </summary>
[Category("Unit")]
public class IdentityDocumentationTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(7.5);

    /// <summary>The specification's pattern for a name followed by its identifier in parentheses or brackets.</summary>
    private static readonly Regex OldInlineFormat = new(
        @"\(`?([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[a-z]+-guid|abc-123[^)]*|descriptor|vssgp\.[^)]*)`?\)?|\[`?([0-9a-f]{8}-[0-9a-f]{4}-|guid\])",
        RegexOptions.IgnoreCase,
        RegexTimeout);

    /// <summary>
    /// Content of the lines that may still show a name with its identifier: the same-name
    /// exception, the description of <c>--no-resolve-guids</c>, and the <c>azdoGroups</c> mapping keys.
    /// </summary>
    private static readonly string[] AllowedInlineFormats =
    [
        "John Smith",
        "--no-resolve-guids",
        "- `azdoGroups`:",
    ];

    [Test]
    [Arguments("README.md")]
    [Arguments("docs/features.md")]
    public async Task ReadmeAndFeatures_DescribeOptionsSectionsAndScript(string document)
    {
        var content = await ReadAsync(document);

        foreach (var expected in new[]
                 {
                     "| `--no-resolve-guids` |",
                     "| `--unresolved-guids <file>` |",
                     "\"directoryRoles\"",
                     "\"applications\"",
                     "\"namedLocations\"",
                     "roleManagement/directory/roleDefinitions",
                     "az ad app list",
                     "identity/conditionalAccess/namedLocations",
                     "scripts/lookup-unresolved-guids.py",
                     "Identifiers",
                     "| `--network-mapping <file>` |",
                     "| `--no-network-names` |",
                     "scripts/create-network-mapping.cs",
                 })
        {
            content.Should().Contain(expected, because: $"{document} describes identity resolution");
        }
    }

    [Test]
    public async Task Features_IdentityResolutionSection_CoversRules()
    {
        var content = await ReadAsync("docs/features.md");
        var start = content.IndexOf("\n## Identity Resolution\n", StringComparison.Ordinal);
        start.Should().BeGreaterThan(-1);
        var end = content.IndexOf("\n## ", start + 5, StringComparison.Ordinal);
        var section = content[start..end];

        foreach (var heading in new[]
                 {
                     "### Sources and precedence",
                     "### Path hints",
                     "### Identifier legend",
                     "### Summary lines of Microsoft Graph resources",
                     "### Values known after apply",
                     "### Drift",
                     "### Turning resolution off",
                     "### Finding unresolved GUIDs",
                 })
        {
            section.Should().Contain(heading);
        }
    }

    [Test]
    public async Task Features_CompactCollections_NoAnnotationsBesideRawValues()
        => (await ReadAsync("docs/features.md")).Should().NotContain("annotations beside raw values");

    [Test]
    [Arguments("README.md")]
    [Arguments("docs/features.md")]
    public async Task ReadmeAndFeatures_OldInlineFormats_OnlyAllowedHits(string document)
    {
        var unexpected = (await ReadAsync(document))
            .Split('\n')
            .Where(line => OldInlineFormat.IsMatch(line))
            .Where(line => !AllowedInlineFormats.Any(allowed => line.Contains(allowed, StringComparison.Ordinal)));

        unexpected.Should().BeEmpty(because: "resolved identities are shown by name, with the identifier in the legend");
    }

    /// <summary>
    /// The abandoned opt-in option may be named only in work-item history, like the specification's <c>git grep</c>.
    /// The pattern is assembled so that this file does not match itself.
    /// </summary>
    [Test]
    public void Repository_AbandonedOption_NotMentionedOutsideWorkItems()
    {
        var pattern = new Regex("resolve[-_ ]?" + "all[-_ ]?guids", RegexOptions.IgnoreCase, RegexTimeout);
        var root = RepositoryRoot();
        string[] directories = ["docs", "src", "scripts", "examples", "artifacts", ".agents", "website/src"];
        string[] excluded = ["docs/features/", "docs/issues/", "docs/workflow/"];

        var hits = directories
            .Select(directory => Path.Combine(root, directory))
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(root, "*.md"))
            .Select(path => (Path: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(file => !excluded.Any(prefix => file.Relative.StartsWith(prefix, StringComparison.Ordinal)))
            .Where(file => !Regex.IsMatch(file.Relative, "(^|/)(bin|obj|node_modules|dist|TestResults)/", RegexOptions.None, RegexTimeout))
            .Where(file => Path.GetExtension(file.Path) is ".md" or ".cs" or ".json" or ".sh" or ".py" or ".html" or ".njk")
            .Where(file => pattern.IsMatch(File.ReadAllText(file.Path)))
            .Select(file => file.Relative);

        hits.Should().BeEmpty();
    }

    private static Task<string> ReadAsync(string relativePath) => File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), relativePath));

    private static string RepositoryRoot() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
}
