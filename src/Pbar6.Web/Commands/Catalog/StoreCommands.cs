namespace Pbar6.Web.Commands.Catalog;

public static class StoreCommands
{
    public static IReadOnlyList<CommandForm> All { get; } =
    [
        new("capture", "Copy messages", "Copies every new Kafka message into the table, until you stop it.", CommandEffect.OwnTables, [new("once", "Stop when all messages of now are copied", InputKind.Switch)]) { KeepsWorking = true },
        new("status", "Show status", "Shows how many messages are stored, waiting or lost.", CommandEffect.Nothing, []),
        CommonInputs.Fields,
    ];
}
