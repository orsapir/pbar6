# Compare data sources all the time

A check is a script folder too. `scripts/orders-hermetic` is an example.

```csharp
return await Hermeticity.Chain<OrderFacts>("orders")
    .From(Database("orders-db").Table<Order>("ORDERS"), order => new OrderFacts(order.Amount, order.Kind), date: order => order.CreatedAt)
    .Then(Index<Order>("orders"), order => new OrderFacts(order.Amount, order.Kind), date: order => order.CreatedAt)
    .Then(File<Order>("exports", "orders.jsonl"), order => new OrderFacts(order.Amount, order.Kind), date: order => order.CreatedAt)
    .Then(Api("orders-api").Get<Order>("/orders/{id}"), order => new OrderFacts(order.Amount, order.Kind))
    .Run(args);
```

- Any number of data sources can be in one chain. Write them in the order in which the data flows.
- Each one is compared with the next one, so a difference names the step where it starts.
- Each source turns its own format into the common record.
- An API can only be asked by ID, so a table, an index or a file must stand next to it.
- `date:` says which field holds the date of a record. An index can have `dateField` in the settings instead.

| Command | What it does |
| --- | --- |
| `check --from 2026-12-01 --until 2026-12-02` | Compares these dates once |
| `watch --minutes 5 --last-hours 24` | Compares the last 24 hours again and again, until you stop it |
| `diffs --from 2026-12-01 --until 2026-12-02 --json` | Compares now, and shows the groups of differences |
| `trace --id ID` | Shows one record in every source |
| `propose --group ID --verdict harmless --reason TEXT` | Saves a verdict. Claude Code can do this |
| `approve --group ID --by NAME` | Turns the verdict into a rule. Only a person does this |

**To let it go on by itself**, choose one of these:

- **OpenShift.** This compares every hour for a week, and then ends. On load, Claude Code can start it after your yes. In production, a person does. See [openshift.md](openshift.md):

  ```powershell
  .\pbar deploy orders-hermetic watch --on load --minutes 60 --last-hours 24 --most-hours 168
  ```

- **"Schedules" on [the pages](ui.md#schedules)**, when your team uses them. There it can also start at a fixed time, such as 02:00.

The end of its log shows the last comparison: `oc logs job/NAME --tail 40`. `HERMETIC` means that nothing differs. When something does, the first answer takes about 15 minutes longer, because the check [looks twice](#nothing-is-saved-so-it-looks-twice). Your log system can warn you, see [Alerts](#alerts).

**A comparison always needs a time range.** Without `--from` and `--until`, `--last-hours` or `--everything`, it compares nothing. With more than a million records it says how many there are, and waits for `--accept-size`. See [commands.md](commands.md#a-check).

## Compare load with production after a change

The new version runs on load, and got the same messages as production. Did it write the same?

```powershell
.\pbar new compare-orders --compare prod-orders --index orders --owner "my name" --about "load against production"
.\pbar compare-orders diffs --on load --from 2026-12-25 --until 2026-12-26
```

It compares every field of every record of these dates, also a field that only one side has. It writes nothing. The left side is production, the right side is load:

```text
compare-orders: 3 kinds of differences
  [6b509545] prod-orders -> orders: weightInKilos, left is empty, 3,411 records
             for example 930550: empty | 0.4
  [240a0f03] prod-orders -> orders: createdAt, right is +2 hours, 40 records
             for example 931660: "2026-12-01T09:37:13.476Z" | "2026-12-01T11:37:13.476Z"
  [7a53f0e4] prod-orders -> orders: the record, missing on the right, 2 records
             for example 932810: there | not there
```

Here the first one is the change, and the other two are bugs.

- `prod-orders` is an index in `config/places/load.json`. Its data source is production, with `"readOnly": true` and a login that can only read. See [repair.md](repair.md#the-other-production).
- For a table: `--compare prod-orders-db/ORDERS --table orders-db/ORDERS`. Its record names every column. A column that you remove is not compared.
- `.Ignore("updatedAt", "source")` in the script leaves out what always differs, `source` with everything inside.
- Begin with one hour. When that looks right, take a day.
- Let `--until` be an hour ago, so that nothing is still on its way. `diffs` does not wait. `check` waits the allowed delay and looks again.
- Do it once before the change goes to load. What differs then has another reason, such as other master data.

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

## A document in two indices

`in two indices on the right` means that a search finds this document twice. While a [reindex job](reindex.md#when-the-job-runs-during-a-script) moves old documents, that is normal for a while. When it stays, a job stopped in the middle.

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
