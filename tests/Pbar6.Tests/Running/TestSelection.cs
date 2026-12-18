namespace Pbar6.Tests.Running;

public static class TestSelection
{
    private const string PartOption = "--part";

    public static IReadOnlyList<TestCase> Choose(IReadOnlyList<TestCase> tests, IReadOnlyList<string> words)
    {
        if (words is [PartOption, var part] && part.Split('/') is [var number, var count])
            return tests.Where((_, position) => position % int.Parse(count) == int.Parse(number) - 1).ToList();
        return words.Count == 0 ? tests : tests.Where(test => words.Any(word => test.Name.Contains(word, StringComparison.OrdinalIgnoreCase))).ToList();
    }
}
