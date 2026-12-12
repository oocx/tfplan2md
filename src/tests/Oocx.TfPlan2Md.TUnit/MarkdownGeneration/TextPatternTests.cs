using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Compares <see cref="TextPattern"/> with the .NET regular expression engine, its reference.
/// Related feature: docs/features/170-reduce-binary-size/design.md (String patterns).
/// </summary>
public partial class TextPatternTests
{
    /// <summary>Characters used for random edits: letters with special case rules, digits, separators.</summary>
    private const string EditCharacters = "aAkKsSiI\u212A\u0130\u0131\u017F0-9\n/.[]\u0663_*";

    /// <summary>
    /// Covers every pattern that a provider registers or an icon rule file contains. The patterns are collected from the
    /// composed application, so a pattern added later is covered without a change here.
    /// </summary>
    [Test]
    public void IsMatch_EveryRegisteredPattern_EqualsDotNetRegex()
    {
        var patterns = CollectRegisteredPatterns();
        patterns.Should().HaveCountGreaterThanOrEqualTo(63);

        var random = new Random(170);
        foreach (var pattern in patterns)
        {
            var reference = CreateReference(pattern);
            var subject = new TextPattern(pattern);
            var matches = 0;
            foreach (var text in CreateTexts(pattern, random))
            {
                var expected = reference.IsMatch(text);
                matches += expected ? 1 : 0;
                if (subject.IsMatch(text) != expected)
                {
                    Assert.Fail($"'{pattern}' on '{Regex.Escape(text)}': .NET returns {expected}.");
                }
            }

            matches.Should().BePositive("a text that matches '{0}' is needed for a meaningful comparison", pattern);
        }
    }

    /// <summary>The case folding equals .NET for every character against every ASCII character.</summary>
    [Test]
    public void IsMatch_IgnoreCaseLetter_EqualsDotNetRegexForAllChars()
    {
        foreach (var letter in "abcdefghijklmnopqrstuvwxyzAKZ0_-/")
        {
            foreach (var pattern in new[] { $"(?i)^{letter}$", $"(?i)^[^{letter}]$" })
            {
                var reference = CreateReference(pattern);
                var subject = new TextPattern(pattern);
                for (var character = 0; character <= char.MaxValue; character++)
                {
                    var text = ((char)character).ToString();
                    if (subject.IsMatch(text) != reference.IsMatch(text))
                    {
                        Assert.Fail($"'{pattern}' differs for U+{character:X4}.");
                    }
                }
            }
        }
    }

    [Test]
    [Arguments(@"^\d$")]
    [Arguments(@"^.$")]
    [Arguments(@"^[A-Fa-f]$")]
    [Arguments(@"(?i)^[a-f0-9]$")]
    [Arguments(@"(?i)^[^A-F]$")]
    public void IsMatch_CharacterSet_EqualsDotNetRegexForAllChars(string pattern)
    {
        var reference = CreateReference(pattern);
        var subject = new TextPattern(pattern);
        for (var character = 0; character <= char.MaxValue; character++)
        {
            var text = ((char)character).ToString();
            if (subject.IsMatch(text) != reference.IsMatch(text))
            {
                Assert.Fail($"'{pattern}' differs for U+{character:X4}.");
            }
        }
    }

    /// <summary>Covers supported syntax that no registered pattern uses in this combination.</summary>
    [Test]
    [Arguments("")]
    [Arguments("a||b")]
    [Arguments("(a|)b")]
    [Arguments("(^a|b)c")]
    [Arguments("(^a)*b")]
    [Arguments("(a*)*b")]
    [Arguments("(a?){2,3}$")]
    [Arguments("()*a")]
    [Arguments("a{0}b")]
    [Arguments("^a{2,}$")]
    [Arguments("^(ab){1,2}$")]
    [Arguments("^a+b?$")]
    [Arguments("a$|^b")]
    [Arguments("a$b")]
    [Arguments("b^a")]
    [Arguments("(?!a)b")]
    [Arguments("^(?!ab|b$)[ab]+$")]
    [Arguments("(?:a|ab)(?:c|bcd)$")]
    [Arguments(@"\.\-\[\]\\a")]
    [Arguments("[a-]b")]
    [Arguments("[-a]b")]
    [Arguments(@"[\]a]b")]
    [Arguments("[a^]b")]
    public void IsMatch_SupportedSyntax_EqualsDotNetRegex(string pattern)
    {
        var reference = CreateReference(pattern);
        var subject = new TextPattern(pattern);
        foreach (var text in CreateAllTexts("ab-\n", 6).Concat(["ac", "abcd", "xac", ".-[]\\a", "]b", "^b", "b^a"]))
        {
            subject.IsMatch(text).Should().Be(reference.IsMatch(text), "of '{0}' on '{1}'", pattern, Regex.Escape(text));
        }
    }

    /// <summary>Syntax outside the subset is rejected instead of being read as something else.</summary>
    [Test]
    [Arguments("a*?")]
    [Arguments("a+?")]
    [Arguments("a??")]
    [Arguments("a{2}?")]
    [Arguments("a**")]
    [Arguments("*a")]
    [Arguments("|+a")]
    [Arguments("^*a")]
    [Arguments("$?")]
    [Arguments("(?!a)*b")]
    [Arguments(@"\s")]
    [Arguments(@"\b")]
    [Arguments(@"\w")]
    [Arguments(@"\D")]
    [Arguments(@"(a)\1")]
    [Arguments(@"\_")]
    [Arguments(@"\x41")]
    [Arguments(@"a\")]
    [Arguments("(a")]
    [Arguments("a)")]
    [Arguments("[a")]
    [Arguments("[")]
    [Arguments("a]")]
    [Arguments("a}")]
    [Arguments("[]")]
    [Arguments("[]a]")]
    [Arguments("[^]")]
    [Arguments("[b-a]")]
    [Arguments(@"[\d]")]
    [Arguments("[a-c-[b]]")]
    [Arguments("[[:alpha:]]")]
    [Arguments("a{")]
    [Arguments("a{x}")]
    [Arguments("a{1")]
    [Arguments("a{2,1}")]
    [Arguments("a{,2}")]
    [Arguments("a{99999999999}")]
    [Arguments("(?=a)")]
    [Arguments("(?<n>a)")]
    [Arguments("(?<!a)b")]
    [Arguments("(?>a)")]
    [Arguments("(?i:a)")]
    [Arguments("a(?i)b")]
    [Arguments("(?i)\u00FC")]
    [Arguments("(?i)[0-z]")]
    [Arguments("(?i)[A-z]")]
    public void Constructor_UnsupportedSyntax_Throws(string pattern)
    {
        var create = () => new TextPattern(pattern);

        create.Should().Throw<ArgumentException>();
    }

    /// <summary>The time grows linearly and the stack does not grow with the value.</summary>
    [Test]
    public void IsMatch_VeryLongValue_Completes()
    {
        var text = new string('a', 1_000_000);

        new TextPattern("(a|aa)*(a|aa)*b").IsMatch(text).Should().BeFalse();
        new TextPattern("^[^/]+$").IsMatch(text).Should().BeTrue();
    }

    /// <summary>A pattern with more states than fit on the stack works.</summary>
    [Test]
    public void IsMatch_VeryLongPattern_Matches()
    {
        var text = new string('a', 5_000);

        new TextPattern($"^{text}$").IsMatch(text).Should().BeTrue();
        new TextPattern($"^{text}$").IsMatch(text + "a").Should().BeFalse();
    }

    /// <summary>Creates the reference with the options the application used before.</summary>
    private static Regex CreateReference(string pattern)
        => new(pattern, RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(10));

    /// <summary>Creates all texts up to a length from an alphabet.</summary>
    private static IEnumerable<string> CreateAllTexts(string alphabet, int maxLength)
    {
        List<string> texts = [string.Empty];
        for (var length = 0; length <= maxLength; length++)
        {
            foreach (var text in texts)
            {
                yield return text;
            }

            texts = [.. texts.SelectMany(text => alphabet.Select(character => text + character))];
        }
    }

    /// <summary>Creates texts around the literals of a pattern, then changes them at random positions.</summary>
    private static IEnumerable<string> CreateTexts(string pattern, Random random)
    {
        var literals = SyntaxRegex().Replace(pattern, string.Empty).Split('|');
        string[] seeds =
        [
            "", "10.0.0.1", "10.0.0.1/24", "443", "80-90", "*", "0a1b2c3d-1111-2222-3333-444455556666", "x\n/azurerm", "my_port_x", "a\nport",
            "registry.terraform.io/hashicorp/azurerm", "registry.terraform.io/azure/azapi", "registry.terraform.io/hashicorp/azuread",
            "registry.terraform.io/microsoft/azuredevops", "members[12]", "member[\u0663]", "administrator", "azuread_group_without_members",
            "subscription_id", "/subscriptions/a/providers/Microsoft.Authorization/roleDefinitions/b",
            "/providers/microsoft.authorization/roleDefinitions/b\nc", .. literals,
        ];

        foreach (var seed in seeds.SelectMany(seed => new[] { seed, seed.ToUpperInvariant(), seed + "\n", seed + "\n\n", "\n" + seed, "a" + seed, seed + "a" }))
        {
            yield return seed;
            for (var edit = 0; edit < 40; edit++)
            {
                yield return Change(Change(seed, random), random);
            }
        }

        foreach (var literal in literals)
        {
            for (var index = 0; index < literal.Length; index++)
            {
                foreach (var special in "\u212A\u0130\u0131\u017F\u00C5")
                {
                    yield return $"{literal[..index]}{special}{literal[(index + 1)..]}";
                }
            }
        }
    }

    /// <summary>Inserts, replaces or removes one character.</summary>
    private static string Change(string text, Random random)
    {
        var index = random.Next(text.Length + 1);
        var character = EditCharacters[random.Next(EditCharacters.Length)].ToString();
        return random.Next(3) switch
        {
            0 => text.Insert(index, character),
            1 when index < text.Length => text.Remove(index, 1).Insert(index, character),
            _ when index < text.Length => text.Remove(index, 1),
            _ => text,
        };
    }

    /// <summary>Collects the distinct patterns of all registrations and icon rules from the composed application.</summary>
    private static HashSet<string> CollectRegisteredPatterns()
    {
        var services = new CompositionRoot(new CliOptions()).ComposeServices();
        var contributions = (ProviderContributionSet)GetField(services.ModelBuilder, "_resolvedProviderContributions")!;

        var patterns = new HashSet<string>(StringComparer.Ordinal);
        CollectPatterns(contributions.CreateValueFormatterRegistry(), patterns);
        CollectPatterns(contributions.CreateIconProviderRegistry(), patterns);
        return patterns;
    }

    /// <summary>Collects the patterns of a service that owns a pattern registry, and of the services in it.</summary>
    private static void CollectPatterns(object owner, HashSet<string> patterns)
    {
        if (GetField(owner, "_registry") is not { } registry)
        {
            return;
        }

        foreach (var registration in (IEnumerable)GetField(registry, "_registrations")!)
        {
            var pattern = (MatchPattern)registration.GetType().GetProperty("Pattern")!.GetValue(registration)!;
            TextPattern?[] parts = [pattern.ProviderPattern, pattern.ResourceTypePattern, pattern.AttributeNamePattern, pattern.ValuePattern];
            patterns.UnionWith(parts.OfType<TextPattern>().Select(part => part.ToString()));

            CollectPatterns(registration.GetType().GetProperty("Service")!.GetValue(registration)!, patterns);
        }
    }

    /// <summary>Reads a private field, or <c>null</c> when the type has none with this name.</summary>
#pragma warning disable S3011 // The registries do not expose their registrations, and only this test needs them.
    private static object? GetField(object instance, string name)
        => instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(instance);
#pragma warning restore S3011

    /// <summary>Matches the syntax in a pattern, so that its literals remain.</summary>
    [GeneratedRegex(@"\(\?i\)|\(\?:|\(\?!.*?\)|[\^$()?\\+*\[\]{}]", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex SyntaxRegex();
}
