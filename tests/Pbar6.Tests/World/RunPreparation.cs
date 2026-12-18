using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;

namespace Pbar6.Tests.World;

public static class RunPreparation
{
    public static async Task<RunInfo> PrepareRunWithoutFailingSample(this TaskStorage storage, TestWorld world, ReflowScript script, ReflowScript reliableScript)
    {
        await storage.Schema.EnsureCreated(CancellationToken.None);
        var run = await world.CreateEngine(reliableScript).OpenOrJoin(new RunRequest(), CancellationToken.None);
        return await world.CreateEngine(script).WorkOn(run, CancellationToken.None);
    }
}
