using Pbar6.Scripting.Flows.Rules;

namespace Pbar6.Scripting.Computation;

public sealed record ComputedField(RuleField Field, object? Value);
