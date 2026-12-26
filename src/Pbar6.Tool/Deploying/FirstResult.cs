using System.Diagnostics;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Deploying.Outside;

namespace Pbar6.Tool.Deploying;

public sealed class FirstResult(ICluster cluster, ICommandOutput output, TimeSpan pause)
{
    private const int LooksAtLog = 10;
    private const int MostLooks = 45;
    private const int LinesOfLog = 40;

    public async Task<int> Wait(string job, CancellationToken cancellation)
    {
        var (running, obstacle) = (0, (string?)null);
        for (var look = 1; look <= MostLooks && running < LooksAtLog; look++)
        {
            await Task.Delay(pause, cancellation);
            var pods = await cluster.ReadPods(job, cancellation);
            if (pods.FirstOrDefault(pod => pod.ExitCode is not null) is { } ended) return await ShowEnd(ended, cancellation);
            if (pods.Any(pod => pod.IsRunning)) running++;
            obstacle = pods.Count == 0 ? "" : pods.Select(pod => pod.Obstacle).FirstOrDefault(text => text is not null);
            if (running == LooksAtLog) await ShowLog(pods.First(pod => pod.IsRunning), cancellation);
        }
        if (running > 0) output.Show("It works in OpenShift now, and does not need this computer any more.");
        else if (obstacle is null) output.Show("OpenShift is still fetching the image. It starts by itself.");
        else await GiveUp(job, obstacle, cancellation);
        return ExitCode.Success;
    }

    private async Task<int> ShowEnd(PodState pod, CancellationToken cancellation)
    {
        await ShowLog(pod, cancellation);
        output.Show(pod.ExitCode switch
        {
            ExitCode.Success => "It is done.",
            ExitCode.NeedsDecision => "It is done, and found something that a person decides. The log above says what.",
            ExitCode.Stopped => "Somebody stopped it.",
            ExitCode.Refused => "It started nothing. The log above says why.",
            _ => "It ended with a problem, see the log above. OpenShift starts it again by itself. When the reason stays, remove it.",
        });
        return pod.ExitCode!.Value;
    }

    private async Task ShowLog(PodState pod, CancellationToken cancellation) => output.Show($"The log of {pod.Name}:\n{await cluster.ReadLog(pod.Name, LinesOfLog, cancellation)}\n");

    private async Task GiveUp(string job, string obstacle, CancellationToken cancellation)
    {
        var reason = obstacle.Length > 0 ? obstacle : await cluster.FindTrouble(job, cancellation);
        await cluster.Remove(job, cancellation);
        throw new UserDecisionNeededException($"""
            OpenShift could not start it, so pbar removed it again. Nothing was changed. This is the reason that OpenShift gives:
            {(reason.Length > 0 ? reason : "none. Look with 'oc get events'")}
            .claude/skills/set-up-company/stages/6-openshift.md explains the usual reasons.
            """);
    }
}
