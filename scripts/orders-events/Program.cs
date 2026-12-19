return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .Join(Database("orders-db").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
    .Send(Topic("order-events"), (order, customer) => new
    {
        order.OrderId,
        order.CustomerId,
        customer.Country,
        order.Kind,
        order.Amount,
        order.CreatedAt,
    })
    .Run(args);
