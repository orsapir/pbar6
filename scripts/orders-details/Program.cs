return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .DateField(order => order.CreatedAt)
    .Join(Database("orders-db").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
    .Join(Database("orders-db").Table<Product>("PRODUCTS"), order => order.ProductId)
    .Update(Index("orders"), (order, customer, product) => new
    {
        CustomerName = customer.Name,
        customer.Country,
        customer.Segment,
        ProductName = product.Name,
        product.Category,
        product.Brand,
        WeightInKilos = product.WeightInGrams / 1000.0,
    })
    .Run(args);
