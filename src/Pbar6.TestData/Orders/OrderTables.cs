using Pbar6.Core.Records.Reading;
using Pbar6.Scripting.Assembling;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Tables;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.TestData.Orders;

public sealed class OrderTables(SqlDatabase orders, SqlDatabase customers)
{
    private const string Orders = "ORDERS";
    private const string Customers = "CUSTOMERS";
    private const string Products = "PRODUCTS";

    private readonly TableMapping orderMapping = TableMappingFactory.Create(typeof(Order), Orders, null);
    private readonly TableMapping customerMapping = TableMappingFactory.Create(typeof(Customer), Customers, null);
    private readonly TableMapping productMapping = TableMappingFactory.Create(typeof(Product), Products, null);

    public async Task CreateAndFill(IReadOnlyCollection<Order> newOrders, CancellationToken cancellation)
    {
        await CreateAndFill(customers, customerMapping, MadeUpData.CreateCustomers().ToList(), cancellation);
        await CreateAndFill(orders, productMapping, MadeUpData.CreateProducts().ToList(), cancellation);
        await CreateAndFill(orders, orderMapping, newOrders, cancellation);
    }

    public Task Save(Order order, CancellationToken cancellation) => orders.Change(async session =>
    {
        var arguments = Describe(orderMapping, session.Dialect, order);
        var assignments = string.Join(", ", orderMapping.Columns.Where(column => column != orderMapping.IdColumn).Select(column => $"{column.Name} = :{column.Name}"));
        var changedRows = await session.Execute($"update {Orders} set {assignments} where {orderMapping.IdColumn.Name} = :{orderMapping.IdColumn.Name}", arguments);
        if (changedRows == 0) await session.Execute(InsertInto(orderMapping), arguments);
    }, cancellation);

    public Task Delete(long orderId, CancellationToken cancellation) => orders.Change(session =>
        session.Execute($"delete from {Orders} where ORDER_ID = :order_id", ("order_id", orderId)), cancellation);

    public async Task<IReadOnlyDictionary<string, Order>> ReadAll(CancellationToken cancellation)
    {
        var format = new SqlValueFormat(orders.Dialect).SerializerOptions;
        var records = await new SqlRecordSource(orders, orderMapping).ReadNext(KeyRange.Everything, new BatchLimit(int.MaxValue, long.MaxValue), cancellation);
        return records.ToDictionary(record => record.Id, record => record.Fields.Deserialize<Order>(format)!);
    }

    private static Task CreateAndFill<TRow>(SqlDatabase database, TableMapping mapping, IReadOnlyCollection<TRow> rows, CancellationToken cancellation) => database.Change(async session =>
    {
        var columns = mapping.Columns.Select(column => $"{column.Name} {session.Dialect.ColumnType(column.Type)}{(column == mapping.IdColumn ? " not null primary key" : "")}");
        await session.Execute($"create table {mapping.Table} ({string.Join(", ", columns)})");
        foreach (var part in rows.Chunk(5_000)) await session.ExecuteForEach(InsertInto(mapping), part, row => Describe(mapping, session.Dialect, row));
    }, cancellation);

    private static string InsertInto(TableMapping mapping) =>
        $"insert into {mapping.Table} ({mapping.ColumnList}) values ({string.Join(", ", mapping.Columns.Select(column => ":" + column.Name))})";

    private static SqlArgument[] Describe<TRow>(TableMapping mapping, SqlDialect dialect, TRow row)
    {
        var fields = (JsonObject)JsonSerializer.SerializeToNode(row, new SqlValueFormat(dialect).SerializerOptions)!;
        return [.. mapping.Columns.Select(column => new SqlArgument(column.Name, dialect.ToParameter(fields[column.Name], column.Type)))];
    }
}
