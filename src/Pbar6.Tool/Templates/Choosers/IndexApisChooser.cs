using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates.Choosers;

public sealed class IndexApisChooser : ITemplateChooser
{
    public bool Fits(CommandArguments options) => options.Find("index") is not null;

    public Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(CommandArguments options, TableDescriber describer)
    {
        var index = options.Require("index");
        describer.Settings.FindIndex(index);
        var calls = options.FindAll("ask").Select(text => text.Split('/', 2)).Select(parts => (Api: parts[0], Path: "/" + parts.ElementAtOrDefault(1))).ToList();
        foreach (var call in calls) describer.Settings.FindDataSource(call.Api);
        var answers = calls.Select(call => (Type: Names.ToPascalCase(call.Api) + "Answer", Variable: Names.ToVariable(Names.ToPascalCase(call.Api)))).ToList();

        var questions = calls.Zip(answers, (call, answer) => $"    .Ask(Api(\"{call.Api}\").Post<{answer.Type}>(\"{call.Path}\"), document => document)\n");
        var parameters = answers.Count == 0 ? "document" : $"(document, {string.Join(", ", answers.Select(answer => answer.Variable))})";
        var fields = answers.Select(answer => $"        {answer.Variable}.{Names.ToPascalCase(answer.Variable)}Result,\n");
        var program = $"return await Reflow.From(Index(\"{index}\"))\n{string.Concat(questions)}    .Update(Index(\"{index}\"), {parameters} => new\n    {{\n{string.Concat(fields)}    }})\n    .Run(args);\n";
        return Task.FromResult<IReadOnlyList<(string, string)>>([("Program.cs", program), .. answers.Select(answer => RowRecord.CreateFile(answer.Type, [new TableColumn($"{answer.Variable}_RESULT", "string")]))]);
    }
}
