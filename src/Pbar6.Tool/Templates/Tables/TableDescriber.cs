using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;
using Pbar6.Sql.Access;

namespace Pbar6.Tool.Templates.Tables;

public sealed class TableDescriber(PlatformSettings settings, DataSourceCatalog dataSources)
{
    private const int SampleRows = 200;

    public PlatformSettings Settings => settings;

    public async Task<DescribedTable> Describe(TableReferenceText reference) => new(reference, await dataSources.Connect<SqlDatabase>(reference.Connection).Query<IReadOnlyList<TableColumn>>(async session =>
    {
        var samples = await session.Read(session.Dialect.LimitRows($"select * from {reference.Table}", SampleRows), row => row.ReadNamedValues());
        if (samples.Count == 0) throw new UserDecisionNeededException($"{reference.Table} is empty, so its columns cannot be described.");
        return samples[0].Select((column, index) => new TableColumn(column.Name, ColumnTypeGuesser.Guess(samples.Select(sample => sample[index].Value).ToList()))).ToList();
    }, CancellationToken.None));
}
