namespace Oocx.TfPlan2Md.CLI;

/// <summary>
/// The document format of one output. Separate from <see cref="RenderTargets.RenderTarget"/>, which only chooses the
/// markdown dialect.
/// Related feature: docs/features/171-html-output/specification.md (§2.3).
/// </summary>
internal enum OutputFormat
{
    /// <summary>The markdown report for PR comments.</summary>
    Markdown,

    /// <summary>The self-contained HTML report.</summary>
    Html,
}

/// <summary>
/// One document to write from the report model. A run has one job per requested output, so one model feeds several
/// outputs.
/// </summary>
/// <param name="Format">The document format.</param>
/// <param name="Path">The file to write, or <c>null</c> for standard output.</param>
internal sealed record OutputJob(OutputFormat Format, string? Path);

/// <summary>
/// Turns the output options into output jobs and rejects combinations that cannot work. It runs while parsing, so a
/// rejected combination fails before standard input is read.
/// Related feature: docs/features/171-html-output/specification.md (§2.3, R7 and Q1).
/// </summary>
internal static class OutputJobPlanner
{
    /// <summary>
    /// Builds the output jobs, markdown first.
    /// </summary>
    /// <param name="format">The value of <c>--format</c>, or <c>null</c> for markdown.</param>
    /// <param name="outputFile">The value of <c>-o</c>/<c>--output</c>, or <c>null</c>.</param>
    /// <param name="htmlOutputFile">The value of <c>--html-output</c>, or <c>null</c>.</param>
    /// <param name="inputFile">The input file, or <c>null</c> for standard input.</param>
    /// <param name="renderTargetGiven">Whether <c>--render-target</c> was given.</param>
    /// <param name="templateGiven">Whether <c>--template</c> was given.</param>
    /// <param name="showSensitive">Whether <c>--show-sensitive</c> was given.</param>
    /// <returns>The jobs to run, in order.</returns>
    /// <exception cref="CliParseException">The format is unknown or the combination of options is rejected.</exception>
    internal static IReadOnlyList<OutputJob> Plan(
        string? format,
        string? outputFile,
        string? htmlOutputFile,
        string? inputFile,
        bool renderTargetGiven,
        bool templateGiven,
        bool showSensitive)
    {
        IReadOnlyList<OutputJob> jobs;
        if (ParseFormat(format) == OutputFormat.Html)
        {
            if (htmlOutputFile is not null)
            {
                throw new CliParseException("--html-output cannot be combined with --format html: both name the HTML file. Use --output for the HTML file.");
            }

            RejectMarkdownOnlyOption(renderTargetGiven, "--render-target");
            RejectMarkdownOnlyOption(templateGiven, "--template");
            jobs = [new OutputJob(OutputFormat.Html, outputFile)];
        }
        else if (htmlOutputFile is null)
        {
            jobs = [new OutputJob(OutputFormat.Markdown, outputFile)];
        }
        else
        {
            jobs = [new OutputJob(OutputFormat.Markdown, outputFile), new OutputJob(OutputFormat.Html, htmlOutputFile)];
        }

        if (showSensitive && jobs.Any(job => job.Format == OutputFormat.Html))
        {
            throw new CliParseException("--show-sensitive cannot be combined with HTML output (--format html or --html-output): the HTML report never contains sensitive values. Remove --show-sensitive, or write markdown only.");
        }

        if (jobs is [{ Path: { } first }, { Path: { } second }] && IsSamePath(first, second))
        {
            throw new CliParseException($"The markdown and HTML outputs cannot be the same file: '{second}'.");
        }

        if (inputFile is { } input && jobs.FirstOrDefault(job => job.Path is { } path && IsSamePath(path, input)) is { } overwriting)
        {
            throw new CliParseException($"The output file '{overwriting.Path}' is the input file; choose another output path.");
        }

        return jobs;
    }

    /// <summary>
    /// Parses the value of <c>--format</c>.
    /// </summary>
    /// <param name="value">The value (case-insensitive), or <c>null</c> when the option was not given.</param>
    /// <returns>The format.</returns>
    /// <exception cref="CliParseException">The value is not recognized.</exception>
    private static OutputFormat ParseFormat(string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            null or "markdown" => OutputFormat.Markdown,
            "html" => OutputFormat.Html,
            _ => throw new CliParseException("--format must be 'markdown' or 'html'."),
        };

    /// <summary>
    /// Rejects a markdown-only option given explicitly with <c>--format html</c>, rather than silently ignoring it.
    /// </summary>
    /// <param name="given">Whether the option was given.</param>
    /// <param name="option">The option name.</param>
    /// <exception cref="CliParseException">The option was given.</exception>
    private static void RejectMarkdownOnlyOption(bool given, string option)
    {
        if (given)
        {
            throw new CliParseException($"{option} applies to markdown output only and cannot be combined with --format html. To write both, use --html-output.");
        }
    }

    /// <summary>
    /// Checks whether two paths name the same file, after making them absolute. Case is ignored on Windows and macOS,
    /// whose default file systems ignore it.
    /// </summary>
    /// <param name="first">The first path.</param>
    /// <param name="second">The second path.</param>
    /// <returns><c>true</c> when both paths name the same file.</returns>
    /// <exception cref="CliParseException">A path is not a valid file path.</exception>
    private static bool IsSamePath(string first, string second)
        => string.Equals(
            FullPath(first),
            FullPath(second),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>
    /// Makes a path from the command line absolute, turning an invalid path (empty, or with a NUL character) into a
    /// parse error instead of an unexpected exception.
    /// </summary>
    /// <param name="path">The path as given.</param>
    /// <returns>The absolute path.</returns>
    /// <exception cref="CliParseException">The path is not a valid file path.</exception>
    private static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new CliParseException($"'{path}' is not a valid file path.", ex);
        }
    }
}
