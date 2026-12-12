using TUnit.Core.Interfaces;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Limits how many tests that use <see cref="CliProcess"/> run at once. Without it, hundreds of them start processes
/// in parallel, and these and other tests exceed their timeout on a build server with few cores.
/// Waiting for a free place does not count towards the timeout of a test.
/// Related documentation: docs/testing-strategy.md (Complete Command and Reference Tests).
/// </summary>
public sealed class CliProcessLimit : IParallelLimit
{
    /// <summary>
    /// Timeout in milliseconds of a test that uses <see cref="CliProcess"/>. The short timeout of the assembly is not
    /// enough: the output of a process is read on thread pool threads, which long synchronous tests can occupy for
    /// more than ten seconds.
    /// </summary>
    internal const int TestTimeout = 60_000;

    /// <summary>Gets the number of tests: one for each core.</summary>
    public int Limit => Environment.ProcessorCount;
}
