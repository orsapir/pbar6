using Pbar6.Scripting.References.Apis;
using Pbar6.Scripting.References.Indices;
using Pbar6.Scripting.References.Tables;

namespace Pbar6.Scripting;

public static class Connections
{
    public static DatabaseReference Database(string connection) => new(connection);

    public static ApiReference Api(string connection) => new(connection);

    public static IndexReference Index(string index) => new(index);

    public static TypedIndexReference<TDocument> Index<TDocument>(string index) where TDocument : class => new(index);
}
