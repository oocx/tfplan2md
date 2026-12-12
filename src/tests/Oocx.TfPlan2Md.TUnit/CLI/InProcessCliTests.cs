using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Ensures that <see cref="InProcessCli"/> cannot disturb tests that run in parallel and capture the console,
/// such as <see cref="ProgramMainTests"/>. Runs alone, because it captures the console of the whole process.
/// </summary>
[NotInParallel]
public class InProcessCliTests
{
    [Test]
    public void CreateReport_ValidPlan_WritesNothingToTheSharedConsole()
    {
        using var directory = new TemporaryDirectory();
        using var console = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(console);
        Console.SetError(console);
        string report;
        try
        {
            report = InProcessCli.CreateReport(directory, Path.GetFullPath(Path.Combine("TestData", "azapi-create-plan.json")));
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }

        report.Should().Contain("Resource Changes");
        console.ToString().Should().BeEmpty();
    }
}
