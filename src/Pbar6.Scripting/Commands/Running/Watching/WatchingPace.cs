namespace Pbar6.Scripting.Commands.Running.Watching;

public sealed record WatchingPace(TimeSpan Interval, TimeSpan LongestWaitForPods)
{
    public static readonly WatchingPace Usual = new(TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(2));
}
