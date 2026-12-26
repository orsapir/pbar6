using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Execution;
using Pbar6.Hermetic.Alerting;
using Pbar6.Hermetic.Building;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Checking.Confirming;
using Pbar6.Hermetic.Commands.Judging;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Hermetic.Storage;
using Pbar6.Hermetic.Storage.InProcess;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Previewing;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Hosting;
using Pbar6.Scripting.Variants;
using Pbar6.Sql.Storage;

namespace Pbar6.Hermetic.Commands;

public static class HermeticServices
{
    public static IServiceCollection AddChain<TCommon>(this IServiceCollection services, ChainDefinition<TCommon> definition) where TCommon : class
    {
        services.AddTaskStorage();
        services.AddSingleton(provider => Connect(definition, provider));
        services.AddSingleton(provider => new HermeticSchema(provider.GetRequiredService<TaskDatabase>().Database));
        services.AddSingleton<IDifferenceLog>(provider => provider.GetRequiredService<Chain>().SavesDifferences ? new SqlDifferenceLog(provider.GetRequiredService<TaskDatabase>().Database) : new LatestDifferences(provider.GetRequiredService<IDifferenceRules>()));
        services.AddSingleton<IDifferenceRules>(provider => new SqlDifferenceRules(provider.GetRequiredService<TaskDatabase>().Database));
        services.AddSingleton<IFormatMemory>(provider => new SqlFormatMemory(provider.GetRequiredService<TaskDatabase>().Database));
        services.AddSingleton<IReportedDifferences>(provider => provider.GetRequiredService<Chain>().SavesDifferences ? new SqlReportedDifferences(provider.GetRequiredService<TaskDatabase>().Database) : new ReportedByThisProcess());
        services.AddSingleton<SecondLook>();
        services.AddSingleton(provider => new CheckScope(provider.GetRequiredService<Chain>(), provider.GetRequiredService<CommandArguments>(), provider.GetRequiredService<ExecutionSettings>(), TimeProvider.System));
        services.AddSingleton(provider => new ChainInspector(provider.GetRequiredService<Chain>(), provider.GetRequiredService<IDifferenceLog>(), provider.GetRequiredService<IFormatMemory>(), provider.GetRequiredService<SecondLook>(), provider.GetRequiredService<CheckScope>().Choose));
        services.AddSingleton<DifferenceAlerts>();
        services.AddSingleton<AlertingCheck>();
        services.AddSingleton<OpenGroups>();
        services.AddSingleton<SummaryPrinter>();
        services.AddSingleton(provider => new UsedData(provider.GetRequiredService<Chain>().Links.Select(link => link.Use).OfType<DataUse>().ToList()));
        services.AddSingleton<FieldInspector>();
        services.AddCommand<FieldsCommand>();
        services.AddCommand<CheckCommand>();
        services.AddCommand<WatchCommand>();
        services.AddCommand<DiffsCommand>();
        services.AddCommand<TraceCommand>();
        services.AddCommand<ProposeCommand>();
        return services.AddCommand<ApproveCommand>();
    }

    private static Chain Connect<TCommon>(ChainDefinition<TCommon> definition, IServiceProvider provider) where TCommon : class
    {
        var variant = provider.GetRequiredService<VariantChoice>();
        var chain = definition.Connect(provider.GetRequiredService<PlatformConnections>());
        provider.GetRequiredService<SourceNames>().EnsureAllUsed();
        return variant.Name is null ? chain : chain with { Name = $"{chain.Name}@{variant.Name}" };
    }
}
