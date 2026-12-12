using System.Diagnostics;
using System.Text;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Runs the complete command in its own process, including its <c>runtimeconfig.json</c>, so messages equal the ones
/// the published binary prints. In-process tests see the long framework texts instead of the resource keys.
/// Related feature: docs/features/170-reduce-binary-size/design.md (Test Plan).
/// </summary>
internal static class CliProcess
{
    /// <summary>Upper bound for one run, so that a hanging process fails its test.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Runs <c>dotnet tfplan2md.dll</c> from the test output folder.
    /// </summary>
    /// <param name="arguments">The command-line arguments.</param>
    /// <param name="standardInput">Text for standard input, or <c>null</c> for an empty input.</param>
    /// <returns>The exit code and the captured streams.</returns>
    internal static async Task<CliResult> RunAsync(IEnumerable<string> arguments, string? standardInput = null)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "tfplan2md.dll"));
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        using var timeout = new CancellationTokenSource(Timeout);
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.StandardInput.WriteAsync(standardInput ?? string.Empty);
        process.StandardInput.Close();
        await process.WaitForExitAsync(timeout.Token);
        return new CliResult(process.ExitCode, await output, await error);
    }
}

/// <summary>
/// The result of one <see cref="CliProcess"/> run.
/// </summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="StandardOutput">The text written to standard output.</param>
/// <param name="StandardError">The text written to standard error.</param>
internal sealed record CliResult(int ExitCode, string StandardOutput, string StandardError);
