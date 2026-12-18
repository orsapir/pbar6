namespace Pbar6.Scripting.Commands.Choosing;

public interface ICommand
{
    Task<int> Execute(CancellationToken cancellation);
}
