namespace Pbar6.Web.Commands;

public sealed record CommandForm(string Name, string Title, string About, CommandEffect Effect, IReadOnlyList<CommandInput> Inputs)
{
    public bool CantBeUndone { get; init; }

    public bool KeepsWorking { get; init; }

    public CommandEffect FindEffect(CommandInputs inputs) => Inputs.Where(input => input.Effect is not null && inputs.Has(input.Name)).Select(input => input.Effect!.Value).Append(Effect).Max();
}
