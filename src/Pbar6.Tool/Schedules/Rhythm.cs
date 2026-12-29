using System.Globalization;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Schedules;

public sealed record Rhythm(int? EveryMinutes, string? At, IReadOnlyList<DayOfWeek>? Days, string? TimeZone)
{
    private const int MostMinutes = 7 * 24 * 60;
    private const int DaysToLookAhead = 8;
    private const int HoursOfDay = 24;
    private const string TimeFormat = "HH:mm";

    public void EnsureRight()
    {
        if (EveryMinutes is { } minutes)
        {
            if (minutes is < 1 or > MostMinutes) throw new UserDecisionNeededException("Choose between 1 minute and 7 days.");
            return;
        }
        if (!TimeOnly.TryParseExact(At, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) throw new UserDecisionNeededException("Choose a time of the day, such as 02:00.");
        if (Days is not { Count: > 0 }) throw new UserDecisionNeededException("Choose at least one day.");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone ?? "", out _)) throw new UserDecisionNeededException($"The time zone '{TimeZone}' is not known here.");
    }

    public DateTimeOffset FindNext(DateTimeOffset after) => EveryMinutes is { } minutes
        ? after.AddMinutes(minutes)
        : FindNextDay(after, TimeZoneInfo.FindSystemTimeZoneById(TimeZone!));

    public DateTimeOffset FindNewest(DateTimeOffset due, DateTimeOffset now)
    {
        if (EveryMinutes is { } minutes) return due.AddMinutes(Math.Max(0, Math.Floor((now - due).TotalMinutes / minutes)) * minutes);
        while (FindNext(due) is var next && next <= now) due = next;
        return due;
    }

    public DateTimeOffset GoBack(DateTimeOffset moment, int hours)
    {
        if (EveryMinutes is not null || hours % HoursOfDay != 0) return moment.AddHours(-hours);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZone!);
        return ToMoment(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, zone).DateTime).AddDays(-hours / HoursOfDay).ToDateTime(ReadTime()), zone);
    }

    public DateTimeOffset FindNextDay(DateTimeOffset after, TimeZoneInfo zone)
    {
        var time = ReadTime();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).DateTime);
        return Enumerable.Range(0, DaysToLookAhead).Select(today.AddDays).Where(day => Days!.Contains(day.DayOfWeek)).Select(day => ToMoment(day.ToDateTime(time), zone)).First(moment => moment > after);
    }

    private TimeOnly ReadTime() => TimeOnly.ParseExact(At!, TimeFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset ToMoment(DateTime local, TimeZoneInfo zone)
    {
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(30);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
