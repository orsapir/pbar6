using System.Net.Http.Headers;
using System.Text;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.DataSources.Types;

public static class HttpConnection
{
    public static HttpClient Create(DataSourceSettings settings)
    {
        var http = new HttpClient { BaseAddress = new Uri(settings.ReadConnectionText().TrimEnd('/') + "/") };
        if (settings.Username is not null)
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.Username}:{settings.ReadPassword()}")));
        return http;
    }
}
