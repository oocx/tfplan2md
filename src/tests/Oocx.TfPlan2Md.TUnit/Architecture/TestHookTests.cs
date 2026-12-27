using System.Reflection;
using AwesomeAssertions;
using TUnit.Core;
using TUnit.Core.Enums;

namespace Oocx.TfPlan2Md.Tests.Architecture;

/// <summary>
/// Guards the test suite against hooks that TUnit runs while tests are still running.
/// </summary>
public class TestHookTests
{
    /// <summary>
    /// TUnit registers the "after session" and "after assembly" hooks on the timeout token of every test, so one test
    /// that reaches its timeout (even a synchronous one that still passes) runs them in the middle of the session.
    /// Such a hook once closed the shared Chromium under up to 38 browser tests.
    /// </summary>
    [Test]
    public void SessionAndAssemblyCleanup_DoesNotUseAfterHooks()
    {
        var hooks = typeof(TestHookTests).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods())
            .Where(method => method.GetCustomAttributes<HookAttribute>()
                .Any(hook => hook is AfterAttribute or AfterEveryAttribute && hook.HookType is HookType.TestSession or HookType.Assembly))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}");

        hooks.Should().BeEmpty(because: "TUnit runs these hooks as soon as any test reaches its timeout");
    }
}
