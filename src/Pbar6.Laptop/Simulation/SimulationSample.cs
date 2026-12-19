using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;

namespace Pbar6.Laptop.Simulation;

public sealed record SimulationSample(ReflowScript Script, IReadOnlyList<SourceRecord> Records, IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonObject>> StoredByTarget, IReadOnlyDictionary<string, IReadOnlyList<JsonObject>> ExamplesByTopic);
