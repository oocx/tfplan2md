using TUnit.Core.Interfaces;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration.Browser;

/// <summary>
/// Limits how many browser tests drive Chromium at once and gives them a longer timeout than the assembly's ten
/// seconds: the first one launches the browser and renders the reports, and under the full suite's load a page can
/// take seconds to settle. Waiting for a free place does not count towards the timeout of a test.
/// Related feature: docs/features/171-html-output/architecture.md (§3.6).
/// </summary>
public sealed class BrowserLimit : IParallelLimit
{
    /// <summary>
    /// The group that keeps the browser tests apart from all other tests. Beside the tests that render every plan, the
    /// first browser tests waited for the processor while Chromium started, and reached the timeout on a slow CI runner.
    /// </summary>
    internal const string Group = "Browser";

    /// <summary>Timeout in milliseconds of a browser test.</summary>
    internal const int TestTimeout = 60_000;

    /// <summary>Gets the number of pages open at once: half the cores, at least two.</summary>
    public int Limit => Math.Max(2, Environment.ProcessorCount / 2);
}
