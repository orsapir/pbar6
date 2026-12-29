using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pbar6.Core.Checking;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Steps;
using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Execution.Steps.Reading;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Execution.Workers;
using Pbar6.Core.Formats;
using Pbar6.Core.Planning;
using Pbar6.Core.Rehearsing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Execution;

public static class ExecutionServices
{
    public static IServiceCollection AddRunExecution(this IServiceCollection services)
    {
        services.TryAddSingleton<IExecutionObserver, SilentObserver>();
        services.AddSingleton<Backoff>();
        services.AddSingleton<RetryPolicy>();
        services.AddSingleton<ReadBackChecker>();
        services.AddSingleton(provider => provider.GetRequiredService<AssembledScript>().Data);
        services.AddSingleton<FieldInspector>();
        services.AddSingleton<RunOpener>();
        services.AddSingleton<Rehearsal>();
        services.AddSingleton<ReflowEngine>();
        return services.AddWorkerOfOneRun().AddPhaseSteps().AddRunCompanions();
    }

    private static IServiceCollection AddWorkerOfOneRun(this IServiceCollection services)
    {
        services.AddScoped<CurrentRun>();
        services.AddScoped(provider => provider.GetRequiredService<CurrentRun>().Info);
        services.AddScoped(provider => provider.GetRequiredService<CurrentRun>().Script);
        services.AddScoped(_ => WorkerIdentity.CreateForThisProcess());
        services.AddScoped<LeaseHolder>();
        services.AddScoped<RunSignal>();
        services.AddScoped<WorkMeter>();
        services.AddScoped(provider => new SpeedLimiter(provider.GetRequiredService<ExecutionSettings>().MaxRecordsPerSecond));
        services.AddScoped(provider => new BatchGate(provider.GetRequiredService<ExecutionSettings>().BatchesAtStart()));
        services.AddScoped<FailureBrake>();
        services.AddScoped<ChunkFeeder>();
        services.AddScoped<ChunkProcessor>();
        services.AddScoped<TargetStructures>();
        services.AddScoped<PhaseAdvancer>();
        services.AddScoped<WorkerLane>();
        services.AddScoped<Heartbeat>();
        return services.AddScoped<WorkerProcess>();
    }

    private static IServiceCollection AddPhaseSteps(this IServiceCollection services)
    {
        services.AddScoped<ChunkReader>();
        services.AddScoped<ConsistentReader>();
        services.AddScoped<OwnChanges>();
        services.AddScoped(provider => new TargetPlanner(provider.GetRequiredService<ReflowScript>(), provider.GetRequiredService<RunInfo>().MayDelete));
        services.AddScoped<ChangePlanner>();
        services.AddScoped(provider => new FormatGuard(FormatProfile.FromJson(provider.GetRequiredService<RunInfo>().FormatProfile), provider.GetRequiredService<CurrentRun>().Script.FieldsWithNewFormat));
        services.AddScoped<GuardedWriter>();
        services.AddScoped<ChangeExamples>();
        services.AddScoped<BatchWorker>();
        services.AddScoped<SecondPassChecker>();
        services.AddScoped<RepairableRecordFinder>();
        services.AddScoped<OldValueRestorer>();
        services.AddScoped<IPhaseStep, WorkStep>();
        services.AddScoped<IPhaseStep, SecondPassStep>();
        services.AddScoped<IPhaseStep, SweepStep>();
        services.AddScoped<IPhaseStep, UndoStep>();
        return services.AddScoped<PhaseSteps>();
    }

    private static IServiceCollection AddRunCompanions(this IServiceCollection services)
    {
        services.AddScoped<IProcessorMeter, ProcessorMeter>();
        services.AddScoped(provider => new ParallelismClimber(provider.GetRequiredService<ExecutionSettings>().BatchesAtStart(), provider.GetRequiredService<ExecutionSettings>().BatchesThatFitInMemory()));
        services.AddScoped(provider => new SpeedGovernor(provider.GetRequiredService<ExecutionSettings>().MaxRecordsPerSecond ?? int.MaxValue));
        services.AddScoped<IRunCompanion, ParallelismTuner>();
        return services.AddScoped<IRunCompanion, LoadFollower>();
    }
}
