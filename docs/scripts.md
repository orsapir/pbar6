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

Copy what is missing from another index or another table, such as those of the other production:

```powershell
.\pbar new my-script --copy other-orders --index orders --owner "my name" --about "what it does"
.\pbar new my-script --copy other-orders-db/ORDERS --table orders-db/ORDERS --owner "my name" --about "what it does"
```

Finished examples are `scripts/orders-details` and `scripts/orders-apis`.

## Data sources in a script

| In the script | Meaning |
| --- | --- |
| `Database("orders-db").Table<Order>("ORDERS")` | A table. `.Update(...)` can also write to the table of another database |
| `Index<Order>("orders")` | An index, with a record for the fields that you use |
| `Index("orders")` | An index, as whole documents. `.Update(Index("orders"), document => document)` copies them whole from another index |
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
| `.Where(order => ...)` | Only some records. pbar6 still reads all of them, so use dates when you can. Several filters all count |
| `.Where((order, customer) => ...)` | The same after a `.Join`, with what was joined. A small run counts its records before this filter, so give it a larger `--first` |
| `.Upsert()` | Also adds records that are missing in the target. When the source of an added record is deleted during the run, [you decide](commands.md#nothing-is-deleted-without-your-word) |
| `.InsertMissing()` | Only adds missing records |
| `.AllowNewFormat("field")` | This field may get a format that the target has never seen |
| `Index("orders").RefreshFirst()` | Refreshes the index before searching it, so documents written a moment ago are found |

## How a run is cut into tasks

pbar6 counts the records and cuts them into tasks of about `recordsPerChunk` records. It finds the best way by itself:

| The table | A task is |
| --- | --- |
| Is partitioned by a date that the script reads | A range of time, such as December 3 from 10:00 to 10:20. Workers then open only one or two partitions |
| Anything else | A range of IDs |

- It asks Oracle how the table is partitioned. There is nothing to set. Oracle calls it range or interval partitioning, and the first column of the partition key has to be the date.
- A worker reads the keys of its range once, and then the records in small batches. So the date needs no index of its own.
- Every lookup and every update says the time too, so Oracle opens one partition and not all of them.
- A minute with very many records, for example from an import, is cut by ID. Records without a date get tasks of their own.
- When the date is a number with milliseconds, name it with `.DateField(...)`.
- `pbar SCRIPT fields` says LOOK when a table is partitioned by a date that the script does not read. Add a property for it.

Measured with 1.5 million records with GUIDs in 365 daily partitions: reading by time was 3 to 4 times faster than by ID, and read 10 times fewer blocks from disk.

Counting needs one look through the dates before each pass. When an index holds the date, Oracle counts from the index. A unique local index always does. Without one, it reads the partitions once.

## The same script for other data sources

A variant gives the names in the script another meaning. It is a few lines in `script.json`:

```json
"variants": {
  "archive": { "orders-db": "archive-db", "orders": "archive-orders" }
}
```

```powershell
.\pbar orders-details run --variant archive --from 2026-12-01 --until 2026-12-08
```

For one time, without a variant:

```powershell
.\pbar orders-details run --use orders-db=archive-db --use orders=archive-orders --from 2026-12-01 --until 2026-12-08
```

Each variant has its own runs and status. Several variants can run at the same time.

## A new field for all old records

A service writes a new field since its last version, and the old records lack it. For example, the inserter now writes `weightInKilos` into the index `orders`.

1. **Take the rule from the service,** from the change that added the field. The script sets only this field.
2. **Is the value still there for old records?** In a table, behind an API, or in the document itself. A value that was only in messages which are gone can't be filled.
3. **Look at the old indices:** `fields` names those that lack the field, and those that are read-only. Whoever owns the indices adds the field to their mapping first, with the same type as in the new one. Otherwise Elasticsearch guesses the type.
4. **Prove the rule with what the service wrote itself.** With the dates since its new version, everything must be "already right":

   ```powershell
   .\pbar orders-weight rehearse --on load --from 2026-12-20 --until 2026-12-27
   ```

5. **Fill all of time.** What is right already stays as it is:

   ```powershell
   .\pbar orders-weight run --on load --everything --full
   ```

Then count the documents without the field, without pbar6.

## Before production

| Step | What it shows |
| --- | --- |
| `fields --on PLACE` | Does the script still fit the tables and indices there? `try`, `rehearse` and a new `run` also check this first, and do not start when a field is missing |
| `try` | A few records before and after. Writes nothing |
| `rehearse` | 2,000 records from everywhere: values per field, fields that would become empty, failures. Writes nothing |
| `simulate` | Dangerous situations and odd values on a copy in memory. Writes nothing |
| `run --on load --from DATE --until DATE` | The run on load. It always [needs dates](commands.md#a-run-always-needs-dates), or `--everything` |
| Pull request | Another person reads the rule |
| `run --first 1000 --on production` with the dates | A small real run, with the first 1,000 records that the script wants |
| `run --on production` with the dates | The whole run. Refused until a small run of the same version passed and changed something |

In production, only a person starts what changes data. pbar6 [asks twice](commands.md#production-asks-twice), and Claude Code can't answer.

The second pass of a run uses the same script. It proves that the data is what the script says, not that the rule is right. A person has to judge the rule.

## Commands of a script

| Command | What it does |
| --- | --- |
| `run --full` | `try`, `rehearse`, a small run and then everything. Stops at the first problem, and in production after the small run |
| `run --from DATE --until DATE` | Starts a run. Started in several terminals or pods, they share the work. `--everything` instead of the dates takes all of time |
| `run --remote` | Opens the run here, and the worker pods in OpenShift do the work |
| `status` | Shows the newest run |
| `stop`, `continue` | Stops the run in all pods, and goes on later at the same place |
| `retry` | Does the open records again |
| `accept --by NAME --reason TEXT` | Takes responsibility for the open records |
| `update` | Brings a changed script into the newest run |

There is [no undo](commands.md#there-is-no-undo): correct the script and run it again.

Stop a `run` at any moment, even by closing the window, and start it again. It goes on where it was.
