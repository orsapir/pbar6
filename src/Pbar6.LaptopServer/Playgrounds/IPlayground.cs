using Pbar6.Sql.Access;
using Pbar6.TestData.Indices;

namespace Pbar6.LaptopServer.Playgrounds;

public interface IPlayground : IDisposable
{
    string Description { get; }

    Task<SqlDatabase> CreateEmptyDatabase(string name);

    Task<IOrderIndex> CreateEmptyIndex(string prefix);

    Task<(string Address, string Topic)> CreateEmptyTopic(string topic);
}
