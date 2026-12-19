return await Reflow.Table<Order>("ORDERS")
    .DateField(order => order.CreatedAt)
    .Join(Database("crm").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
    .Set(order => order.Country, (order, customer) => customer.Country)
    .Run(args);
