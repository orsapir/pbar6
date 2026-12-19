return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .DateField(order => order.CreatedAt)
    .Update(Index("orders"), order => order)
    .InsertMissing()
    .Run(args);
