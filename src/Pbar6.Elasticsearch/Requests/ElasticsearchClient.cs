using System.Net;
using System.Net.Http.Headers;
using Pbar6.Core.Problems;

namespace Pbar6.Elasticsearch.Requests;

public sealed class ElasticsearchClient(HttpClient http)
{
    private const string JsonType = "application/json";
    private const string BulkType = "application/x-ndjson";

    private static readonly HttpStatusCode[] BusyAnswers = [HttpStatusCode.TooManyRequests, HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable, HttpStatusCode.GatewayTimeout];

    private readonly SemaphoreSlim readingFeatures = new(1);
    private ServerFeatures? features;

    public async Task<ServerFeatures> ReadFeatures(CancellationToken cancellation)
    {
        await readingFeatures.WaitAsync(cancellation);
        try
        {
            return features ??= ServerFeatures.Read(await Get("", cancellation));
        }
        finally
        {
            readingFeatures.Release();
        }
    }

    public Task<JsonObject> Get(string path, CancellationToken cancellation) => Send(HttpMethod.Get, path, null, JsonType, cancellation);

    public Task<JsonObject> Post(string path, JsonObject body, CancellationToken cancellation) => Send(HttpMethod.Post, path, body.ToJsonString(), JsonType, cancellation);

    public Task<JsonObject> PostBulk(string body, CancellationToken cancellation) => Send(HttpMethod.Post, "_bulk", body, BulkType, cancellation);

    public Task Refresh(string index, CancellationToken cancellation) => Send(HttpMethod.Post, $"{index}/_refresh", null, JsonType, cancellation);

    private async Task<JsonObject> Send(HttpMethod method, string path, string? body, string contentType, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = new StringContent(body, new MediaTypeHeaderValue(contentType));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        if (BusyAnswers.Contains(response.StatusCode)) throw new TransientProblemException($"Elasticsearch is busy ({(int)response.StatusCode}).");
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new UserDecisionNeededException("Elasticsearch refuses this login (401). Correct the file or the secret with the password before you try again.");
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Elasticsearch refused {method} {path} ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync(cancellation)}");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
        return (JsonObject)(await JsonNode.ParseAsync(stream, cancellationToken: cancellation))!;
    }
}
