using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Previewing;

namespace Pbar6.Tool.Repository;

public sealed class ScriptFields(ProjectRunner runner)
{
    private static readonly SemaphoreSlim Slots = new(Math.Clamp(Environment.ProcessorCount / 2, 1, 4));

    public async Task<IReadOnlyList<(string Script, IReadOnlyList<FieldReport> Reports)>> AskAll(IEnumerable<ScriptFolder> scripts, params string[] options) =>
        await Task.WhenAll(scripts.SelectMany(script => script.ListVariants().Select(variant => Ask(script, variant, options))));

    private async Task<(string Script, IReadOnlyList<FieldReport> Reports)> Ask(ScriptFolder script, string? variant, string[] options)
    {
        var name = variant is null ? script.Name : $"{script.Name} --variant {variant}";
        await Slots.WaitAsync();
        try
        {
            var answer = await runner.ReadAnswerFile(script.ProjectPath, file => ["fields", "--json", file, .. options, .. variant is null ? Array.Empty<string>() : ["--variant", variant]]);
            return (name, JsonSerializer.Deserialize<List<FieldReport>>(answer)!);
        }
        catch (UserDecisionNeededException problem)
        {
            return (name, [new FieldReport("", "", [], false, [problem.Message], [])]);
        }
        finally
        {
            Slots.Release();
        }
    }
}
