using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Deploying.Outside;

namespace Pbar6.Tool.Deploying;

public sealed class FirstResult(ICluster cluster, ICommandOutput output, TimeSpan pause)
{
    private const int LooksWhileItRuns = 10;
    private const int MostLooks = 45;
    private const int FirstLines = 60;
    private const int LastLines = 40;

    public async Task<(int ExitCode, bool IsOver)> Wait(string job, CancellationToken cancellation)
    {
        var (running, obstacle) = (0, (string?)null);
        for (var look = 1; look <= MostLooks && running < LooksWhileItRuns; look++)
        {
            await Task.Delay(pause, cancellation);
            var pods = await cluster.ReadPods(job, cancellation);
            if (pods.FirstOrDefault(pod => pod.ExitCode is not null) is { } ended) return await ShowEnd(ended, cancellation);
            if (pods.Any(pod => pod.IsRunning)) running++;
            obstacle = pods.Count == 0 ? "" : pods.Select(pod => pod.Obstacle).FirstOrDefault(text => text is not null);
            if (running == LooksWhileItRuns) await ShowLog(pods.First(pod => pod.IsRunning), cancellation);
        }
        if (running > 0) output.Show("It works in OpenShift now, and does not need this computer any more.");
        else if (obstacle is null) output.Show("OpenShift is still fetching the image. It starts by itself.");
        else await GiveUp(job, obstacle, cancellation);
        return (ExitCode.Success, false);
    }

    private async Task<(int ExitCode, bool IsOver)> ShowEnd(PodState pod, CancellationToken cancellation)
    {
        await ShowLog(pod, cancellation);
        var (meaning, isOver) = pod.ExitCode switch
        {
            ExitCode.Success => ("It is done.", true),
            ExitCode.NeedsDecision => ("It is done, and found something that a person decides. The log above says what.", true),
            ExitCode.Stopped => ("Somebody stopped it.", true),
            ExitCode.Refused => ("It started nothing. The log above says why.", true),
            _ => ("It ended with a problem, see the log above. OpenShift starts it again by itself. When the reason stays, remove it.", false),
        };
        output.Show(meaning);
        return (pod.ExitCode!.Value, isOver);
    }

    private async Task ShowLog(PodState pod, CancellationToken cancellation)
    {
        var lines = (await cluster.ReadLog(pod.Name, cancellation)).Split('\n');
        var hidden = lines.Length - FirstLines - LastLines;
        output.Show($"The log of {pod.Name}:\n{string.Join('\n', hidden <= 0 ? lines : [.. lines.Take(FirstLines), $"... {hidden:N0} more lines ...", .. lines.TakeLast(LastLines)])}\n");
    }

    private async Task GiveUp(string job, string obstacle, CancellationToken cancellation)
    {
        var reason = obstacle.Length > 0 ? obstacle : await cluster.FindTrouble(job, cancellation);
        var isPaused = await cluster.TryPause(job, cancellation);
        throw new UserDecisionNeededException($"""
            OpenShift could not start it. Nothing was changed. This is the reason that OpenShift gives:
            {(reason.Length > 0 ? reason : "none. Look with 'oc get events'")}
            {(isPaused ? "pbar paused the job, so it does not start later by surprise. It is still there, because pbar never deletes by itself." : "The job is still there, and can start later by surprise, because this cluster can't pause it.")} To delete it: oc delete job {job}
            .claude/skills/set-up-company/stages/6-openshift.md explains the usual reasons.
            """);
    }
}
