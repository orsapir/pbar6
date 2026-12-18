namespace Pbar6.Core.Runs;

public sealed record RunRequest(string? Name = null, bool StartNew = false, int? FirstRecords = null);
