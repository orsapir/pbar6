namespace Pbar6.Scripting.References.Apis;

public sealed record ApiReference(string Connection)
{
    public ApiCallReference<TAnswer> Post<TAnswer>(string path) where TAnswer : class => new(Connection, path);

    public ApiRecordReference<TRow> Get<TRow>(string pathWithId) where TRow : class => new(Connection, pathWithId);
}
