namespace Pbar6.Sql.Storage.Tables;

public sealed record MissingPart(string Table, string? Column, string Statement)
{
    public string Name => Column is null ? Table : $"{Table}.{Column}";
}
