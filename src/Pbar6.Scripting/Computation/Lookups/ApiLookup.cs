using System.Text.Json.Serialization.Metadata;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Scripting.Apis;

namespace Pbar6.Scripting.Computation.Lookups;

public sealed class ApiLookup(ApiClient client, string path, Type answerType) : ILookupWithMemory
{
    private const int CheapSample = 20;

    private static readonly JsonSerializerOptions AnswerFormat = new(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    public int MostSampleRecords => CheapSample;

    public DataUse Use => new($"{client.Name}{path}", FieldUsage.Reads, AnswerFormat.ListFields(answerType), null);

    public string DescribeMissing(string? key) => $"there is no question for the API {client.Name}";

    public IRowLookup RememberAnswersOf(long runId, IAnswerMemory memory) => new RememberingApiLookup(this, $"{client.Name}{path}", runId, memory);

    public async Task<IReadOnlyDictionary<string, LookupResult>> Find(IReadOnlyCollection<string> keys, CancellationToken cancellation) =>
        (await Ask(keys, cancellation)).ToDictionary(answer => answer.Key, answer => Read(answer.Value));

    public async Task<IReadOnlyDictionary<string, ApiAnswer>> Ask(IReadOnlyCollection<string> questions, CancellationToken cancellation)
    {
        var answers = await Task.WhenAll(questions.Select(async question => KeyValuePair.Create(question, await client.Post(path, question, cancellation))));
        return answers.ToDictionary();
    }

    public LookupResult Read(ApiAnswer answer) => answer.Body is null ? new LookupResult(null, answer.Refusal) : new LookupResult(JsonSerializer.Deserialize(answer.Body, answerType, AnswerFormat));
}
