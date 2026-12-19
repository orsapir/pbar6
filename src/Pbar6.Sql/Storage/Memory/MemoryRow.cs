namespace Pbar6.Sql.Storage.Memory;

public sealed record MemoryRow(string Item, string? Body = null, string? State = null, string? Remark = null, long? NumberValue = null);
