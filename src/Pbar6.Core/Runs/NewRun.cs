using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs;

public sealed record NewRun(string Name, string ScriptName, string ScriptVersion, string FormatProfile, KeyRange Scope, TimeWindow Window, SourcePlan Plan, bool KeepsOldValues, bool MayDelete);
