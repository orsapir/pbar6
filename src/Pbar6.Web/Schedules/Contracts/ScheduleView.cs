using Pbar6.Tool.Schedules;

namespace Pbar6.Web.Schedules.Contracts;

public sealed record ScheduleView(
    long Id, string Script, string? Variant, Rhythm Rhythm, int? LastHours, bool IsActive, string CreatedBy, DateTimeOffset NextAt, DateTimeOffset TryAt, bool IsWorking,
    long? LastRunId, DateTimeOffset? LastEndedAt, ScheduleState? LastState, string? LastProblem);
