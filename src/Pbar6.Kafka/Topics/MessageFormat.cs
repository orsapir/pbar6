using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Documents;

namespace Pbar6.Kafka.Topics;

public static class MessageFormat
{
    public static ITargetValueFormat Create(string fieldNames) => new ElasticsearchValueFormat(new JsonSerializerOptions(ElasticsearchValueFormat.Default.SerializerOptions)
    {
        PropertyNamingPolicy = fieldNames switch
        {
            "camelCase" => JsonNamingPolicy.CamelCase,
            "snake_case" => JsonNamingPolicy.SnakeCaseLower,
            "PascalCase" => new NamesAsWritten(),
            _ => throw new UserDecisionNeededException($"'fieldNames' is {fieldNames}, but it can only be camelCase, snake_case or PascalCase."),
        },
    });

    private sealed class NamesAsWritten : JsonNamingPolicy
    {
        public override string ConvertName(string name) => name;
    }
}
