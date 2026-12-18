using System.Net.Http.Headers;
using System.Text;
using Pbar6.Core.Execution.Load;
using Pbar6.Grafana;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.Connecting;

public sealed class GrafanaConnector(PlatformSettings settings)
{
    public ILoadSignal CreateSignal(string dataSource, LoadSettings load) => new GrafanaLoadSignal(dataSource, Connect(load.Dashboard), ListLimits(load));

    public GrafanaClient Connect(string dashboard)
    {
        var link = DashboardLink.Parse(dashboard);
        var http = new HttpClient { BaseAddress = link.Server };
        http.DefaultRequestHeaders.Authorization = CreateAuthorization(settings.Grafana);
        return new GrafanaClient(http, link);
    }

    private static AuthenticationHeaderValue? CreateAuthorization(GrafanaSettings? login)
    {
        if (login?.TokenFile is not null) return new AuthenticationHeaderValue("Bearer", File.ReadAllText(login.TokenFile).Trim());
        if (login?.Username is null || login.PasswordFile is null) return null;
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{login.Username}:{File.ReadAllText(login.PasswordFile).Trim()}")));
    }

    private static IReadOnlyList<PanelLimit> ListLimits(LoadSettings load) =>
        load.SlowDown.Keys.Union(load.Stop.Keys)
            .Select(panel => new PanelLimit(panel, FindLimit(load.SlowDown, panel), FindLimit(load.Stop, panel)))
            .ToList();

    private static double? FindLimit(IReadOnlyDictionary<string, double> limits, string panel) => limits.TryGetValue(panel, out var limit) ? limit : null;
}
