namespace Pbar6.Grafana;

public sealed record DashboardLink(Uri Server, string DashboardId, IReadOnlyDictionary<string, string> Variables)
{
    private const string DashboardPart = "/d/";
    private const string VariablePrefix = "var-";

    public static DashboardLink Parse(string link)
    {
        var address = new Uri(link);
        var start = address.AbsolutePath.IndexOf(DashboardPart, StringComparison.Ordinal);
        if (start < 0) throw new FormatException($"'{link}' is not a link to a Grafana dashboard. It must contain {DashboardPart}");
        var dashboardId = address.AbsolutePath[(start + DashboardPart.Length)..].Split('/')[0];
        var variables = address.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Where(pair => pair.Length == 2 && pair[0].StartsWith(VariablePrefix, StringComparison.Ordinal))
            .GroupBy(pair => pair[0][VariablePrefix.Length..])
            .ToDictionary(group => group.Key, group => Uri.UnescapeDataString(group.First()[1]));
        return new DashboardLink(new Uri(address.GetLeftPart(UriPartial.Authority) + address.AbsolutePath[..start] + "/"), dashboardId, variables);
    }

    public string FillIn(string text) => Variables.Aggregate(text, (filled, variable) => filled
        .Replace($"${{{variable.Key}}}", variable.Value)
        .Replace($"[[{variable.Key}]]", variable.Value)
        .Replace($"${variable.Key}", variable.Value));
}
