using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution.Load;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Watching;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;

namespace Pbar6.Kafka;

public sealed class KafkaModule : IDataSourceModule
{
    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IDataSourceType, KafkaType>();
        services.AddSingleton<ILoadSignals, ConsumerLoadSignals>();
    }
}
