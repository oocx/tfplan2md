using System.IO;
using System.Text;
using System.Threading;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Tests for <see cref="ProgramEntry.RunOnWorkerThread(System.Func{int})"/>, which runs the CLI on a dedicated
/// thread with an explicit stack size so musl NativeAOT builds get exact stack bounds.
/// Related issue: https://github.com/oocx/tfplan2md/issues/715.
/// </summary>
[NotInParallel("CLI")]
public class ProgramEntryWorkerThreadTests
{
    /// <summary>
    /// The work runs on a thread other than the caller's, and its exit code is returned.
    /// </summary>
    [Test]
    public void RunOnWorkerThread_BodyReturnsExitCode_RunsOnOtherThreadAndReturnsExitCode()
    {
        var callerThreadId = Environment.CurrentManagedThreadId;
        var workerThreadId = callerThreadId;

        var exitCode = ProgramEntry.RunOnWorkerThread(() =>
        {
            workerThreadId = Environment.CurrentManagedThreadId;
            return 42;
        });

        exitCode.Should().Be(42);
        workerThreadId.Should().NotBe(callerThreadId);
    }

    /// <summary>
    /// An exception thrown by the work is reported on standard error and turns into exit code 1, instead of
    /// ending the process as an unhandled exception on a thread would.
    /// </summary>
    [Test]
    public void RunOnWorkerThread_BodyThrows_ReturnsOneAndWritesError()
    {
        var originalErr = Console.Error;
        var errWriter = new StringWriter(new StringBuilder());
        Console.SetError(errWriter);
        int exitCode;
        try
        {
            exitCode = ProgramEntry.RunOnWorkerThread(() => throw new InvalidOperationException("boom"));
        }
        finally
        {
            Console.SetError(originalErr);
        }

        exitCode.Should().Be(1);
        errWriter.ToString().Should().Contain("Unexpected error: boom");
    }
}
