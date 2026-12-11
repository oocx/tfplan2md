using System.Diagnostics.CodeAnalysis;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.CodeAnalysis;
using Oocx.TfPlan2Md.Diagnostics;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;


namespace Oocx.TfPlan2Md;

/// <summary>
/// Executes the tfplan2md CLI workflow using explicit entry point helpers.
/// Kept synchronous so NativeAOT can trim unused Task, ThreadPool, and async state-machine infrastructure.
/// The workflow runs on one dedicated <see cref="Thread"/>, which needs neither (see <see cref="RunOnWorkerThread(string[])"/>).
/// </summary>
[SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Entry point orchestrates CLI, parsing, markdown generation, and rendering — coupling is intentional.")]
internal static class ProgramEntry
{
    /// <summary>
    /// Size of the worker thread's stack. Generous, so deep but valid plans never hit the runtime's stack guards.
    /// </summary>
    private const int WorkerStackSize = 16 * 1024 * 1024;

    /// <summary>
    /// Runs <see cref="Run"/> on a dedicated thread with an explicit stack size and returns its exit code.
    /// </summary>
    /// <remarks>
    /// The Docker image is a static musl NativeAOT build. musl reports the main thread's stack as only the part
    /// mapped so far (about 128 KB), and the runtime's stack guards (for example in <c>JsonElement.DeepEquals</c>)
    /// then fail at shallow depth on most runs. A thread created with an explicit size has exact bounds.
    /// Exceptions are caught on the worker, because an unhandled exception on a thread ends the process.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/715.
    /// </remarks>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code for the process.</returns>
    internal static int RunOnWorkerThread(string[] args)
        => RunOnWorkerThread(() => Run(args));

    /// <summary>
    /// Runs <paramref name="body"/> on a dedicated thread with the worker stack size and returns its exit code,
    /// or 1 after writing the message of an exception it throws to standard error.
    /// </summary>
    /// <param name="body">The work to run; returns the exit code.</param>
    /// <returns>The exit code for the process.</returns>
    internal static int RunOnWorkerThread(Func<int> body)
    {
        var exitCode = 1;
        var worker = new Thread(
            () =>
            {
                try
                {
                    exitCode = body();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Unexpected error: {ex.Message}");
                    exitCode = 1;
                }
            },
            WorkerStackSize);
        worker.Start();
        worker.Join();
        return exitCode;
    }

    /// <summary>
    /// Executes the CLI entry point and returns the exit code.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code for the process.</returns>
    internal static int Run(string[] args)
    {
        var options = ParseArguments(args);
        if (options is null)
        {
            return 1;
        }

        return RunWithErrorHandling(options);
    }

    /// <summary>
    /// Parses command-line arguments with error handling.
    /// </summary>
    /// <param name="args">The command-line arguments to parse.</param>
    /// <returns>The parsed options or <c>null</c> when parsing fails.</returns>
    private static CliOptions? ParseArguments(string[] args)
    {
        try
        {
            return CliParser.Parse(args);
        }
        catch (CliParseException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            Console.Error.WriteLine("Use --help for usage information.");
            return null;
        }
    }

    /// <summary>
    /// Executes the CLI workflow while handling known exceptions.
    /// </summary>
    /// <param name="options">The parsed CLI options.</param>
    /// <returns>The exit code produced by the workflow.</returns>
    private static int RunWithErrorHandling(CliOptions options)
    {
        try
        {
            return RunWorkflow(options);
        }
        catch (TerraformPlanParseException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (MarkdownRenderException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (DriftIgnoreFileException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Writes the identifiers resolution considered but could not name to <paramref name="path"/>, when set.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision U3).
    /// </summary>
    /// <param name="path">The output file path, or <c>null</c> when the option is not set.</param>
    /// <param name="services">The composed services.</param>
    /// <param name="model">The built report model.</param>
    /// <returns><see langword="false"/> when the file could not be written.</returns>
    private static bool WriteUnresolvedGuids(string? path, ApplicationServices services, MarkdownGeneration.ReportModel model)
    {
        if (path is null)
        {
            return true;
        }

        var report = services.Identity is { } identity
            ? new MarkdownGeneration.Identity.UnresolvedGuidCollector(identity.Resolver).Collect(model)
            : new MarkdownGeneration.Identity.UnresolvedGuidReport([]);
        try
        {
            File.WriteAllText(path, report.Serialize());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            Console.Error.WriteLine($"Error: Cannot write unresolved GUIDs file '{path}': {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Runs the main report generation workflow.
    /// </summary>
    /// <param name="options">The parsed CLI options.</param>
    /// <returns>The exit code for the workflow.</returns>
    private static int RunWorkflow(CliOptions options)
    {
        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        if (options.ShowVersion)
        {
            PrintVersion();
            return 0;
        }

        // Compose application services using Pure DI
        var compositionRoot = new CompositionRoot(options);
        var services = compositionRoot.ComposeServices();

        // Read input
        var json = ReadInput(options);
        if (json is null)
        {
            return 1;
        }

        // Parse the Terraform plan
        var plan = services.Parser.Parse(json);

        // Build the report model
        var model = services.ModelBuilder.Build(plan);

        // Write the unresolved GUIDs file (feature 147); the report itself is unchanged by this option.
        if (!WriteUnresolvedGuids(options.UnresolvedGuidsFile, services, model))
        {
            return 1;
        }

        // Render to Markdown
        string markdown;
        if (options.TemplatePath is not null)
        {
            markdown = services.Renderer.Render(model, options.TemplatePath);
        }
        else
        {
            markdown = services.Renderer.Render(model);
        }

        // Append debug section if diagnostic context exists
        if (services.DiagnosticContext is not null)
        {
            // Failed resolutions can name a masked principal or role ID; it shows as "(sensitive)"
            // (docs/issues/167-rendering-fixes/analysis.md, scope D).
            markdown += "\n\n" + SensitiveValueTokens.Resolve(DiagnosticMarkdownFormatter.Format(services.DiagnosticContext.CreateSnapshot()));
        }

        if (options.RenderTarget == RenderTarget.Bitbucket)
        {
            markdown = BitbucketMarkdownPostProcessor.Process(markdown);
        }

        // Write output
        if (options.OutputFile is not null)
        {
            File.WriteAllText(options.OutputFile, markdown);
        }
        else
        {
            Console.WriteLine(markdown);
        }

        // Emit Azure DevOps pipeline variable for downstream steps (only when writing to file).
        // Related feature: docs/features/109-azdo-has-changes-variable/analysis.md.
        if (options.OutputFile is not null && options.RenderTarget == RenderTarget.AzureDevOps)
        {
            var hasChangesValue = model.Summary.Total - model.FilteredResourceCount > 0 ? "true" : "false";
            Console.WriteLine($"##vso[task.setvariable variable=tfplan2md_haschanges]{hasChangesValue}");
        }

        // Handle code analysis failure threshold
        if (services.CodeAnalysisInput?.FailOnLevel is not null
            && HandleCodeAnalysisFailure(services.CodeAnalysisInput))
        {
            return 10;
        }

        return 0;
    }

    /// <summary>
    /// Reads the Terraform plan input from a file or standard input.
    /// </summary>
    /// <param name="options">The parsed CLI options.</param>
    /// <returns>The input content, or <c>null</c> when the input cannot be read.</returns>
    private static string? ReadInput(CliOptions options)
    {
        if (options.InputFile is null)
        {
            using var reader = new StreamReader(Console.OpenStandardInput());
            return reader.ReadToEnd();
        }

        if (!File.Exists(options.InputFile))
        {
            Console.Error.WriteLine($"Error: Input file not found: {options.InputFile}");
            return null;
        }

        return File.ReadAllText(options.InputFile);
    }

    /// <summary>
    /// Writes the CLI help text to stdout.
    /// </summary>
    private static void PrintHelp()
    {
        Console.WriteLine(HelpTextProvider.GetHelpText());
    }

    /// <summary>
    /// Writes the CLI version text to stdout.
    /// </summary>
    private static void PrintVersion()
    {
        Console.WriteLine($"tfplan2md {BuildInfo.InformationalVersion}");
    }

    /// <summary>
    /// Evaluates code analysis results and writes failure output when thresholds are exceeded.
    /// </summary>
    /// <param name="codeAnalysisInput">The code analysis input model.</param>
    /// <returns>True when a failure should terminate execution; otherwise false.</returns>
    private static bool HandleCodeAnalysisFailure(CodeAnalysisInput codeAnalysisInput)
    {
        if (codeAnalysisInput.Warnings.Count > 0)
        {
            Console.Error.WriteLine("Static code analysis input warnings detected:");
            foreach (var warning in codeAnalysisInput.Warnings)
            {
                Console.Error.WriteLine($"- {warning.FilePath}: {warning.Message}");
            }

            Console.Error.Flush();
            return true;
        }

        var failureCount = CodeAnalysisFailureEvaluator.CountFindingsAtOrAbove(
            codeAnalysisInput.Model,
            codeAnalysisInput.FailOnLevel!.Value);
        if (failureCount <= 0)
        {
            return false;
        }

        var severityLabel = CodeAnalysisFailureEvaluator.FormatSeverityLabel(codeAnalysisInput.FailOnLevel.Value);
        Console.Error.WriteLine(
            $"Static code analysis found {failureCount} {severityLabel} or higher findings");
        Console.Error.Flush();
        return true;
    }
}
