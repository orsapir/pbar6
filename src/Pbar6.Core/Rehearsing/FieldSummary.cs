using Pbar6.Core.Checking;

namespace Pbar6.Core.Rehearsing;

public sealed class FieldSummary(string target, string name)
{
    private const int MostDistinctValues = 1_000;
    private const int MostExamples = 3;

    private readonly Dictionary<string, long> countByNewValue = [];
    private readonly List<(string Id, string Before, string After)> examples = [];

    public string Target => target;

    public string Name => name;

    public long Changed { get; private set; }

    public long Filled { get; private set; }

    public long Emptied { get; private set; }

    public decimal? Smallest { get; private set; }

    public decimal? Largest { get; private set; }

    public bool HasMoreValuesThanCounted { get; private set; }

    public int DistinctValues => countByNewValue.Count;

    public IReadOnlyList<(string Id, string Before, string After)> Examples => examples;

    public IEnumerable<(string Value, long Count)> MostCommonValues => countByNewValue.OrderByDescending(entry => entry.Value).Select(entry => (entry.Key, entry.Value));

    public void Add(string id, JsonNode? before, JsonNode? after)
    {
        Changed++;
        if (before is null) Filled++;
        if (after is null) Emptied++;
        KeepSomeExamples((id, ValueMeaning.Show(before), ValueMeaning.Show(after)));
        CountValue(ValueMeaning.Show(after));
        if (after is JsonValue value && value.GetValueKind() == JsonValueKind.Number && decimal.TryParse(value.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture, out var number))
            (Smallest, Largest) = (Math.Min(Smallest ?? number, number), Math.Max(Largest ?? number, number));
    }

    private void KeepSomeExamples((string Id, string Before, string After) example)
    {
        if (examples.Count < MostExamples) examples.Add(example);
        else if (Random.Shared.NextInt64(Changed) is var position && position < MostExamples) examples[(int)position] = example;
    }

    private void CountValue(string value)
    {
        if (countByNewValue.TryGetValue(value, out var count)) countByNewValue[value] = count + 1;
        else if (countByNewValue.Count < MostDistinctValues) countByNewValue[value] = 1;
        else HasMoreValuesThanCounted = true;
    }
}
