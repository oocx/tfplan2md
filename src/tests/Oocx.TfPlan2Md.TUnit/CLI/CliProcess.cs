using System.ComponentModel;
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
    /// <summary>
    /// Runs <c>dotnet tfplan2md.dll</c> from the test output folder. Tests that call this use <see cref="CliProcessLimit"/>.
    /// </summary>
    /// <param name="arguments">The command-line arguments.</param>
    /// <param name="standardInput">Text for standard input, or <c>null</c> for an empty input.</param>
    /// <param name="cancellationToken">The token of the test; its timeout also ends a process that hangs.</param>
    /// <returns>The exit code and the captured streams.</returns>
    internal static async Task<CliResult> RunAsync(IEnumerable<string> arguments, string? standardInput, CancellationToken cancellationToken)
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
        using var killOnTimeout = cancellationToken.Register(() => Kill(process));
        // Own threads: long synchronous tests can occupy the thread pool for longer than the timeout of the test.
        var output = OnOwnThread(process.StandardOutput.ReadToEnd);
        var error = OnOwnThread(process.StandardError.ReadToEnd);
        await process.StandardInput.WriteAsync(standardInput.AsMemory(), cancellationToken);
        process.StandardInput.Close();
        await process.WaitForExitAsync(cancellationToken);
        return new CliResult(process.ExitCode, await output, await error);
    }

    /// <summary>
    /// Runs a blocking read on a thread of its own.
    /// </summary>
    /// <param name="read">The read.</param>
    /// <returns>The text that was read.</returns>
    private static Task<string> OnOwnThread(Func<string> read)
        => Task.Factory.StartNew(read, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>
    /// Ends a process after a timeout. An exception here would hide the timeout, so a process that is already ending
    /// is ignored.
    /// </summary>
    /// <param name="process">The process to end.</param>
    private static void Kill(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // The process is ending or has ended, which is the goal.
        }
    }
}

/// <summary>
/// The result of one <see cref="CliProcess"/> run.
/// </summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="StandardOutput">The text written to standard output.</param>
/// <param name="StandardError">The text written to standard error.</param>
internal sealed record CliResult(int ExitCode, string StandardOutput, string StandardError);
