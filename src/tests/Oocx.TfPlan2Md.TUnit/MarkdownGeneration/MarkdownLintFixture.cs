using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Provides Docker-based markdownlint execution for integration tests.
/// Uses the official markdownlint-cli2 Docker image to ensure consistent validation
/// across all environments without requiring local tool installation.
/// </summary>
/// <remarks>
/// This fixture runs markdownlint-cli2 via Docker to validate markdown output.
/// Using Docker eliminates the need for Node.js or npm on the development machine
/// or CI runner, ensuring consistent linting behavior across all environments.
/// Every run uses the repository's <c>.markdownlint.json</c>, the same rule set that
/// applies to the committed artifacts and docs.
/// </remarks>
public class MarkdownLintFixture
{
    /// <summary>
    /// The Docker image used for markdownlint validation.
    /// </summary>
    private const string MarkdownLintImage = "davidanson/markdownlint-cli2:v0.20.0";

    /// <summary>
    /// The name of the repository's markdownlint rule configuration file.
    /// </summary>
    private const string ConfigFileName = ".markdownlint.json";

    /// <summary>
    /// The working directory of the markdownlint-cli2 image, where it looks for configuration.
    /// </summary>
    private const string ContainerWorkDir = "/workdir";

    /// <summary>
    /// Matches one violation line: <c>&lt;file&gt;:&lt;line&gt;[:&lt;column&gt;] [error |warning ]&lt;RULE&gt;/&lt;names&gt; &lt;message&gt;</c>.
    /// The file is <c>stdin</c> for input passed on standard input.
    /// </summary>
    private static readonly Regex ViolationPattern = new(
        @"^(?<file>[^\s:]+):(?<line>\d+)(?::\d+)?\s+(?:(?:error|warning)\s+)?(?<rule>MD\d+)/(?<names>\S+)\s+(?<message>.+)$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// Matches the <c>Linting: N file(s)</c> summary line.
    /// </summary>
    private static readonly Regex LintedFileCountPattern = new(
        @"^Linting:\s+(?<count>\d+)\s+file\(s\)",
        RegexOptions.CultureInvariant | RegexOptions.Multiline,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// Gets a value indicating whether Docker is available on the current system.
    /// </summary>
    public bool IsDockerAvailable { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the markdownlint image was successfully pulled.
    /// </summary>
    public bool ImageReady { get; private set; }

    /// <summary>
    /// Gets the full path of the repository's <c>.markdownlint.json</c>.
    /// </summary>
    private static string ConfigPath => s_configPath.Value;

    /// <summary>
    /// Lazily resolved path of the repository's markdownlint configuration.
    /// </summary>
    private static readonly Lazy<string> s_configPath = new(FindConfigPath);

    /// <summary>
    /// Initializes the fixture by checking Docker availability and pulling the image.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task InitializeAsync()
    {
        IsDockerAvailable = await CheckDockerAvailableAsync();
        if (!IsDockerAvailable)
        {
            return;
        }

        ImageReady = await PullImageAsync();
    }

    /// <summary>
    /// Cleans up resources (no-op for this fixture).
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// Runs markdownlint on the provided markdown content via Docker.
    /// </summary>
    /// <param name="markdown">The markdown content to validate.</param>
    /// <returns>The exit code, raw output, parsed violations and linted-file count.</returns>
    /// <remarks>
    /// The markdown is passed on stdin, which markdownlint-cli2 reads when the glob is <c>-</c>.
    /// The repository configuration is mounted read-only into the container's working directory.
    /// </remarks>
    public async Task<MarkdownLintResult> LintAsync(string markdown)
    {
        string[] arguments =
        [
            "run", "--rm", "-i",
            "-v", $"{ConfigPath}:{ContainerWorkDir}/{ConfigFileName}:ro",
            MarkdownLintImage,
            "-",
        ];

        var (exitCode, stdout, stderr) = await RunDockerAsync(arguments, markdown);
        var combined = stdout + "\n" + stderr;

        return new MarkdownLintResult(
            exitCode,
            stdout,
            stderr,
            ParseViolations(combined),
            ParseLintedFileCount(combined));
    }

    /// <summary>
    /// Lints several markdown documents in one container run.
    /// </summary>
    /// <param name="markdownByFileName">The documents, keyed by a plain file name ending in <c>.md</c>.</param>
    /// <returns>The exit code, raw output, violations grouped by file name and linted-file count.</returns>
    /// <remarks>
    /// The documents are written to a temporary directory that is mounted read-only into the
    /// container, together with the repository configuration. The directory gets mode 0755 and the
    /// files 0644 on non-Windows hosts: the container runs as its own user, which cannot read the
    /// default 0700 temporary directory when the host user differs. The directory is deleted
    /// afterwards, even when Docker fails.
    /// </remarks>
    public async Task<MarkdownLintBatchResult> LintFilesAsync(IReadOnlyDictionary<string, string> markdownByFileName)
    {
        ArgumentNullException.ThrowIfNull(markdownByFileName);

        var directory = Directory.CreateTempSubdirectory("tfplan2md-markdownlint-");
        try
        {
            SetReadableByAll(directory.FullName, isDirectory: true);

            foreach (var (fileName, markdown) in markdownByFileName)
            {
                if (!fileName.EndsWith(".md", StringComparison.Ordinal) || Path.GetFileName(fileName) != fileName)
                {
                    throw new ArgumentException($"'{fileName}' must be a plain file name ending in .md.", nameof(markdownByFileName));
                }

                await WriteReadableFileAsync(Path.Combine(directory.FullName, fileName), markdown);
            }

            await WriteReadableFileAsync(Path.Combine(directory.FullName, ConfigFileName), await File.ReadAllTextAsync(ConfigPath));

            string[] arguments =
            [
                "run", "--rm",
                "-v", $"{directory.FullName}:{ContainerWorkDir}:ro",
                MarkdownLintImage,
                "*.md",
            ];

            var (exitCode, stdout, stderr) = await RunDockerAsync(arguments, null);
            var combined = stdout + "\n" + stderr;

            var violationsByFile = ParseViolations(combined)
                .GroupBy(v => v.File, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<MarkdownLintViolation>)[.. group],
                    StringComparer.Ordinal);

            return new MarkdownLintBatchResult(exitCode, stdout, stderr, violationsByFile, ParseLintedFileCount(combined));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Parses markdownlint-cli2 output into individual violations.
    /// </summary>
    /// <param name="output">The raw output (stdout and stderr) from markdownlint-cli2.</param>
    /// <returns>The violations, in output order. Header and summary lines are ignored.</returns>
    internal static List<MarkdownLintViolation> ParseViolations(string output)
    {
        var violations = new List<MarkdownLintViolation>();

        foreach (var rawLine in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            // Example: broken.md:3 error MD012/no-multiple-blanks Multiple consecutive blank lines [Expected: 1; Actual: 2]
            var match = ViolationPattern.Match(rawLine.TrimEnd('\r'));
            if (!match.Success)
            {
                continue;
            }

            violations.Add(new MarkdownLintViolation(
                match.Groups["file"].Value,
                int.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture),
                match.Groups["rule"].Value,
                match.Groups["names"].Value,
                match.Groups["message"].Value));
        }

        return violations;
    }

    /// <summary>
    /// Reads the number of linted files from the <c>Linting: N file(s)</c> summary line.
    /// </summary>
    /// <param name="output">The raw output from markdownlint-cli2.</param>
    /// <returns>The linted-file count, or <see langword="null"/> when the line is missing.</returns>
    internal static int? ParseLintedFileCount(string output)
    {
        var match = LintedFileCountPattern.Match(output);
        return match.Success
            ? int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>
    /// Checks if Docker is available on the current system.
    /// </summary>
    /// <returns>True if Docker is available and responding.</returns>
    private static async Task<bool> CheckDockerAvailableAsync()
    {
        try
        {
            var (exitCode, _, _) = await RunDockerAsync(["version"], null);
            return exitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Pulls the markdownlint Docker image.
    /// </summary>
    /// <returns>True if the image was successfully pulled or already exists.</returns>
    private static async Task<bool> PullImageAsync()
    {
        var (exitCode, _, _) = await RunDockerAsync(["pull", MarkdownLintImage], null);
        return exitCode == 0;
    }

    /// <summary>
    /// Runs the docker CLI and captures both output streams.
    /// </summary>
    /// <param name="arguments">The docker arguments, passed without shell quoting.</param>
    /// <param name="standardInput">Text written to stdin, or <see langword="null"/> for none.</param>
    /// <returns>The exit code and the captured stdout and stderr.</returns>
    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunDockerAsync(
        IEnumerable<string> arguments,
        string? standardInput)
    {
        var psi = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = standardInput is not null,
            UseShellExecute = false
        };

        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        using var process = Process.Start(psi);
        if (process == null)
        {
            return (-1, string.Empty, "Failed to start docker process");
        }

        // Read both streams concurrently so a full stderr pipe cannot block the process.
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        if (standardInput is not null)
        {
            await process.StandardInput.WriteAsync(standardInput);
            process.StandardInput.Close();
        }

        await process.WaitForExitAsync();
        return (process.ExitCode, await stdoutTask, await stderrTask);
    }

    /// <summary>
    /// Writes a file and makes it readable by every user on non-Windows hosts.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="content">The file content.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    private static async Task WriteReadableFileAsync(string path, string content)
    {
        await File.WriteAllTextAsync(path, content);
        SetReadableByAll(path, isDirectory: false);
    }

    /// <summary>
    /// Sets mode 0755 on a directory or 0644 on a file, so the container user can read it.
    /// Does nothing on Windows, where Docker Desktop handles mount access.
    /// </summary>
    /// <param name="path">The directory or file path.</param>
    /// <param name="isDirectory">Whether <paramref name="path"/> is a directory.</param>
    private static void SetReadableByAll(string path, bool isDirectory)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        const UnixFileMode ReadableByAll = UnixFileMode.UserRead | UnixFileMode.UserWrite |
            UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        const UnixFileMode Traversable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

        File.SetUnixFileMode(path, isDirectory ? ReadableByAll | Traversable : ReadableByAll);
    }

    /// <summary>
    /// Finds the repository's <c>.markdownlint.json</c> by walking up from the test output directory.
    /// </summary>
    /// <returns>The full path of the configuration file.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no configuration file is found.</exception>
    private static string FindConfigPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ConfigFileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Could not find {ConfigFileName} in any parent directory of {AppContext.BaseDirectory}.");
    }
}

/// <summary>
/// Represents the result of a markdownlint validation run on a single input.
/// </summary>
/// <param name="ExitCode">The exit code from markdownlint (0 = success).</param>
/// <param name="StdOut">The standard output from the linting process.</param>
/// <param name="StdErr">The standard error from the linting process.</param>
/// <param name="Violations">Parsed list of markdown violations found.</param>
/// <param name="LintedFileCount">The number of files markdownlint reports it linted, or null if not reported.</param>
public record MarkdownLintResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    IReadOnlyList<MarkdownLintViolation> Violations,
    int? LintedFileCount)
{
    /// <summary>
    /// Gets a value indicating whether the markdown was actually linted and passed all rules.
    /// </summary>
    /// <remarks>
    /// A run that lints no input exits with code 0, so the linted-file count must be 1 for the
    /// result to count as valid.
    /// </remarks>
    public bool IsValid => ExitCode == 0 && Violations.Count == 0 && LintedFileCount == 1;

    /// <summary>
    /// Describes why the result is not valid: the violations, or the raw output when no
    /// violation could be parsed (nothing linted, or an unrecognized output format).
    /// </summary>
    /// <returns>A multi-line description for a test failure message.</returns>
    public string DescribeFailure()
    {
        if (Violations.Count > 0)
        {
            return $"{Violations.Count} violations:\n" +
                string.Join("\n", Violations.Select(v => $"  Line {v.Line}: {v.RuleId} - {v.Message}"));
        }

        return $"exit code {ExitCode}, linted {LintedFileCount?.ToString(CultureInfo.InvariantCulture) ?? "unknown"} file(s), " +
            $"no violation parsed. Raw output:\n{StdOut}\n{StdErr}";
    }
}

/// <summary>
/// Represents a single markdownlint violation.
/// </summary>
/// <param name="File">The linted file name, or <c>stdin</c> for input passed on standard input.</param>
/// <param name="Line">The line number where the violation occurred.</param>
/// <param name="RuleId">The rule ID (e.g., "MD012").</param>
/// <param name="RuleName">The rule name (e.g., "no-multiple-blanks").</param>
/// <param name="Message">The detailed violation message.</param>
public record MarkdownLintViolation(
    string File,
    int Line,
    string RuleId,
    string RuleName,
    string Message);

/// <summary>
/// Represents the result of one markdownlint run over several files.
/// </summary>
/// <param name="ExitCode">The exit code from markdownlint (0 = success).</param>
/// <param name="StdOut">The standard output from the linting process.</param>
/// <param name="StdErr">The standard error from the linting process.</param>
/// <param name="ViolationsByFile">The parsed violations, keyed by the linted file name. Files without violations are absent.</param>
/// <param name="LintedFileCount">The number of files markdownlint reports it linted, or null if not reported.</param>
public record MarkdownLintBatchResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    IReadOnlyDictionary<string, IReadOnlyList<MarkdownLintViolation>> ViolationsByFile,
    int? LintedFileCount);
