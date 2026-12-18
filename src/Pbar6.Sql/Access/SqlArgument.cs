namespace Pbar6.Sql.Access;

public readonly record struct SqlArgument(string Name, object? Value)
{
    public static implicit operator SqlArgument((string Name, object? Value) pair) => new(pair.Name, pair.Value);
}
