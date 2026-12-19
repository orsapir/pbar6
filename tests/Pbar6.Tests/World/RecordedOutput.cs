using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Tests.World;

public sealed class RecordedOutput : ICommandOutput
{
    private readonly List<string> lines = [];

    public IReadOnlyList<string> Lines => lines;

    public void Show(string text) => lines.Add(text);
}
