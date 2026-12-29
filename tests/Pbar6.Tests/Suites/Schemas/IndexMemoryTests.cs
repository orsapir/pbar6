using System.Net;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.Suites.Schemas;

public static class IndexMemoryTests
{
    private const string Alias = "read-orders";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the names of the indices are asked once for many batches, and again when a new task begins", NamesAreAskedAgain),
        new("an answer from before a new task begins is not believed, however late it comes", LateAnswerIsNotBelieved),
    ];

    private static async Task NamesAreAskedAgain()
    {
        var server = new Server();
        var reader = Connect(server);
        foreach (var expected in new[] { "orders-1", "orders-1", "orders-1" }) Expect.Equal(expected, await Read(reader), "index of the same task");
        reader.Forget();
        foreach (var expected in new[] { "orders-2", "orders-2" }) Expect.Equal(expected, await Read(reader), "index of the next task");
        Expect.Equal(2, server.Questions, "questions to the server");
    }

    private static async Task LateAnswerIsNotBelieved()
    {
        var server = new Server();
        var reader = Connect(server);
        var gate = new TaskCompletionSource();
        server.Gate = gate.Task;
        var late = reader.ReadNow(CancellationToken.None);
        server.Gate = Task.CompletedTask;
        reader.Forget();
        var before = await Read(reader);
        gate.SetResult();
        Expect.Equal("orders-1", (await late).Readable.Single(), "the late answer");
        Expect.Equal(("orders-2", "orders-2"), (before, await Read(reader)), "indices of the new task, before and after the late answer");
    }

    private static async Task<string> Read(IndexFamilyReader reader) => (await reader.FindIndices(CancellationToken.None)).Single();

    private static IndexFamilyReader Connect(Server server) => new(new ElasticsearchClient(new HttpClient(server) { BaseAddress = new Uri("http://search/") }), Alias, new IndexNaming([]));

    private sealed class Server : HttpMessageHandler
    {
        private int questions;

        public int Questions => questions;

        public Task Gate { get; set; } = Task.CompletedTask;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var number = Interlocked.Increment(ref questions);
            await Gate;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($$$"""{ "orders-{{{number}}}": { "aliases": { "{{{Alias}}}": {} } } }""") };
        }
    }
}
