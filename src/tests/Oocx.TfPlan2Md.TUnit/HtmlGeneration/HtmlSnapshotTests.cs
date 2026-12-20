using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Snapshot tests for the static HTML report: every section and view of alpha.1 appears in at least one snapshot.
/// The snapshots put each block element on its own line and replace the stylesheet and its CSP hash with
/// placeholders: the stylesheet has its own tests, and a CSS edit should not change every snapshot.
/// Related feature: docs/features/171-html-output/specification.md (§2.4); architecture.md (§3.7 step 2).
/// </summary>
public partial class HtmlSnapshotTests
{
    /// <summary>
    /// Covers the frame, verdict, summary, code analysis, navigator, generic resource view with tree rows, large
    /// values, tags, child resources and findings, the specialised-view notice, refactoring and plan context.
    /// </summary>
    [Test]
    public void ComprehensiveDemo_MatchesSnapshot()
    {
        var sarif = Path.Combine(DemoPaths.RepositoryRoot, "examples", "static-analysis", "*.sarif");

        var html = Render(DemoPaths.DemoPlanPath, DemoPaths.DemoPrincipalsPath, "--code-analysis-results", sarif);

        html.Should().Contain("<section class=\"findings\"", because: "the snapshot covers code analysis findings")
            .And.Contain("Specialised view not yet available", because: "provider resources fall back to generic rows with a notice");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/comprehensive-demo.html", html);
    }

    /// <summary>Covers the outputs section: create, update, delete, sensitive, computed and large outputs.</summary>
    [Test]
    public void Outputs_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/outputs.html",
            Render(Path.Combine("TestData", "outputs-diverse-actions-plan.json"), mappingPath: null));

    /// <summary>Covers the drift section.</summary>
    [Test]
    public void Drift_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/drift.html",
            Render(Path.Combine("TestData", "drift-noise-reduction-plan.json"), mappingPath: null));

    /// <summary>
    /// Covers Terraform 1.15 action invocations: lifecycle actions on a resource, deferred ones, and config values.
    /// </summary>
    [Test]
    public void ActionInvocations_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/action-invocations.html",
            Render(Path.Combine("TestData", "tf114", "actions-mixed-deferred-and-immediate-plan.json"), mappingPath: null));

    /// <summary>Covers lifecycle actions whose resource does not change.</summary>
    [Test]
    public void OtherActions_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/other-actions.html",
            Render(Path.Combine("TestData", "tf114", "actions-orphan-lifecycle-plan.json"), mappingPath: null));

    /// <summary>Covers invoke actions, which run outside any resource change.</summary>
    [Test]
    public void InvokeActions_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/invoke-actions.html",
            Render(Path.Combine("TestData", "tf114", "actions-invoke-only-plan.json"), mappingPath: null));

    /// <summary>Covers the status of an action invocation with its diagnostics.</summary>
    [Test]
    public void ActionStatus_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/action-status.html",
            Render(Path.Combine("TestData", "tf114", "actions-with-diagnostics-plan.json"), mappingPath: null));

    /// <summary>Covers masked values in attributes, collections, nested blocks, large values, drift and outputs.</summary>
    [Test]
    public void SensitiveValues_MatchesSnapshot()
        => SnapshotTestAssertions.AssertMatchesSnapshot(
            "html/sensitive-values.html",
            Render(Path.Combine("TestData", "html-sensitive-sentinel-plan.json"), mappingPath: null));

    /// <summary>Covers the debug section: mapping counts, failed resolutions and template sources.</summary>
    [Test]
    public void Debug_LoadedMapping_MatchesSnapshot()
    {
        var diagnostics = new DiagnosticContext();
        diagnostics.RecordPrincipalMappingFileProvided("principals.json");
        diagnostics.RecordPrincipalMappingPathStatus(fileExists: true, directoryExists: true);
        diagnostics.RecordPrincipalMappingLoadedSuccessfully();
        diagnostics.RecordPrincipalTypeCount("users", 2);
        diagnostics.RecordPrincipalEntityCounts(1, 0, 0, 3, 0, 0, 0, 0);
        diagnostics.RecordFailedResolution(new FailedResolution(FailedResolutionType.Principal, "00000000-0000-0000-0000-00000000000f", "azurerm_role_assignment.x", "Not in mapping file"));
        diagnostics.RecordTemplateResolution(new TemplateResolution("azurerm_role_assignment", "built-in"));

        SnapshotTestAssertions.AssertMatchesSnapshot("html/debug-loaded.html", RenderWithDiagnostics(diagnostics));
    }

    /// <summary>Covers the debug section when the mapping file fails to load.</summary>
    [Test]
    public void Debug_MappingNotFound_MatchesSnapshot()
    {
        var diagnostics = new DiagnosticContext();
        diagnostics.RecordPrincipalMappingFileProvided("missing.json");
        diagnostics.RecordPrincipalMappingPathStatus(fileExists: false, directoryExists: true);
        diagnostics.RecordPrincipalMappingLoadFailure(PrincipalLoadError.FileNotFound, "File not found", "<missing.json>");

        var html = RenderWithDiagnostics(diagnostics);

        html.Should().Contain("&lt;missing.json&gt;");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/debug-not-found.html", html);
    }

    /// <summary>
    /// Renders the minimal plan with diagnostics and returns only the normalised debug section.
    /// </summary>
    private static string RenderWithDiagnostics(DiagnosticContext diagnostics)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "minimal-plan.json")));
        var (model, renderer) = HtmlTestSupport.Compose(plan, mappingPath: null, "--hide-metadata");
        var html = Normalize(renderer.Render(model, diagnostics.CreateSnapshot()));
        var start = html.IndexOf("<section class=\"debug\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(-1);
        return html[start..html.IndexOf("</main>", start, StringComparison.Ordinal)] + "\n";
    }

    /// <summary>
    /// Renders a plan without metadata and normalises it for a readable, stable snapshot.
    /// </summary>
    private static string Render(string planPath, string? mappingPath, params string[] args)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(planPath));
        var (_, html) = HtmlTestSupport.Render(plan, mappingPath, ["--hide-metadata", .. args]);
        return Normalize(html);
    }

    /// <summary>
    /// Replaces the stylesheet and its hash with placeholders and starts each block element on a new line.
    /// </summary>
    private static string Normalize(string html)
    {
        var withoutStyles = ScriptRegex().Replace(StyleRegex().Replace(html, "<style>/* stylesheet */</style>"), "<script>/* script */</script>");
        var withoutHash = HashRegex().Replace(withoutStyles, "'sha256-…'");
        return BlockStartRegex().Replace(withoutHash, "\n$0") + "\n";
    }

    [GeneratedRegex("<style>.*?</style>", RegexOptions.Singleline, 1000)]
    private static partial Regex StyleRegex();

    [GeneratedRegex("<script>.*?</script>", RegexOptions.Singleline, 1000)]
    private static partial Regex ScriptRegex();

    [GeneratedRegex("'sha256-[A-Za-z0-9+/=]+'", RegexOptions.None, 1000)]
    private static partial Regex HashRegex();

    [GeneratedRegex("<(?:head|body|header|nav|main|section|article|details|summary|div|p|h[1-6]|table|caption|thead|tbody|tr|ul|ol|li|pre|meta|title|style|search|form|fieldset|label|dialog|script)\\b", RegexOptions.None, 1000)]
    private static partial Regex BlockStartRegex();
}
