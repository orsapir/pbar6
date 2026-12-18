using Pbar6.Core.Planning;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Execution.Steps.Reading;

public sealed record ConsistentView(IReadOnlyList<SourceRecord> SourceRecords, TargetSnapshot Targets);
