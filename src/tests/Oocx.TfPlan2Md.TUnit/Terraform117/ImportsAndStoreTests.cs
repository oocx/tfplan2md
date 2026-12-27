using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Terraform117.Terraform117TestSupport;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>
/// Verifies that imports inside modules and the <c>store</c> block of <c>terraform_data</c> render, both new in Terraform 1.17.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 5).
/// </summary>
public class ImportsAndStoreTests
{
    /// <summary>Verifies that an import inside a module is marked like one in the root module.</summary>
    [Test]
    public void ImportInModule_IsMarked()
    {
        var (markdown, html) = RenderFile("imports-and-store");

        markdown.Should().Contain("<summary>🔄 terraform_data <b><code>inside</code></b> — 📥 *Imported*")
            .And.Contain("| 📥 Import | `module.adopted.terraform_data.inside` | ID: `99999999-2222-3333-4444-555555555555` |");
        Card(html, "r-module-adopted-terraform_data-inside").Should().Contain("Imported");
    }

    /// <summary>Verifies that public values of <c>store</c> are shown and sensitive ones are not.</summary>
    /// <param name="extraArgs">More CLI arguments.</param>
    [Test]
    [Arguments("")]
    [Arguments("--show-unchanged-values")]
    public void Store_ShowsPublicValuesOnly(string extraArgs)
    {
        var (markdown, html) = RenderFile("imports-and-store", extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        foreach (var report in new[] { markdown, html })
        {
            report.Should().Contain("store").And.Contain("open-").And.Contain("(sensitive").And.NotContain("SENTINEL");
        }
    }
}
