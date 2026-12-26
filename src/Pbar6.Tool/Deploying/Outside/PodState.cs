namespace Pbar6.Tool.Deploying.Outside;

public sealed record PodState(string Name, bool IsRunning, int? ExitCode, string? Obstacle)
{
    private static readonly string[] Normal = ["ContainerCreating", "PodInitializing"];

    public static PodState Read(JsonObject pod)
    {
        var state = pod["status"]?["containerStatuses"]?[0]?["state"];
        var ended = state?["terminated"] ?? pod["status"]?["containerStatuses"]?[0]?["lastState"]?["terminated"];
        return new PodState(pod["metadata"]!["name"]!.GetValue<string>(), state?["running"] is not null, ended?["exitCode"]?.GetValue<int>(), FindObstacle(pod, state?["waiting"]));
    }

    private static string? FindObstacle(JsonObject pod, JsonNode? waiting)
    {
        if (waiting?["reason"]?.GetValue<string>() is { } reason) return Normal.Contains(reason) ? null : $"{reason}: {waiting["message"]?.GetValue<string>()}".TrimEnd(' ', ':');
        var unplaced = pod["status"]?["conditions"]?.AsArray().FirstOrDefault(condition => condition!["type"]!.GetValue<string>() == "PodScheduled" && condition["status"]!.GetValue<string>() == "False");
        return unplaced is null ? null : $"No place for this pod: {unplaced["message"]?.GetValue<string>()}";
    }
}
