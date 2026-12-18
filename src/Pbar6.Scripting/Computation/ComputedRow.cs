using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts.Wishes;

namespace Pbar6.Scripting.Computation;

public sealed record ComputedRow(SourceRecord Record, IReadOnlyList<ComputedField> Fields, Wish? FinalWish = null);
