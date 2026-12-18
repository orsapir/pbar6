return await Reflow.Table<Order>("ORDERS")
    .Where(order => order.Kind == "web")
    .Set(order => order.Risk, order => order.Amount > 500 ? "high" : "normal")
    .Run(args);
