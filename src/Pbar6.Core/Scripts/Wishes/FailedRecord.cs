namespace Pbar6.Core.Scripts.Wishes;

public sealed record FailedRecord(string Id, string Reason) : Wish(Id);
