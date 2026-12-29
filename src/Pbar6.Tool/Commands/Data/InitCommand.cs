using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.OwnTables;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Tool.Commands.Data;

public sealed class InitCommand(PlatformSettings settings, DataSourceCatalog dataSources, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const string CreateOption = "create";
    private const string OnlyOption = "only";

    private readonly IReadOnlyList<string> chosenTables = arguments.FindAll(OnlyOption);

    public static string Name => "init";

    public static string Description => "Shows which own tables pbar6 needs and creates nothing. Options: --create creates them, --only TABLE takes just this one, --sql FILE writes the statements for your database team";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => arguments.Has(CreateOption);

    public static bool ChangesOnlyOwnTables(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var needed = Modules.FindAll<IOwnTablesModule>().SelectMany(module => module.Describe(settings, dataSources)).GroupBy(tables => tables.DataSource, tables => tables.Set).ToList();
        EnsureKnown(needed.SelectMany(sets => sets).SelectMany(set => set.Tables));
        var missing = new List<(string DataSource, MissingPart Part)>();
        foreach (var sets in needed) missing.AddRange((await Inspect(sets.Key, sets.ToList(), cancellation)).Select(part => (sets.Key, part)));
        if (arguments.Find("sql") is { } file) await Write(file, missing, cancellation);
        if (missing.Count == 0)
        {
            output.Show(chosenTables.Count == 0 ? "Everything that pbar6 needs is there." : $"{string.Join(" and ", chosenTables)} is there.");
            return ExitCode.Success;
        }
        if (arguments.Has(CreateOption)) return ExitCode.Success;
        output.Show("This would be created:");
        foreach (var (dataSource, part) in missing) output.Show($"  in {dataSource}: {part.Statement};");
        output.Show($"NOTHING WAS CREATED. 'pbar init --{CreateOption}' creates all of it, and '--{OnlyOption} TABLE' only this table. 'pbar init --sql FILE' writes it into a file for your database team.");
        return ExitCode.NeedsDecision;
    }

    private void EnsureKnown(IEnumerable<TableDefinition> tables)
    {
        var known = tables.Select(table => table.Name).Distinct().ToList();
        var unknown = chosenTables.Where(name => !known.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0) throw new UserDecisionNeededException($"pbar6 has no table {string.Join(", ", unknown)}. It has {string.Join(", ", known)}.");
    }

    private async Task<IReadOnlyList<MissingPart>> Inspect(string dataSource, IReadOnlyList<TableSet> sets, CancellationToken cancellation)
    {
        var missing = new List<MissingPart>();
        foreach (var set in sets) missing.AddRange((await set.FindMissing(cancellation)).Where(part => IsChosen(part.Table)));
        if (arguments.Has(CreateOption))
            foreach (var set in sets) await set.Create(cancellation, IsChosen);
        output.Show($"{dataSource}:");
        foreach (var table in sets.SelectMany(set => set.Tables).Where(table => IsChosen(table.Name)).DistinctBy(table => table.Name)) output.Show($"  {table.Name,-20} {DescribeState(table, missing),-8} {table.Purpose}");
        await WarnAboutOtherTables(dataSource, sets, cancellation);
        return missing.DistinctBy(part => part.Statement).ToList();
    }

    private bool IsChosen(string table) => chosenTables.Count == 0 || chosenTables.Contains(table, StringComparer.OrdinalIgnoreCase);

    private string DescribeState(TableDefinition table, IReadOnlyList<MissingPart> missing) =>
        missing.All(part => part.Table != table.Name) ? "there" : arguments.Has(CreateOption) ? "CREATED" : "MISSING";

    private async Task WarnAboutOtherTables(string dataSource, IReadOnlyList<TableSet> sets, CancellationToken cancellation)
    {
        var own = sets.SelectMany(set => set.Tables).Select(table => table.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var others = (await sets[0].ListAllTables(cancellation)).Count(name => !own.Contains(name));
        if (others > 0) output.Show($"  LOOK: {dataSource} has {others} other tables. When these are yours, give pbar6 a database user of its own, and name it in the settings.");
    }

    private async Task Write(string file, IReadOnlyList<(string DataSource, MissingPart Part)> missing, CancellationToken cancellation)
    {
        var parts = missing.GroupBy(entry => entry.DataSource).Select(group => $"-- in {group.Key}\n{string.Concat(group.Select(entry => $"{entry.Part.Statement};\n"))}");
        await File.WriteAllTextAsync(file, string.Join('\n', parts), cancellation);
        output.Show($"{missing.Count} statements are in {file}.");
    }
}
