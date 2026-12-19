# Write a script

## Create it

Fill an index from three tables:

```powershell
.\pbar new my-script --table orders-db/ORDERS --join orders-db/CUSTOMERS --join orders-db/PRODUCTS --index orders --owner "my name" --about "what it does"
```

Send every document of an index to two APIs, and save the answers in the index:

```powershell
.\pbar new my-script --index orders --ask risk/risk/score --ask delivery/delivery/estimate --owner "my name" --about "what it does"
```

Finished examples are `scripts/orders-details` and `scripts/orders-apis`.

## Data sources in a script

| In the script | Meaning |
| --- | --- |
| `Database("orders-db").Table<Order>("ORDERS")` | A table |
| `Index<Order>("orders")` | An index, with a record for the fields that you use |
| `Index("orders")` | An index, as whole documents |
| `Topic("order-events")` | A Kafka topic, with `.Send`. See [kafka.md](kafka.md) |
| `Topic("order-events").Stored<Order>()` | The newest stored message of each record |
| `File<Order>("exports", "orders.jsonl")` | A file with one JSON record in each line |
| `Api("risk").Post<RiskAnswer>("/score")` | Asks an API about each record, with `.Ask` |
| `Api("crm").Get<Customer>("/customers/{id}")` | Reads one record by its ID, with `.Join` |

Tables, files and `Api(...).Get` can be joined, up to three in one script.

A record needs only the fields that the script uses. An existing DTO can be reused: `[Column]`, `[NotMapped]` and `[JsonPropertyName]` work.

## Choices

| In the script | Meaning |
| --- | --- |
| `.DateField(order => order.CreatedAt)` | This column is the date, for `--from` and `--until` and for schedules |
| `.Where(...)` | Only some records. pbar6 still reads all of them, so use dates when you can |
| `.Upsert()` | Also adds records that are missing in the target |
| `.InsertMissing()` | Only adds missing records |
| `.AllowNewFormat("field")` | This field may get a format that the target has never seen |
| `Index("orders").RefreshFirst()` | Refreshes the index before searching it, so documents written a moment ago are found |

## The same script for other data sources

A variant gives the names in the script another meaning. It is a few lines in `script.json`:

```json
"variants": {
  "archive": { "orders-db": "archive-db", "orders": "archive-orders" }
}
```

```powershell
.\pbar orders-details run --variant archive
```

For one time, without a variant:

```powershell
.\pbar orders-details run --use orders-db=archive-db --use orders=archive-orders
```

Each variant has its own runs, status and undo. Several variants can run at the same time.

## Before production

| Step | What it shows |
| --- | --- |
| `fields --on PLACE` | Does the script still fit the tables and indices there? `try`, `rehearse` and a new `run` also check this first, and do not start when a field is missing |
| `try` | A few records before and after. Writes nothing |
| `rehearse` | 2,000 records from everywhere: values per field, fields that would become empty, failures. Writes nothing |
| `simulate` | Dangerous situations and odd values on a copy in memory. Writes nothing |
| `run --on load` | The whole run on load |
| Pull request | Another person reads the rule |
| `run --first 1000 --on production` | A small real run |
| `run --on production` | The whole run. Refused until a small run of the same version passed |

The second pass of a run uses the same script. It proves that the data is what the script says, not that the rule is right. A person has to judge the rule.

## Commands of a script

| Command | What it does |
| --- | --- |
| `run` | Starts a run. Started in several terminals or pods, they share the work |
| `status` | Shows the newest run |
| `stop`, `continue` | Stops the run in all pods, and goes on later at the same place |
| `retry` | Does the open records again |
| `accept --by NAME --reason TEXT` | Takes responsibility for the open records |
| `update` | Brings a changed script into the newest run |
| `undo` | Brings back the values from before the run. Only when it was started with `--keep-old-values`, which is [expensive](commands.md#undo-is-off-unless-you-ask-for-it) |
| `forget --name RUN` | Deletes the saved old values of a finished run. No undo after that |

Stop a `run` at any moment, even by closing the window, and start it again. It goes on where it was.
