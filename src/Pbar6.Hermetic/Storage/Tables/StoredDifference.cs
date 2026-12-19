namespace Pbar6.Hermetic.Storage.Tables;

public sealed record StoredDifference(string Step, string Field, string Pattern, string? Left, string? Right);
