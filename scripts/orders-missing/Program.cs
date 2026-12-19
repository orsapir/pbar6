return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .Update(Index("orders"), order => order)
    .InsertMissing()
    .Run(args);
