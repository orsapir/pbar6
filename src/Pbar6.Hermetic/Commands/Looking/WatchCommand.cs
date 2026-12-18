using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution.Safety;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class WatchCommand(Chain chain, HermeticSchema schema, ChainInspector inspector, SummaryPrinter printer, CommandArguments arguments, ILogger<WatchCommand> logger) : INamedCommand
{
    private const int DefaultMinutes = 5;

    public static string Name => "watch";

    public static string Description => "Compares again and again. Options: --minutes";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var interval = TimeSpan.FromMinutes(arguments.FindNumber("minutes") ?? DefaultMinutes);
        await schema.EnsureCreated(cancellation);
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                printer.Print(await inspector.Inspect(cancellation));
            }
            catch (Exception problem) when (RetryPolicy.IsTransient(problem))
            {
                logger.LogError("{Chain} was NOT CHECKED: {Problem}", chain.Name, problem.Message);
            }
            await Task.Delay(interval, cancellation);
        }
        return ExitCode.Success;
    }
}
