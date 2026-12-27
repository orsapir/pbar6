using System.ComponentModel;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record DataSourceSettings
{
    private const int DefaultParallelCalls = 10;

    [Description("The kind of data source, such as oracle, elasticsearch, api, files or sqlite. 'pbar sources --types' lists all")]
    public required string Type { get; init; }

    [Description("Address or connection text. Use it only when it holds no password")]
    public string? Connection { get; init; }

    [Description("A file that holds the address or connection text. In OpenShift it is a mounted secret")]
    public string? SecretFile { get; init; }

    [Description("True when scripts may only read here, such as the other production that data is copied from")]
    public bool ReadOnly { get; init; }

    [Description("User name, when the password is in its own file")]
    public string? Username { get; init; }

    [Description("A file that holds the password")]
    public string? PasswordFile { get; init; }

    [Description("Most calls to an API at the same moment")]
    public int? MaxParallelCalls { get; init; }

    [Description("Most calls to an API in one second, from each process")]
    public int? MaxCallsPerSecond { get; init; }

    [Description("Grafana panels that slow a run down when this data source is busy")]
    public LoadSettings? Load { get; init; }

    [Description("Extra settings that only this type of data source understands")]
    public IReadOnlyDictionary<string, string> Options { get; init; } = new Dictionary<string, string>();

    public int ParallelCalls() => MaxParallelCalls ?? DefaultParallelCalls;

    public string ReadConnectionText() =>
        SecretFile is not null ? ReadSecret(SecretFile)
        : Connection ?? throw new UserDecisionNeededException($"A data source of type {Type} needs 'connection' or 'secretFile'.");

    public string? ReadPassword() => PasswordFile is null ? null : ReadSecret(PasswordFile);

    private string ReadSecret(string file)
    {
        try
        {
            return File.ReadAllText(file).Trim();
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new UserDecisionNeededException($"{(File.Exists(file) ? "This file can't be opened" : "This file is missing")}: {Path.GetFullPath(file)}\nA data source of type {Type} reads its login or address from it. See 'secretFile' and 'passwordFile' in the settings of the place.");
        }
    }
}
