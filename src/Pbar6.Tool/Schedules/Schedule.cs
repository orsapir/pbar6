using Pbar6.Core.Records.Reading;

namespace Pbar6.Tool.Schedules;

public sealed record Schedule(
    long Id, string Script, string? Variant, Rhythm Rhythm, int? LastHours, bool IsActive, string CreatedBy,
    DateTimeOffset NextAt, DateTimeOffset TryAt, DateTimeOffset? PlannedAt, DateTimeOffset? BusyUntil,
    string? LastRun, DateTimeOffset? LastEndedAt, ScheduleState? LastState, string? LastProblem)
{
    public string ScriptName => Variant is null ? Script : $"{Script}@{Variant}";

    public TimeWindow Window => LastHours is { } hours ? new TimeWindow(Rhythm.GoBack(NextAt, hours), PlannedAt) : TimeWindow.Everything;

    public string RunName => $"{ScriptName}-{NextAt.UtcDateTime:yyyyMMdd-HHmmss}-s{Id}";

    public bool IsFreeAt(DateTimeOffset now) => BusyUntil is null || BusyUntil <= now;
}
