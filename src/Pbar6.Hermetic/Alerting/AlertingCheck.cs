using Pbar6.Core.Execution.Safety;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Hermetic.Storage.Tables;

namespace Pbar6.Hermetic.Alerting;

public sealed class AlertingCheck(Chain chain, HermeticSchema schema, ChainInspector inspector, SummaryPrinter printer, DifferenceAlerts alerts)
{
    public async Task<CheckSummary?> Run(CancellationToken cancellation)
    {
        try
        {
            await schema.EnsureReady(cancellation);
            var summary = await inspector.Inspect(cancellation);
            printer.Print(summary);
            if (summary.ComparedNothing)
            {
                alerts.ReportFailure(chain.Name, "No source has a record.");
                return null;
            }
            await alerts.Report(summary, cancellation);
            return summary;
        }
        catch (Exception problem) when (RetryPolicy.IsTransient(problem))
        {
            alerts.ReportFailure(chain.Name, problem.Message);
            return null;
        }
    }
}
