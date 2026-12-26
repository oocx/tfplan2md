using System.Text.Json;
using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.Tests.Parsing;

/// <summary>
/// One JSON input with the result recorded from the 1.54.1 binary, the last version that used the framework's
/// serializer. The recorded values are the specification of the hand-written binding: never edit them by hand.
/// Related feature: docs/features/170-reduce-binary-size/design.md (Test Plan).
/// </summary>
/// <param name="Name">The name of the case.</param>
/// <param name="Input">The text of the input file.</param>
/// <param name="ExitCode">The recorded exit code.</param>
/// <param name="StandardError">The recorded standard error. The mapping file is called <c>mapping.json</c>.</param>
/// <param name="DebugDetails">For mapping files: the recorded principal mapping lines of the <c>--debug</c> section.</param>
/// <param name="EquivalentTo">For accepted input: an input that gave the same report.</param>
public sealed partial record JsonCompatibilityCase(
    string Name,
    string Input,
    int ExitCode,
    string StandardError,
    IReadOnlyList<string>? DebugDetails,
    string? EquivalentTo)
{
    /// <summary>Reads camel case property names.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Gets the recorded plan cases.</summary>
    /// <returns>One factory per case.</returns>
    public static IEnumerable<Func<JsonCompatibilityCase>> Plans() => Load("plan-cases.json");

    /// <summary>Gets the plan cases whose recorded text contains a framework message.</summary>
    /// <returns>One factory per case.</returns>
    public static IEnumerable<Func<JsonCompatibilityCase>> PlansWithFrameworkText() => Plans().Where(factory => factory().HasFrameworkText);

    /// <summary>Gets the other plan cases.</summary>
    /// <returns>One factory per case.</returns>
    public static IEnumerable<Func<JsonCompatibilityCase>> PlansWithOwnText() => Plans().Where(factory => !factory().HasFrameworkText);

    /// <summary>Gets the recorded principal mapping file cases.</summary>
    /// <returns>One factory per case.</returns>
    public static IEnumerable<Func<JsonCompatibilityCase>> Mappings() => Load("mapping-cases.json");

    /// <summary>Gets the mapping file cases whose recorded text contains a framework message.</summary>
    /// <returns>One factory per case.</returns>
    public static IEnumerable<Func<JsonCompatibilityCase>> MappingsWithFrameworkText() => Mappings().Where(factory => factory().HasFrameworkText);

    /// <summary>Gets the other mapping file cases.</summary>
    /// <returns>One factory per case.</returns>
    public static IEnumerable<Func<JsonCompatibilityCase>> MappingsWithOwnText() => Mappings().Where(factory => !factory().HasFrameworkText);

    /// <summary>
    /// Gets a value indicating whether the recorded text contains a resource key of the framework, such as
    /// <c>ZeroDepthAtEnd</c>. Only the published configuration prints keys, so such a case needs a process of its own. A
    /// case that is sorted wrongly fails, because the test process prints the long text.
    /// </summary>
    internal bool HasFrameworkText => FrameworkTextRegex().IsMatch(StandardError);

    /// <summary>
    /// Gets the position that the recorded message contains.
    /// </summary>
    /// <returns>The path, line and byte position, or <c>null</c> when the message has none.</returns>
    internal (string Path, long Line, long Byte)? GetRecordedPosition()
    {
        var match = PositionRegex().Match(StandardError);
        return match.Success
            ? (match.Groups["path"].Value, long.Parse(match.Groups["line"].Value, System.Globalization.CultureInfo.InvariantCulture), long.Parse(match.Groups["byte"].Value, System.Globalization.CultureInfo.InvariantCulture))
            : null;
    }

    /// <inheritdoc />
    public override string ToString() => Name;

    /// <summary>Loads a case file.</summary>
    private static IEnumerable<Func<JsonCompatibilityCase>> Load(string fileName)
        => JsonSerializer.Deserialize<List<JsonCompatibilityCase>>(File.ReadAllText(Path.Combine("TestData", "JsonCompatibility", fileName)), Options)!
            .Select(testCase => (Func<JsonCompatibilityCase>)(() => testCase));

    /// <summary>Matches a resource key after the start of a message. The one of conversion errors is written by the binding.</summary>
    [GeneratedRegex(@": (?!DeserializeUnableToConvertValue)(?=[A-Za-z0-9]*[a-z0-9][A-Z]|Arg)[A-Z][A-Za-z0-9_]+(?:[ ,.]|$)", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex FrameworkTextRegex();

    /// <summary>Matches the position suffix of a JSON error message.</summary>
    [GeneratedRegex(@" Path: (?<path>\$.*) \| LineNumber: (?<line>\d+) \| BytePositionInLine: (?<byte>\d+)\.$", RegexOptions.Singleline | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex PositionRegex();
}
