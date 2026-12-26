using System.Globalization;
using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.HtmlGeneration.Explanations;

/// <summary>
/// Explains a value that is a complete ISO 8601 duration, such as <c>P14D</c> or <c>PT1H30M</c>.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal sealed class DurationExplainer : IValueExplainer
{
    /// <inheritdoc/>
    public ValueDescription? Describe(string resourceType, string path, string value)
        => IsoDuration.TryParse(value) is { } duration ? new ValueDescription(duration.Text) : null;

    /// <inheritdoc/>
    public string? Compare(string before, string after)
    {
        var (from, to) = (IsoDuration.TryParse(before)!, IsoDuration.TryParse(after)!);

        // A month has no fixed number of days, so months and days are never compared with each other. A fraction of a
        // second only occurs in "never" values such as P10675199DT2H48M5.4775807S, where a difference says nothing.
        if (from.HasFraction || to.HasFraction)
        {
            return null;
        }

        if (from.Months == 0 && to.Months == 0)
        {
            return Difference(to.Seconds - from.Seconds, SecondsText);
        }

        return from.Seconds == 0 && to.Seconds == 0 ? Difference(to.Months - from.Months, MonthsText) : null;
    }

    /// <summary>
    /// Writes a difference as a sentence.
    /// </summary>
    /// <param name="difference">The difference.</param>
    /// <param name="format">Formats a positive number of units.</param>
    /// <returns>The sentence.</returns>
    private static string Difference(long difference, Func<long, string> format)
    {
        var direction = difference > 0 ? "longer" : "shorter";
        return difference == 0 ? "The length stays the same." : $"{format(Math.Abs(difference))} {direction}.";
    }

    /// <summary>
    /// Formats a number of months.
    /// </summary>
    /// <param name="months">The months.</param>
    /// <returns>Years and months.</returns>
    private static string MonthsText(long months) => IsoDuration.Join([IsoDuration.Unit(months / 12, "year"), IsoDuration.Unit(months % 12, "month")]);

    /// <summary>
    /// Formats a number of seconds.
    /// </summary>
    /// <param name="seconds">The seconds.</param>
    /// <returns>Days, hours, minutes and seconds.</returns>
    private static string SecondsText(long seconds) => IsoDuration.Join(
    [
        IsoDuration.Unit(seconds / 86400, "day"),
        IsoDuration.Unit((seconds / 3600) % 24, "hour"),
        IsoDuration.Unit((seconds / 60) % 60, "minute"),
        IsoDuration.Unit(seconds % 60, "second"),
    ]);
}

/// <summary>
/// An ISO 8601 duration.
/// </summary>
/// <param name="Text">The duration in words, with the units it is written in.</param>
/// <param name="Months">The years and months, in months.</param>
/// <param name="Seconds">The weeks, days, hours, minutes and whole seconds, in seconds.</param>
/// <param name="HasFraction">Whether the seconds have a fraction, which <paramref name="Seconds"/> leaves out.</param>
internal sealed record IsoDuration(string Text, long Months, long Seconds, bool HasFraction)
{
    /// <summary>The units before the <c>T</c>, in the order ISO 8601 requires.</summary>
    private const string DateUnits = "YMD";

    /// <summary>The units after the <c>T</c>.</summary>
    private const string TimeUnits = "HMS";

    /// <summary>The longest number of a unit, which keeps every calculation in range.</summary>
    private const int MaxDigits = 9;

    /// <summary>
    /// Parses a duration. The whole text must be one, in upper case; only seconds may have a fraction, and weeks stand
    /// alone.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The duration, or <c>null</c>.</returns>
    internal static IsoDuration? TryParse(string text)
    {
        if (text.Length < 3 || text[0] != 'P')
        {
            return null;
        }

        if (text[^1] == 'W')
        {
            return Whole(text[1..^1]) is { } weeks ? new IsoDuration(Plural(weeks, "week"), 0, weeks * 7 * 86400, HasFraction: false) : null;
        }

        var time = text.IndexOf('T', StringComparison.Ordinal);
        var date = Parts(time < 0 ? text[1..] : text[1..time], DateUnits, ["year", "month", "day"], [12, 1, 86400]);
        var clock = Parts(time < 0 ? string.Empty : text[(time + 1)..], TimeUnits, ["hour", "minute", "second"], [3600, 60, 1]);
        if (date is null || clock is null || (time >= 0 && clock.Count == 0))
        {
            return null;
        }

        CompactList<DurationPart> parts = [.. date, .. clock];
        var shown = new List<string>();
        parts.FindAll(part => part.Number > 0 || part.Fraction.Length > 0).ForEach(part => shown.Add(part.Text));
        return new IsoDuration(
            shown.Count > 0 ? string.Join(' ', shown) : parts[parts.Count - 1].Text,
            Sum(date, part => part.Length < 86400),
            Sum(date, part => part.Length == 86400) + Sum(clock, _ => true),
            clock.Exists(part => part.Fraction.Length > 0));

        static long Sum(CompactList<DurationPart> all, Func<DurationPart, bool> condition)
        {
            var sum = 0L;
            all.FindAll(condition).ForEach(part => sum += part.Number * part.Length);
            return sum;
        }
    }

    /// <summary>
    /// Parses the numbers and units of the date or the time half.
    /// </summary>
    /// <param name="text">The half, such as <c>1H30M</c>.</param>
    /// <param name="units">The designators, in order; each occurs at most once.</param>
    /// <param name="names">The name of each unit.</param>
    /// <param name="lengths">The length of each unit.</param>
    /// <returns>The parts, or <c>null</c> when the text is no such half.</returns>
    private static CompactList<DurationPart>? Parts(string text, string units, string[] names, long[] lengths)
    {
        var parts = new CompactList<DurationPart>();
        var (start, last) = (0, -1);
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsAsciiDigit(text[index]) || text[index] == '.')
            {
                continue;
            }

            var unit = units.IndexOf(text[index], StringComparison.Ordinal);
            var number = text[start..index];
            var point = text[index] == 'S' ? number.IndexOf('.', StringComparison.Ordinal) : -1;
            var fraction = point < 0 ? string.Empty : number[point..];
            if (unit <= last || Whole(number[..^fraction.Length]) is not { } whole
                || (point >= 0 && (fraction.Length == 1 || !fraction[1..].All(char.IsAsciiDigit))))
            {
                return null;
            }

            parts.Add(new DurationPart(whole, fraction, names[unit], lengths[unit]));
            (last, start) = (unit, index + 1);
        }

        return start == text.Length ? parts : null;
    }

    /// <summary>
    /// Parses a whole number.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number, or <c>null</c> for anything but one to nine digits.</returns>
    private static long? Whole(string text)
        => text.Length is > 0 and <= MaxDigits && text.All(char.IsAsciiDigit) ? long.Parse(text, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Formats a number with its unit, or nothing for zero.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <param name="name">The unit in the singular.</param>
    /// <returns>The text, empty for zero.</returns>
    internal static string Unit(long number, string name) => number == 0 ? string.Empty : Plural(number, name);

    /// <summary>
    /// Joins the parts that are not empty.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The text.</returns>
    internal static string Join(IEnumerable<string> parts) => string.Join(' ', parts.Where(part => part.Length > 0));

    /// <summary>
    /// Formats a number with its unit.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <param name="name">The unit in the singular.</param>
    /// <returns>The text, such as <c>14 days</c>.</returns>
    private static string Plural(long number, string name) => Ipv4RangeExplainer.Number(number) + " " + name + (number == 1 ? string.Empty : "s");

    /// <summary>
    /// A number with its unit.
    /// </summary>
    /// <param name="Number">The whole number.</param>
    /// <param name="Fraction">The fraction with its point, or an empty text.</param>
    /// <param name="Name">The unit in the singular.</param>
    /// <param name="Length">The length of the unit: in months for years and months, otherwise in seconds.</param>
    private sealed record DurationPart(long Number, string Fraction, string Name, long Length)
    {
        /// <summary>Gets the part in words, such as <c>14 days</c>.</summary>
        internal string Text => Fraction.Length == 0 ? Plural(Number, Name) : Ipv4RangeExplainer.Number(Number) + Fraction + " " + Name + "s";
    }
}
