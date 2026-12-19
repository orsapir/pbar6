using Confluent.Kafka;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Kafka.Connecting;

public static class ConnectionConfig
{
    public static ClientConfig Create(DataSourceSettings settings)
    {
        var config = new ClientConfig { BootstrapServers = settings.ReadConnectionText() };
        if (settings.Username is not null)
        {
            config.SecurityProtocol = SecurityProtocol.SaslSsl;
            config.SaslMechanism = SaslMechanism.ScramSha512;
            config.SaslUsername = settings.Username;
            config.SaslPassword = settings.ReadPassword();
        }
        foreach (var (option, value) in settings.Options) config.Set(option, value);
        return config;
    }
}
