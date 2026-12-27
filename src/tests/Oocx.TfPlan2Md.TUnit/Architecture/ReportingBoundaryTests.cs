using Mono.Cecil;
using Mono.Cecil.Cil;
using NetArchTest.Rules;
using Oocx.TfPlan2Md.HtmlGeneration;
using TUnit.Assertions.Exceptions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.TUnit.Architecture;

/// <summary>
/// Architecture tests for the 2.0 split into a format-neutral <c>Reporting</c> model with independent markdown and
/// HTML renderers, and for the one escape hatch of <see cref="HtmlWriter"/>.
/// See docs/architecture-rules.md (rules 16–19).
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 Building blocks).
/// </summary>
public class ReportingBoundaryTests
{
    private const string ReportingNamespace = "Oocx.TfPlan2Md.Reporting";
    private const string HtmlGenerationNamespace = "Oocx.TfPlan2Md.HtmlGeneration";
    private const string AssetsNamespace = "Oocx.TfPlan2Md.HtmlGeneration.Assets";
    private const string MarkdownGenerationNamespace = "Oocx.TfPlan2Md.MarkdownGeneration";

    /// <summary>
    /// Verifies that Reporting depends on no renderer and no provider, so both formats can share it.
    /// </summary>
    [Test]
    public void Reporting_ShouldNotDependOn_RenderersOrProviders()
    {
        AssertNoDependency(
            ReportingNamespace,
            [MarkdownGenerationNamespace, HtmlGenerationNamespace, "Oocx.TfPlan2Md.Providers"],
            "Reporting must not depend on MarkdownGeneration, HtmlGeneration or Providers",
            "Reporting is the format-neutral review model both renderers read; a dependency on one renderer or on provider views would tie the model to one output.");
    }

    /// <summary>
    /// Verifies that HtmlGeneration reads only the Reporting model, never markdown code, the raw plan or a provider.
    /// </summary>
    [Test]
    public void HtmlGeneration_ShouldNotDependOn_MarkdownParsingOrProviders()
    {
        AssertNoDependency(
            HtmlGenerationNamespace,
            [MarkdownGenerationNamespace, "Oocx.TfPlan2Md.Parsing", "Oocx.TfPlan2Md.Providers", "Oocx.TfPlan2Md.Platforms"],
            "HtmlGeneration must not depend on MarkdownGeneration, Parsing, Providers or Platforms",
            "The HTML renderer is independent of the markdown one and renders the masked Reporting model, never the raw plan, so sensitive values cannot reach the HTML file. Providers plug in their views; formatted values arrive as display parts without markup.");
    }

    /// <summary>
    /// Verifies that the markdown renderer does not depend on the HTML renderer.
    /// </summary>
    [Test]
    public void MarkdownGeneration_ShouldNotDependOn_HtmlGeneration()
    {
        AssertNoDependency(
            MarkdownGenerationNamespace,
            [HtmlGenerationNamespace],
            "MarkdownGeneration must not depend on HtmlGeneration",
            "The two renderers are independent; shared logic belongs in Reporting.");
    }

    /// <summary>
    /// Verifies that only the embedded assets write unencoded markup.
    /// </summary>
    /// <remarks>
    /// NetArchTest sees dependencies between types, not calls of one method, so this reads the IL of the main
    /// assembly. Calls from lambdas and local functions are attributed to the type that declares them.
    /// </remarks>
    [Test]
    public void HtmlWriterTrustedRaw_IsCalledOnlyFrom_Assets()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(typeof(HtmlWriter).Assembly.Location);
        var callers = assembly.MainModule.GetTypes()
            .SelectMany(type => type.Methods)
            .Where(method => method.HasBody && method.Body.Instructions.Any(IsTrustedRawReference))
            .Select(method => (Method: method.FullName, Namespace: OutermostType(method.DeclaringType).Namespace))
            .ToList();

        if (callers.Count == 0)
        {
            throw new AssertionException("No caller of HtmlWriter.TrustedRaw found; the test no longer sees the embedded stylesheet.");
        }

        var violations = callers.Where(caller => caller.Namespace != AssetsNamespace).Select(caller => caller.Method).ToList();
        if (violations.Count > 0)
        {
            throw new AssertionException($"""

                Architecture Violation: HtmlWriter.TrustedRaw may only be called from {AssetsNamespace}

                Rationale: TrustedRaw writes markup unencoded. Only assets fixed at build time may use it; plan data
                must go through Text() and the attribute setters, which always encode.

                Violations found in:
                  - {string.Join("\n  - ", violations)}

                See docs/architecture-rules.md for guidance on architectural boundaries.
                """);
        }
    }

    /// <summary>
    /// Checks that no type in <paramref name="source"/> depends on any of <paramref name="forbidden"/>. Fails also when
    /// the source namespace has no types, so a renamed namespace cannot make the rule pass vacuously.
    /// </summary>
    /// <param name="source">The namespace under test (sub-namespaces included).</param>
    /// <param name="forbidden">The namespaces it must not use (sub-namespaces included).</param>
    /// <param name="rule">The rule, for the failure message.</param>
    /// <param name="rationale">Why the rule exists, for the failure message.</param>
    private static void AssertNoDependency(string source, string[] forbidden, string rule, string rationale)
    {
        var types = Types.InAssembly(typeof(HtmlWriter).Assembly).That().ResideInNamespace(source);
        if (!types.GetTypes().Any())
        {
            throw new AssertionException($"No types found in {source}; the rule '{rule}' would pass vacuously.");
        }

        var result = types.ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        if (!result.IsSuccessful)
        {
            throw new AssertionException($"""

                Architecture Violation: {rule}

                Rationale: {rationale}

                Violations found in:
                  - {string.Join("\n  - ", result.FailingTypes.Select(type => type.FullName))}

                See docs/architecture-rules.md for guidance on architectural boundaries.
                Related ADR: docs/adr-007-architecture-boundary-enforcement.md
                """);
        }
    }

    /// <summary>
    /// Checks whether an IL instruction calls or loads <see cref="HtmlWriter.TrustedRaw"/>.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <returns><c>true</c> when the instruction references the method.</returns>
    private static bool IsTrustedRawReference(Instruction instruction)
        => instruction.Operand is MethodReference { Name: nameof(HtmlWriter.TrustedRaw) } method
            && method.DeclaringType.FullName == typeof(HtmlWriter).FullName;

    /// <summary>
    /// Returns the outermost declaring type, because compiler-generated closures are nested types without a namespace.
    /// </summary>
    /// <param name="type">A type.</param>
    /// <returns>The top-level type that contains it.</returns>
    private static TypeDefinition OutermostType(TypeDefinition type)
        => type.DeclaringType is null ? type : OutermostType(type.DeclaringType);
}
