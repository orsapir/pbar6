using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Records.Reading;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Choosing.Dates;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class CheckScope(Chain chain, CommandArguments arguments, ExecutionSettings settings, TimeProvider clock)
{
    private readonly CheckDates dates = new(arguments, clock);
    private bool isSizeAccepted = arguments.Has(RunSize.AcceptOption);

    public async Task<Chain> Choose(CancellationToken cancellation)
    {
        var window = dates.Choose();
        var chosen = chain.During(window);
        if (!isSizeAccepted) await EnsureNotLarge(chosen, window, cancellation);
        isSizeAccepted = true;
        return chosen;
    }

    private async Task EnsureNotLarge(Chain chosen, TimeWindow window, CancellationToken cancellation)
    {
        foreach (var link in chosen.Links)
            if (link.Listable is { } listable && await listable.CountAll(cancellation) is var records && records > settings.AskAboveRecords)
                throw RunSize.Refuse($"This comparison is LARGE: {link.Name} has {records:N0} records {RunSize.Describe(window)}. Each of them is read from every data source.", window, "compared");
    }
}
