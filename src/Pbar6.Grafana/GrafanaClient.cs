using System.Text;

namespace Pbar6.Grafana;

public sealed class GrafanaClient(HttpClient http, DashboardLink link)
{
    private const string QueryPeriod = "now-5m";

    public async Task<IReadOnlyList<GrafanaPanel>> ReadPanels(CancellationToken cancellation)
    {
        using var response = await http.GetAsync($"api/dashboards/uid/{link.DashboardId}", cancellation);
        response.EnsureSuccessStatusCode();
        var dashboard = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellation))!["dashboard"]!;
        return ListPanels(dashboard["panels"]).ToList();
    }

    public async Task<double?> ReadNewestValue(GrafanaPanel panel, CancellationToken cancellation)
    {
        var request = new JsonObject { ["from"] = QueryPeriod, ["to"] = "now", ["queries"] = JsonNode.Parse(link.FillIn(panel.Queries.ToJsonString())) };
        using var content = new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json");
        using var response = await http.PostAsync("api/ds/query", content, cancellation);
        response.EnsureSuccessStatusCode();
        return FindNewestValues(JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellation))!).DefaultIfEmpty().Max();
    }

    private static IEnumerable<GrafanaPanel> ListPanels(JsonNode? panels)
    {
        foreach (var panel in panels?.AsArray() ?? [])
        {
            foreach (var nested in ListPanels(panel!["panels"])) yield return nested;
            if (panel["targets"] is JsonArray { Count: > 0 } targets) yield return new GrafanaPanel(panel["title"]?.GetValue<string>() ?? "", WithDatasource(targets, panel["datasource"]));
        }
    }

    private static JsonArray WithDatasource(JsonArray targets, JsonNode? datasource)
    {
        var queries = (JsonArray)targets.DeepClone();
        foreach (var query in queries.OfType<JsonObject>().Where(query => query["datasource"] is null)) query["datasource"] = datasource?.DeepClone();
        return queries;
    }

    private static IEnumerable<double?> FindNewestValues(JsonNode response) =>
        from result in response["results"]!.AsObject()
        from frame in result.Value!["frames"]?.AsArray() ?? []
        from column in frame!["data"]!["values"]!.AsArray().Skip(1)
        let newest = column!.AsArray().LastOrDefault(value => value is not null)
        where newest is not null
        select (double?)newest.GetValue<double>();
}
