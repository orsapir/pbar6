using System.Collections;
using System.Data.Common;

namespace Pbar6.Laptop.Sqlite.Provider;

public sealed class SqliteParameterCollection : DbParameterCollection
{
    private readonly List<SqliteParameter> parameters = [];

    public override int Count => parameters.Count;

    public override object SyncRoot => parameters;

    public override int Add(object value)
    {
        parameters.Add((SqliteParameter)value);
        return parameters.Count - 1;
    }

    public override void AddRange(Array values) => parameters.AddRange(values.Cast<SqliteParameter>());

    public override void Clear() => parameters.Clear();

    public override bool Contains(object value) => parameters.Contains((SqliteParameter)value);

    public override bool Contains(string value) => IndexOf(value) >= 0;

    public override void CopyTo(Array array, int index) => ((ICollection)parameters).CopyTo(array, index);

    public override IEnumerator GetEnumerator() => parameters.GetEnumerator();

    public override int IndexOf(object value) => parameters.IndexOf((SqliteParameter)value);

    public override int IndexOf(string parameterName) => parameters.FindIndex(parameter => parameter.ParameterName == parameterName);

    public override void Insert(int index, object value) => parameters.Insert(index, (SqliteParameter)value);

    public override void Remove(object value) => parameters.Remove((SqliteParameter)value);

    public override void RemoveAt(int index) => parameters.RemoveAt(index);

    public override void RemoveAt(string parameterName) => parameters.RemoveAt(IndexOf(parameterName));

    protected override DbParameter GetParameter(int index) => parameters[index];

    protected override DbParameter GetParameter(string parameterName) => parameters[IndexOf(parameterName)];

    protected override void SetParameter(int index, DbParameter value) => parameters[index] = (SqliteParameter)value;

    protected override void SetParameter(string parameterName, DbParameter value) => parameters[IndexOf(parameterName)] = (SqliteParameter)value;
}
