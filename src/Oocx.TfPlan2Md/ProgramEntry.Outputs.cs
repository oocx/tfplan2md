using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md;

/// <summary>
/// Renders and writes the requested outputs.
/// </summary>
internal static partial class ProgramEntry
{
    /// <summary>
    /// Renders every output job from the one report model, in order, and writes it to its file or to stdout. All files
    /// are written before the caller decides the exit code, so a code analysis threshold (exit code 10) still leaves
    /// every output in place.
    /// Related feature: docs/features/171-html-output/specification.md (§2.3) and architecture.md (§3.4, Composition).
    /// </summary>
    /// <param name="options">The parsed CLI options.</param>
    /// <param name="services">The composed services.</param>
    /// <param name="model">The built report model.</param>
    private static void WriteOutputs(CliOptions options, ApplicationServices services, ReportModel model)
    {
        foreach (var job in options.OutputJobs)
        {
            var content = job.Format == OutputFormat.Html
                ? services.HtmlRenderer!.Render(model, services.DiagnosticContext?.CreateSnapshot())
                : RenderMarkdown(options, services, model);

            if (job.Path is not null)
            {
                File.WriteAllText(job.Path, content);
            }
            else
            {
                Console.WriteLine(content);
            }
        }

        // Emit Azure DevOps pipeline variable for downstream steps, once per run and for any format (171 §2.4), but
        // only when every report goes to a file, so the line never ends up inside a report written to stdout.
        // Related feature: docs/features/109-azdo-has-changes-variable/analysis.md.
        if (options.RenderTarget == RenderTarget.AzureDevOps && options.OutputJobs.All(job => job.Path is not null))
        {
            var hasChangesValue = model.HasActionableChanges ? "true" : "false";
            Console.WriteLine($"##vso[task.setvariable variable=tfplan2md_haschanges]{hasChangesValue}");
        }
    }

    /// <summary>
    /// Renders the markdown report with the selected template, the debug section and the render target's post-processing.
    /// </summary>
    /// <param name="options">The parsed CLI options.</param>
    /// <param name="services">The composed services.</param>
    /// <param name="model">The built report model.</param>
    /// <returns>The markdown report.</returns>
    private static string RenderMarkdown(CliOptions options, ApplicationServices services, ReportModel model)
    {
        var markdown = options.TemplatePath is not null
            ? services.Renderer.Render(model, options.TemplatePath)
            : services.Renderer.Render(model);

        // Append debug section if diagnostic context exists
        if (services.DiagnosticContext is not null)
        {
            // Failed resolutions can name a masked principal or role ID; it shows as "(sensitive)"
            // (docs/issues/167-rendering-fixes/analysis.md, scope D).
            markdown += "\n\n" + SensitiveValueTokens.Resolve(DiagnosticMarkdownFormatter.Format(services.DiagnosticContext.CreateSnapshot(), model.NetworkNames.Usage));
        }

        return options.RenderTarget == RenderTarget.Bitbucket
            ? BitbucketMarkdownPostProcessor.Process(markdown)
            : markdown;
    }
}
