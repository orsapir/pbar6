namespace Pbar6.Sql.Storage.Rows;

public sealed record Acceptance(string By, string Comment)
{
    public string ToJson() => JsonSerializer.Serialize(this);

    public static Acceptance? FromJson(string? text) => text is null ? null : JsonSerializer.Deserialize<Acceptance>(text);
}
