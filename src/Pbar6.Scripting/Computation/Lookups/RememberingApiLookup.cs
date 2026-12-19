using System.Security.Cryptography;
using System.Text;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Scripting.Apis;

namespace Pbar6.Scripting.Computation.Lookups;

public sealed class RememberingApiLookup(ApiLookup api, string apiName, long runId, IAnswerMemory memory) : IRowLookup
{
    public int MostSampleRecords => api.MostSampleRecords;

    public DataUse Use => api.Use;

    public string DescribeMissing(string? key) => api.DescribeMissing(key);

    public async Task<IReadOnlyDictionary<string, LookupResult>> Find(IReadOnlyCollection<string> keys, CancellationToken cancellation)
    {
        var questionKeys = keys.ToDictionary(question => question, CreateQuestionKey);
        var remembered = await memory.Find(runId, apiName, questionKeys.Values, cancellation);
        var newAnswers = await api.Ask(keys.Where(question => !remembered.ContainsKey(questionKeys[question])).ToList(), cancellation);
        var answersWorthKeeping = newAnswers.Where(answer => answer.Value.Body is not null).ToDictionary(answer => questionKeys[answer.Key], answer => answer.Value.Body!);
        if (answersWorthKeeping.Count > 0) await memory.Save(runId, apiName, answersWorthKeeping, cancellation);
        return keys.ToDictionary(question => question, question => api.Read(newAnswers.GetValueOrDefault(question) ?? new ApiAnswer(remembered[questionKeys[question]], null)));
    }

    private static string CreateQuestionKey(string question) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(question)));
}
