namespace Pbar6.Core.Planning;

public sealed record RecordDecision(Verdict Verdict, string? FailureReason = null, string? MissingInTarget = null);
