using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlAnswerMemory(SqlDatabase database) : IAnswerMemory
{
    public Task<IReadOnlyDictionary<string, string>> Find(long runId, string api, IReadOnlyCollection<string> questionKeys, CancellationToken cancellation) => database.Query<IReadOnlyDictionary<string, string>>(async session =>
    {
        var answers = new Dictionary<string, string>();
        foreach (var part in SqlIdList.Split(questionKeys))
            foreach (var (key, answer) in await session.Read(
                $"select QUESTION_KEY, ANSWER from PBAR6_ANSWER where RUN_ID = :run_id and API = :api and QUESTION_KEY in ({SqlIdList.Placeholders(part)})",
                row => (row.Text(0), row.Text(1)),
                [("run_id", runId), ("api", api), .. SqlIdList.Arguments(part)]))
                answers[key] = answer;
        return answers;
    }, cancellation);

    public Task Save(long runId, string api, IReadOnlyDictionary<string, string> answersByQuestionKey, CancellationToken cancellation) => database.Change(async session =>
    {
        var outcomes = await session.ExecuteRows(
            "insert into PBAR6_ANSWER (RUN_ID, API, QUESTION_KEY, ANSWER) values (:run_id, :api, :question_key, :answer)",
            answersByQuestionKey.Select(answer => (SqlArgument[])[("run_id", runId), ("api", api), ("question_key", answer.Key), ("answer", answer.Value)]).ToList());
        if (outcomes.FirstOrDefault(outcome => outcome.Problem is not null && !session.Dialect.IsUniqueViolation(outcome.Problem))?.Problem is { } problem) throw problem;
    }, cancellation);
}
