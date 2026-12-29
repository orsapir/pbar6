using System.Data.Common;
using System.Text.RegularExpressions;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.Configuration.Loading;

public static partial class ServerAddress
{
    private static readonly string[] PartsWithoutPassword = ["Data Source", "User Id"];
    private static readonly string[] ThisComputer = ["localhost", "127.0.0.1", "[::1]"];

    public static string? TryRead(DataSourceSettings source)
    {
        try
        {
            var text = source.ReadConnectionText();
            return DescribeWithoutPassword(text) ?? (source.SecretFile is null || ListOfServers().IsMatch(text) ? text : null);
        }
        catch (Exception problem) when (problem is UserDecisionNeededException or ArgumentException)
        {
            return null;
        }
    }

    public static bool IsOnThisComputer(string address) => ThisComputer.Any(name => address.Contains(name, StringComparison.OrdinalIgnoreCase));

    private static string? DescribeWithoutPassword(string text)
    {
        if (Uri.TryCreate(text, UriKind.Absolute, out var address) && address.Host.Length > 0)
            return address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped).TrimEnd('/').ToLowerInvariant();
        if (!text.Contains('=')) return null;
        var parts = new DbConnectionStringBuilder { ConnectionString = text };
        return string.Join(" as ", PartsWithoutPassword.Select(name => parts.TryGetValue(name, out var value) ? $"{value}".Trim().TrimStart('/').ToLowerInvariant() : "").Where(part => part.Length > 0));
    }

    [GeneratedRegex(@"^[\w.-]+:\d+(\s*,\s*[\w.-]+:\d+)*$")]
    private static partial Regex ListOfServers();
}
