namespace Pbar6.Core.Execution.Tuning;

public sealed class ParallelismTuner(BatchGate gate, WorkMeter work, IProcessorMeter processor, ParallelismClimber climber, ExecutionSettings settings) : IRunCompanion
{
    public async Task Accompany(CancellationToken cancellation)
    {
        if (!settings.TunesItself) return;
        var lastRecords = work.Records;
        while (true)
        {
            await Task.Delay(settings.TuningInterval, cancellation);
            var records = work.Records;
            gate.ChangeLimit(climber.Observe((records - lastRecords) / settings.TuningInterval.TotalSeconds, processor.ReadUsageSinceLastCall()));
            lastRecords = records;
        }
    }
}
