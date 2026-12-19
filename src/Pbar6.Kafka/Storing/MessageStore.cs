using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Storing.Capturing;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Previewing;
using Pbar6.Scripting.Hosting;
using Pbar6.Sql.Access;

namespace Pbar6.Kafka.Storing;

public sealed class MessageStore(string topic)
{
    public static MessageStore Of(string topic) => new(topic);

    public Task<int> Run(string[] arguments) => CommandHost.Run(arguments, Register);

    private void Register(IServiceCollection services)
    {
        services.AddSingleton(Connect);
        services.AddSingleton<Backoff>();
        services.AddSingleton<RetryPolicy>();
        services.AddSingleton(new UsedData([]));
        services.AddSingleton<FieldInspector>();
        services.AddCommand<FieldsCommand>();
        services.AddCommand<CaptureCommand>();
        services.AddCommand<StoreStatusCommand>();
    }

    private MessageCapture Connect(IServiceProvider provider)
    {
        var connections = provider.GetRequiredService<PlatformConnections>();
        var settings = connections.FindTopic(topic);
        var store = settings.Store ?? throw new UserDecisionNeededException($"The topic '{topic}' has no 'store' in the settings, which says where its messages are kept.");
        return new MessageCapture(connections.Connect<KafkaCluster>(settings.DataSource), settings, new MessageLog(connections.Connect<SqlDatabase>(store.DataSource), store.Table), provider.GetRequiredService<RetryPolicy>(), provider.GetRequiredService<ILogger<MessageCapture>>());
    }
}
