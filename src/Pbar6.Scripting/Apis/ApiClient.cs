using System.Net;
using System.Text;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Apis;

public sealed class ApiClient(string name, HttpClient http, int mostParallelCalls, int? maxCallsPerSecond)
{
    private readonly SemaphoreSlim freeCalls = new(mostParallelCalls);
    private readonly SpeedLimiter speedLimiter = new(maxCallsPerSecond);

    public string Name => name;

    public async Task<ApiAnswer> Post(string path, string question, CancellationToken cancellation)
    {
        using var content = new StringContent(question, Encoding.UTF8, "application/json");
        var (status, body) = await Call(() => http.PostAsync(path.TrimStart('/'), content, cancellation), cancellation);
        return IsSuccess(status) ? new ApiAnswer(body, null) : new ApiAnswer(null, DescribeRefusal(status, body));
    }

    public async Task<JsonObject?> Get(string path, CancellationToken cancellation)
    {
        var (status, body) = await Call(() => http.GetAsync(path.TrimStart('/'), cancellation), cancellation);
        if (status == HttpStatusCode.NotFound) return null;
        return IsSuccess(status) ? (JsonObject)JsonNode.Parse(body)! : throw new InvalidOperationException(DescribeRefusal(status, body));
    }

    private async Task<(HttpStatusCode Status, string Body)> Call(Func<Task<HttpResponseMessage>> send, CancellationToken cancellation)
    {
        await freeCalls.WaitAsync(cancellation);
        try
        {
            await speedLimiter.WaitFor(1, cancellation);
            using var response = await send();
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout or >= HttpStatusCode.InternalServerError)
                throw new TransientProblemException($"The API {name} is busy or failing ({(int)response.StatusCode}).");
            return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
        }
        finally
        {
            freeCalls.Release();
        }
    }

    private string DescribeRefusal(HttpStatusCode status, string body) => $"the API {name} refused it ({(int)status}): {body}";

    private static bool IsSuccess(HttpStatusCode status) => (int)status is >= 200 and < 300;
}
