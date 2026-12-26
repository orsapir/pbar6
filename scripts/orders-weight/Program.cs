return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .DateField(order => order.CreatedAt)
    .Join(Database("orders-db").Table<Product>("PRODUCTS"), order => order.ProductId)
    .Update(Index("orders"), (order, product) => new { WeightInKilos = product.WeightInGrams / 1000.0 })
    .Run(args);
