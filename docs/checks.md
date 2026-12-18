# Compare data sources all the time

A check is a script folder too. `scripts/orders-hermetic` is an example.

```csharp
return await Hermeticity.Chain<OrderFacts>("orders")
    .From(Database("orders-db").Table<Order>("ORDERS"), order => new OrderFacts(order.Amount, order.Kind))
    .Then(Index<Order>("orders"), order => new OrderFacts(order.Amount, order.Kind))
    .Then(File<Order>("exports", "orders.jsonl"), order => new OrderFacts(order.Amount, order.Kind))
    .Then(Api("orders-api").Get<Order>("/orders/{id}"), order => new OrderFacts(order.Amount, order.Kind))
    .Run(args);
```

- Any number of data sources can be in one chain. Write them in the order in which the data flows.
- Each one is compared with the next one, so a difference names the step where it starts.
- Each source turns its own format into the common record.
- An API can only be asked by ID, so a table, an index or a file must stand next to it.

| Command | What it does |
| --- | --- |
| `check` | Compares everything once |
| `watch --minutes 5` | Compares again and again |
| `diffs --json` | Shows the open groups of differences |
| `trace --id ID` | Shows one record in every source |
| `propose --group ID --verdict harmless --reason TEXT` | Saves a verdict. Claude Code can do this |
| `approve --group ID --by NAME` | Turns the verdict into a rule. Only a person does this |
