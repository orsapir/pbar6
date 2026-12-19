using Pbar6.Core.Problems;
using Pbar6.Tool.Repository;
using Pbar6.Web.Commands.Catalog;
using Pbar6.Web.Commands;
using Pbar6.Web.Hosting;
using Pbar6.Web.Jobs.Contracts;
using Pbar6.Web.Places;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Jobs.Running;

public sealed class JobPlanner(CommandCatalog commands, ScriptLibrary scripts, ScriptCatalog catalog, PlaceCatalog places, RepositoryFolder repository, WebSettings settings)
{
    private const string Playground = "playground";

    private static readonly string PlaygroundProject = Path.Combine("src", "Pbar6.LaptopServer", "Pbar6.LaptopServer.csproj");

    public JobProgram Plan(JobRequest request, string person)
    {
        var script = request.Script is { } name ? scripts.Read(name) : null;
        var form = commands.Find(script?.Kind, request.Command);
        var inputs = new CommandInputs(WithName(form, request.Inputs, person));
        EnsureAllowed(form, inputs, request);
        var words = inputs.ToWords(form);
        if (form.Name == Playground && script is null) return new JobProgram(Path.Combine(repository.Path, PlaygroundProject), words, request.Place);
        return script is null
            ? new JobProgram(null, [form.Name, .. words], request.Place)
            : new JobProgram(catalog.Get(script.Name).ProjectPath, [form.Name, .. words, .. DescribeVariant(script, request.Variant)], request.Place);
    }

    public IReadOnlyList<(JobRequest Request, JobProgram Program)> PlanSafeSteps(StepsRequest steps, string person)
    {
        var isProduction = places.IsProduction(steps.Place);
        return commands.Workflows[scripts.Read(steps.Script).Kind]
            .Where(step => step.IsSafe && (step.IsPossibleInProduction || !isProduction))
            .Select(step => new JobRequest(steps.Place, steps.Script, steps.Variant, step.Command, step.Inputs, null))
            .Select(request => (request, Plan(request, person)))
            .ToList();
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>>? WithName(CommandForm form, IReadOnlyDictionary<string, IReadOnlyList<string>>? inputs, string person) => form.Inputs.Any(input => input.Name == CommonInputs.By.Name)
        ? new Dictionary<string, IReadOnlyList<string>>(inputs ?? new Dictionary<string, IReadOnlyList<string>>()) { [CommonInputs.By.Name] = [person] }
        : inputs;

    private void EnsureAllowed(CommandForm form, CommandInputs inputs, JobRequest request)
    {
        var isProduction = places.IsProduction(request.Place);
        var effect = form.FindEffect(inputs);
        if (effect == CommandEffect.Files && settings.IsDeployed) throw new UserDecisionNeededException($"'{form.Title}' writes files, so it only works on the computer of a developer.");
        if (isProduction && effect >= CommandEffect.OwnTables && !settings.MayChangeProduction) throw new UserDecisionNeededException($"This UI may only look at {request.Place}, because it is production. Whoever deploys the UI can allow changes there.");
        var needsConfirmation = form.CantBeUndone || (isProduction && effect == CommandEffect.YourData);
        if (needsConfirmation && request.Confirmation != request.Place) throw new UserDecisionNeededException($"Type the name of the place to confirm: {request.Place}");
    }

    private static IEnumerable<string> DescribeVariant(ScriptView script, string? variant)
    {
        if (string.IsNullOrEmpty(variant)) return [];
        return script.Variants.Contains(variant) ? ["--variant", variant] : throw new UserDecisionNeededException($"{script.Name} has no variant '{variant}'.");
    }
}
