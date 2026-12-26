using System.Text.RegularExpressions;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;

namespace Pbar6.Tool.Deploying.Outside;

public sealed partial class ScriptImages(RepositoryFolder repository, CommittedCode code, ICommandOutput output) : IScriptImages
{
    private const string Registry = "ContainerRegistry";
    private const string Folder = "ContainerRepository";
    private const int MostProblems = 5;

    public async Task<string> Build(ScriptFolder script, bool mustBeMerged, CancellationToken cancellation)
    {
        var tag = await code.FindCommit(script, mustBeMerged, cancellation);
        var names = JsonNode.Parse(await Dotnet("The project of the script can't be read", cancellation, "msbuild", script.ProjectPath, $"-getProperty:{Registry}", $"-getProperty:{Folder}"))!["Properties"]!;
        if (names[Registry]!.GetValue<string>() is not { Length: > 0 } registry) throw new UserDecisionNeededException("company/company.props does not say yet which registry takes the images. Do stage 5 of /set-up-company first. Nothing was started.");
        var image = $"{registry}/{names[Folder]!.GetValue<string>()}:{tag}";
        output.Show($"Building the image {image}. This takes about a minute.");
        await Dotnet("The image can't be built, or the registry does not take it. .claude/skills/set-up-company/stages/5-image.md explains the messages", cancellation, "publish", script.ProjectPath, "-t:PublishContainer", $"-p:ContainerImageTag={tag}", "--nologo", "--verbosity", "quiet");
        return image;
    }

    private async Task<string> Dotnet(string meaning, CancellationToken cancellation, params string[] arguments)
    {
        var answer = await ExternalProgram.Run(DotnetProcess.Describe(repository, arguments), null, cancellation);
        if (answer.ExitCode == 0) return answer.Output;
        var problems = BuildProblem().Matches($"{answer.Output}\n{answer.Problem}").Select(problem => problem.Groups[1].Value.Trim()).Distinct().Take(MostProblems).ToList();
        throw new UserDecisionNeededException($"{meaning}. Nothing was started.\n{(problems.Count > 0 ? string.Join('\n', problems) : $"{answer.Output}\n{answer.Problem}".Trim())}");
    }

    [GeneratedRegex(@": error (\w+: (?! *at ).+?)(?: \[[^\[\]]+proj\])?\r?$", RegexOptions.Multiline)]
    private static partial Regex BuildProblem();
}
