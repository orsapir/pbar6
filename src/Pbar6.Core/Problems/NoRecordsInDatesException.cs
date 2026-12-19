using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Problems;

public sealed class NoRecordsInDatesException(TimeWindow window) : Exception($"There are no records {window}, so there is nothing to do.");
