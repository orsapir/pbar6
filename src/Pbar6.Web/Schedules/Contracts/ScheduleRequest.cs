namespace Pbar6.Web.Schedules.Contracts;

public sealed record ScheduleRequest(string Script, string? Variant, Rhythm Rhythm, int? LastHours, string? Confirmation, bool Everything = false);
