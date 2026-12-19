using Pbar6.Core.Execution.Load;

namespace Pbar6.Tests.World.Helpers;

public sealed class SwitchableLoad : ILoadSignal, ILoadSignals
{
    private volatile LoadLevel level = LoadLevel.Calm;

    public string Name => "a database with a switch";

    public void ChangeTo(LoadLevel newLevel) => level = newLevel;

    public Task<LoadLevel> Read(CancellationToken cancellation) => Task.FromResult(level);

    public IReadOnlyList<ILoadSignal> FindAll() => [this];
}
