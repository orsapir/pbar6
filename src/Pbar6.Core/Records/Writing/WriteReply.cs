namespace Pbar6.Core.Records.Writing;

public sealed record WriteReply(string Id, WriteOutcome Outcome, string? Reason = null);
