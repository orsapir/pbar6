return await Hermeticity.Chain<OrderFacts>("orders")
    .From(Database("orders-db").Table<Order>("ORDERS"), order => new OrderFacts(order.CustomerId, order.Kind, order.Amount, order.CreatedAt, order.Paid))
    .Then(Index<Order>("orders").RefreshFirst(), order => new OrderFacts(order.CustomerId, order.Kind, order.Amount, order.CreatedAt, order.Paid))
    .AllowDelay(TimeSpan.FromMinutes(15))
    .Run(args);
