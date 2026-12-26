using System.Globalization;

namespace Oocx.TfPlan2Md.HtmlGeneration.Explanations;

/// <summary>
/// A schedule in the standard cron format: minute, hour, day of the month, month and day of the week.
/// </summary>
/// <remarks>
/// Only numbers, <c>*</c>, lists, ranges and steps are read. Names, <c>7</c> for Sunday and a day of the month together
/// with a day of the week mean different things to different services, so they give no schedule and no explanation.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
/// <param name="Minutes">The start times as minutes after midnight, in ascending order.</param>
/// <param name="Weekdays">The days of the week, from 0 for Sunday, in ascending order.</param>
/// <param name="MonthDays">The days of the month, or <c>null</c> for every day.</param>
/// <param name="Months">The months, from 1, in ascending order.</param>
internal sealed record CronSchedule(int[] Minutes, int[] Weekdays, int[]? MonthDays, int[] Months)
{
    /// <summary>The most start times named one by one.</summary>
    private const int MaxListed = 4;

    /// <summary>The minutes of a day.</summary>
    private const int DayMinutes = 1440;

    /// <summary>The names of the days, from Sunday.</summary>
    private static readonly string[] DayNames = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    /// <summary>The names of the months, from January.</summary>
    private static readonly string[] MonthNames =
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    /// <summary>
    /// Parses a schedule.
    /// </summary>
    /// <param name="text">The expression, such as <c>0 2 * * 1-5</c>.</param>
    /// <returns>The schedule, or <c>null</c> when it is not one this class reads.</returns>
    internal static CronSchedule? TryParse(string text)
    {
        var fields = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 5 || (fields[2] != "*" && fields[4] != "*")
            || Field(fields[0], 0, 59) is not { } minutes || Field(fields[1], 0, 23) is not { } hours
            || Field(fields[2], 1, 31) is not { } monthDays || Field(fields[3], 1, 12) is not { } months
            || Field(fields[4], 0, 6) is not { } weekdays)
        {
            return null;
        }

        var times = hours.SelectMany(hour => minutes.Select(minute => (hour * 60) + minute)).ToArray();
        return new CronSchedule(times, weekdays, monthDays.Length == 31 ? null : monthDays, months);
    }

    /// <summary>
    /// Describes the schedule.
    /// </summary>
    /// <param name="timeZone">The time zone the service uses.</param>
    /// <returns>The text, such as <c>02:00 UTC, Monday to Friday</c>.</returns>
    internal string Describe(string timeZone)
    {
        var months = Months.Length == 12 ? string.Empty : ", in " + Names(Months, 13, month => MonthNames[month - 1]);
        return Times(timeZone) + ", " + Days() + months;
    }

    /// <summary>
    /// Describes the days, with Monday as the first day of the week.
    /// </summary>
    /// <returns>The text.</returns>
    private string Days()
    {
        if (MonthDays is not null)
        {
            return "on day " + string.Join(", ", MonthDays.Select(day => day.ToString(CultureInfo.InvariantCulture))) + " of the month";
        }

        // Sunday is 0, but the week starts on Monday.
        int[] fromMonday = [.. Weekdays.Where(day => day > 0), .. Weekdays.Where(day => day == 0)];
        return Weekdays.Length == 7 ? "every day" : Names(fromMonday, 7, day => DayNames[day]);
    }

    /// <summary>
    /// Describes the start times: a few one by one, more as an interval or as a count.
    /// </summary>
    /// <param name="timeZone">The time zone.</param>
    /// <returns>The text.</returns>
    private string Times(string timeZone)
    {
        if (Minutes.Length <= MaxListed)
        {
            return string.Join(", ", Minutes.Select(Clock)) + " " + timeZone;
        }

        var gap = Minutes[1] - Minutes[0];
        for (var index = 2; index < Minutes.Length; index++)
        {
            if (Minutes[index] - Minutes[index - 1] != gap)
            {
                return $"{Minutes.Length.ToString(CultureInfo.InvariantCulture)} times a day from {Clock(Minutes[0])} to {Clock(Minutes[^1])} {timeZone}";
            }
        }

        var (count, unit) = gap % 60 == 0 ? (gap / 60, "hour") : (gap, "minute");
        var every = count == 1 ? "every " + unit : $"every {count.ToString(CultureInfo.InvariantCulture)} {unit}s";
        var allDay = DayMinutes - Minutes[^1] + Minutes[0] == gap;
        return allDay && Minutes[0] == 0 ? every : $"{every} from {Clock(Minutes[0])} to {Clock(Minutes[^1])} {timeZone}";
    }

    /// <summary>
    /// Names numbers: three or more in a row as a range, others one by one.
    /// </summary>
    /// <param name="numbers">The numbers in display order.</param>
    /// <param name="modulus">The number after which counting starts again.</param>
    /// <param name="name">Returns the name of a number.</param>
    /// <returns>The names.</returns>
    private static string Names(int[] numbers, int modulus, Func<int, string> name)
    {
        var inARow = numbers.Length > 2 && Enumerable.Range(1, numbers.Length - 1).All(index => numbers[index] == (numbers[index - 1] + 1) % modulus);
        return inARow ? name(numbers[0]) + " to " + name(numbers[^1]) : string.Join(", ", numbers.Select(name));
    }

    /// <summary>
    /// Formats a time of day.
    /// </summary>
    /// <param name="minutes">The minutes after midnight.</param>
    /// <returns>The time, such as <c>02:00</c>.</returns>
    private static string Clock(int minutes) => string.Create(CultureInfo.InvariantCulture, $"{minutes / 60:00}:{minutes % 60:00}");

    /// <summary>
    /// Parses one field.
    /// </summary>
    /// <param name="text">The field, such as <c>1-5</c>, <c>*/15</c> or <c>0,30</c>.</param>
    /// <param name="minimum">The smallest valid number.</param>
    /// <param name="maximum">The largest valid number.</param>
    /// <returns>The numbers in ascending order, or <c>null</c>.</returns>
    private static int[]? Field(string text, int minimum, int maximum)
    {
        var numbers = new bool[maximum + 1];
        foreach (var item in text.Split(','))
        {
            if (Item(item, minimum, maximum) is not var (low, high, step))
            {
                return null;
            }

            for (var number = low; number <= high; number += step)
            {
                numbers[number] = true;
            }
        }

        return [.. Enumerable.Range(minimum, maximum - minimum + 1).Where(number => numbers[number])];
    }

    /// <summary>
    /// Parses one item of a field's list.
    /// </summary>
    /// <param name="item">The item, such as <c>5</c>, <c>1-5</c> or <c>*/15</c>.</param>
    /// <param name="minimum">The smallest valid number.</param>
    /// <param name="maximum">The largest valid number.</param>
    /// <returns>The first and last number and the step, or <c>null</c>.</returns>
    private static (int Low, int High, int Step)? Item(string item, int minimum, int maximum)
    {
        var parts = item.Split('/');
        var step = parts.Length == 1 ? 1 : Number(parts[1]);
        if (parts.Length > 2 || step is not > 0)
        {
            return null;
        }

        if (parts[0] == "*")
        {
            return (minimum, maximum, step.Value);
        }

        // A step needs a range: services read "5/15" in different ways.
        var ends = parts[0].Split('-');
        return ends.Length <= 2 && (ends.Length == 2 || parts.Length == 1)
            && Number(ends[0]) is { } low && Number(ends[^1]) is { } high && low >= minimum && low <= high && high <= maximum
                ? (low, high, step.Value)
                : null;
    }

    /// <summary>
    /// Parses a number of one or two digits.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number, or <c>null</c>.</returns>
    private static int? Number(string text)
        => text.Length is 1 or 2 && text.All(char.IsAsciiDigit) ? int.Parse(text, CultureInfo.InvariantCulture) : null;
}
