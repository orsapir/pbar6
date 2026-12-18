using System.ComponentModel;

namespace Pbar6.Scripting.Configuration;

public sealed record LoggingSettings
{
    public const string PlainFormat = "plain";
    public const string JsonFormat = "json";

    [Description("plain for people, json for a log system such as Elasticsearch or Splunk")]
    public string Format { get; init; } = PlainFormat;

    [Description("The least important message that is written: Debug, Information, Warning or Error")]
    public string Level { get; init; } = "Information";
}
