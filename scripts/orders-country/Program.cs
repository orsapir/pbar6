return await Reflow.Table<Order>("ORDERS")
    .Join(Database("crm").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
    .Set(order => order.Country, (order, customer) => customer.Country)
    .Run(args);
