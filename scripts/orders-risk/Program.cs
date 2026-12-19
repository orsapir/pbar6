return await Reflow.Table<Order>("ORDERS")
    .DateField(order => order.CreatedAt)
    .Where(order => order.Kind == "web")
    .Set(order => order.Risk, order => order.Amount > 500 ? "high" : "normal")
    .Run(args);
