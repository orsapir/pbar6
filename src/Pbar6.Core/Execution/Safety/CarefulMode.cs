namespace Pbar6.Core.Execution.Safety;

public sealed class CarefulMode(ExecutionSettings settings, int starts)
{
    private int carefulRecordsLeft = starts > settings.StartsBeforeCarefulMode ? settings.RecordsPerBatch : 0;

    public bool IsActive => carefulRecordsLeft > 0;

    public bool NextRecordIsDangerous { get; private set; } = starts > settings.StartsBeforeCarefulMode + settings.StartsInCarefulMode;

    public int RecordsPerBatch => IsActive ? 1 : settings.RecordsPerBatch;

    public int StartsToRemember => IsActive ? settings.StartsBeforeCarefulMode + 1 : 0;

    public void StepSucceeded()
    {
        NextRecordIsDangerous = false;
        if (IsActive) carefulRecordsLeft--;
    }
}
