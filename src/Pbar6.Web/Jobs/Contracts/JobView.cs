namespace Pbar6.Web.Jobs.Contracts;

public sealed record JobView(string Id, string Title, string Place, string? Script, string? Variant, string Command, string? Step, string StartedBy, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, JobState State, long LastLine);
