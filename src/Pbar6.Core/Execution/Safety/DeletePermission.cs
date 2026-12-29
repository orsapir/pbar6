namespace Pbar6.Core.Execution.Safety;

public static class DeletePermission
{
    public const string Option = "may-delete";

    public static string ExplainLeftover(string target, bool isGoneFromSource) =>
        $"only this run added it to {target}, and {(isGoneFromSource ? "its source was deleted after that" : "the script does not want it any more")}. pbar never deletes by itself. 'accept' leaves it there, 'retry --{Option}' deletes it";
}
