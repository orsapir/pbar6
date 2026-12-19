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
| `diffs --json` | Compares now, and shows the groups of differences |
| `trace --id ID` | Shows one record in every source |
| `propose --group ID --verdict harmless --reason TEXT` | Saves a verdict. Claude Code can do this |
| `approve --group ID --by NAME` | Turns the verdict into a rule. Only a person does this |

## Nothing is saved, so it looks twice

A record that changed a moment ago can be in one source and not yet in the next one. That is no mistake. So when records differ, the check waits the allowed delay, and compares only these records again. What still differs is real.

```csharp
    .AllowDelay(TimeSpan.FromMinutes(5))
```

The normal delay is 15 minutes. A check without any differences does not wait.

Differences are only in the log, and not in a table. To save them in `PBAR6_MEMORY`, add this to the script:

```csharp
    .SaveDifferences()
```

| | Normal | With `.SaveDifferences()` |
| --- | --- | --- |
| Rows in `PBAR6_MEMORY` | None for differences | One for each record that differs |
| Since when it differs | Since the first look of this comparison | Since the first comparison that found it |
| `diffs` | Compares again, which takes time | Shows the last comparison at once |
| The same difference warns | Once as long as `watch` works, and once in each run of a schedule | Once |

For a comparison every few minutes, use `watch`, or save the differences. Otherwise a schedule warns each time.

A verdict that a person gives with `propose` and `approve` is always saved, because it has to count next time too.

## Alerts

pbar6 sends no messages. It writes to the log, and your log system can alert on it. Every line about a difference begins with `DIFFERENCE`:

| `Change` | Level | When |
| --- | --- | --- |
| `NEW` | Warning | A difference is open that was not open before |
| `GROWN` | Warning | It has at least twice as many records as in the last warning |
| `GONE` | Information | It is not there any more, or a person approved it as harmless |
| `NOT CHECKED` | Error | Nothing was compared, for example because a database is away |

- The same difference does not warn again and again. With `.SaveDifferences()` that is also true after a restart.
- A change that arrives within the allowed delay does not count.
- With `"logging": { "format": "json" }`, each line has the fields `Change`, `Chain`, `Step`, `Field`, `Pattern`, `Records`, `Since`, `Group` and `ExampleId`. Checks on a schedule keep these fields too.

Two rules are enough: alert on `Change` is `NEW` or `GROWN`, and alert on `NOT CHECKED` when it comes three times in a row.
