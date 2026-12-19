using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlAnswerMemory(SqlDatabase database) : IAnswerMemory
{
    public Task<IReadOnlyDictionary<string, string>> Find(long runId, string api, IReadOnlyCollection<string> questionKeys, CancellationToken cancellation) => database.Query<IReadOnlyDictionary<string, string>>(async session =>
        (await new MemoryShelf(session, MemoryKind.Answer, api, runId).Find(questionKeys)).ToDictionary(answer => answer.Item, answer => answer.Body!), cancellation);

    public Task Save(long runId, string api, IReadOnlyDictionary<string, string> answersByQuestionKey, CancellationToken cancellation) => database.Change(session =>
        new MemoryShelf(session, MemoryKind.Answer, api, runId).AddMissing(answersByQuestionKey.Select(answer => new MemoryRow(answer.Key, answer.Value))), cancellation);
}
