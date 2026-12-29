using Pbar6.Tool.Schedules;

namespace Pbar6.Web.Schedules.Contracts;

public sealed record ScheduleRequest(string Script, string? Variant, Rhythm Rhythm, int? LastHours, IReadOnlyList<string>? Answers, bool Everything = false);
