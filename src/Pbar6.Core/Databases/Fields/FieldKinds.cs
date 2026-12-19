namespace Pbar6.Core.Databases.Fields;

public static class FieldKinds
{
    private static readonly HashSet<Type> Numbers = [typeof(byte), typeof(short), typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal)];

    public static FieldKind Of(Type type)
    {
        var actualType = Nullable.GetUnderlyingType(type) ?? type;
        if (actualType == typeof(string)) return FieldKind.Text;
        if (actualType == typeof(bool)) return FieldKind.YesNo;
        if (actualType == typeof(DateTime) || actualType == typeof(DateTimeOffset)) return FieldKind.Time;
        return Numbers.Contains(actualType) ? FieldKind.Number : FieldKind.Unknown;
    }
}
