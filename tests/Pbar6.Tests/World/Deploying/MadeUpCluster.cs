using System.Text.Json.Nodes;
using Pbar6.Tool.Deploying.Outside;
using Pbar6.Tool.Repository;

namespace Pbar6.Tests.World.Deploying;

public sealed class MadeUpCluster : ICluster, IScriptImages
{
    public const string Image = "registry.test/team/pbar6/fill-country:0123456789ab";

    public IReadOnlyList<string> MissingSecrets { get; init; } = [];

    public IReadOnlyList<PodState> Pods { get; init; } = [];

    public string Trouble { get; init; } = "";

    public string Log { get; init; } = "";

    public List<JsonObject> Created { get; } = [];

    public List<string> Paused { get; } = [];

    public bool CanPause { get; init; } = true;

    public bool? MustBeMerged { get; private set; }

    public Task EnsureMayStart(CancellationToken cancellation) => Task.CompletedTask;

    public Task<IReadOnlyList<string>> FindMissingSecrets(IReadOnlyList<string> names, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<string>>(MissingSecrets.Intersect(names).ToList());

    public Task Create(IReadOnlyList<JsonObject> resources, CancellationToken cancellation)
    {
        Created.AddRange(resources);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PodState>> ReadPods(string job, CancellationToken cancellation) => Task.FromResult(Pods);

    public Task<string> ReadLog(string pod, CancellationToken cancellation) => Task.FromResult(Log);

    public Task<string> FindTrouble(string job, CancellationToken cancellation) => Task.FromResult(Trouble);

    public Task<bool> TryPause(string job, CancellationToken cancellation)
    {
        Paused.Add(job);
        return Task.FromResult(CanPause);
    }

    public Task<string> Build(ScriptFolder script, bool mustBeMerged, CancellationToken cancellation)
    {
        MustBeMerged = mustBeMerged;
        return Task.FromResult(Image);
    }
}
