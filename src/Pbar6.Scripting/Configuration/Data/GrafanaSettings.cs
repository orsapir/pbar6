using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record GrafanaSettings
{
    [Description("User name for Grafana")]
    public string? Username { get; init; }

    [Description("A file that holds the password for Grafana")]
    public string? PasswordFile { get; init; }

    [Description("A file that holds a Grafana token, instead of a user name and password")]
    public string? TokenFile { get; init; }
}
