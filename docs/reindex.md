# Index names that change, and the reindex job

Scripts only say `Index("orders")`. The settings hold everything about names:

```json
"orders": {
  "dataSource": "search",
  "readAlias": "read-orders",
  "idField": "orderId",
  "dateField": "createdAt",
  "names": [
    { "pattern": "orders-{version}-{yyyy}-{mm}", "lastMonths": 3 },
    { "pattern": "orders-{version}-{kind}-{yyyy}" }
  ],
  "schemas": {
    "v4": {},
    "v5": { "country": "geo.country", "kind": "channel" }
  }
}
```

## Reading

Everything is read through `readAlias`.

## Changing a document that exists

pbar6 looks behind the alias, finds the real index of the document, and changes it there. The name of the index does not matter.

## Adding a document

`names` decides the index. pbar6 takes the first entry that fits:

- A document of the last 3 months goes to `orders-v4-2026-12`. The current month counts as one of the three.
- An older one goes to `orders-v4-web-2025`, because its field `kind` is `web`.

An index for each day works the same way, with `lastDays`. Today counts as one of the 90:

```json
"names": [
  { "pattern": "live-{yyyy}-{mm}-{dd}-orders", "lastDays": 90 },
  { "pattern": "orders-old-{yyyy}-{mm}" }
]
```

In a name you can use `{version}`, `{yyyy}`, `{mm}`, `{dd}`, `{quarter}`, and every field of the document, also `{customer.type}`. Times are read as UTC. `{version}` is the newest one behind the alias.

When the index does not exist, the document is not written anywhere. It is put aside, and the report says which index is missing.

`scripts/orders-missing` is the example. It adds orders that are in the table but not in the index:

```csharp
return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .Update(Index("orders"), order => order)
    .InsertMissing()
    .Run(args);
```

### When the name needs a calculation

Write a small class in `src/Pbar6.IndexNames`, and use it with brackets: `orders-{version}-{size()}-{yyyy}`. `OrderSize.cs` is the example. It says `large` from an amount of 500, and `small` below:

```csharp
public string? Calculate(JsonObject document, DateTime utcNow) => document["amount"]?.GetValue<double>() switch
{
    null => null,
    >= SmallestLargeAmount => "large",
    _ => "small",
};
```

- It is found by itself. All scripts use it, and no script has to change.
- The value is only for the name. It is not saved in the document.
- `null` or an error puts the document aside with a reason.
- For completely own rules, one calculation can return the whole rest of the name: `orders-{version}-{place()}`.

Claude Code can read your own code and write this. Say: "Look at our index logic in FOLDER and teach it to pbar6". It uses the skill `index-names`.

## Are my settings right?

```powershell
.\pbar indexes orders --on load
```

It takes 100 real documents from each index, and compares their index with the one that the settings would choose. `--documents 10000` looks at more.

## When the job runs during a script

The job can stay as it is. pbar6 sees two kinds of jobs, and `names` tells it which is which:

| The job | How pbar6 sees it |
| --- | --- |
| Builds the next version of an index, such as `orders-v5-2026-12` | Only `{version}` in the name is higher. While both exist, every change is written to both |
| Moves old documents to another name, such as from the index of a day to the one of a month | The first name has `lastDays` or `lastMonths`, the second one is for older documents, and the same documents are in both |

- The run waits until the job is done with the index, then checks every record again. Records that the job wrote over with old data are written again, and the report says how many. It does not matter if the job deletes the old index or keeps it.
- While a job moves a document, it is in two indices. Such a document is put aside, and done at the end.
- The run waits, although no job is running? Then a job stopped in the middle, and the same documents are still in both indices. The message names both.
- **An index that fits to no entry of `names` is not watched.** A job can then bring old values back, and nobody notices. `pbar SCRIPT fields` says LOOK when there is one.
- A script that adds documents can make the two counts of the job differ for a moment. The job should count again before it gives up.
- A new schema version must be in `schemas` first. See [schema-changes.md](schema-changes.md).

## When no script runs

The job compares only the counts, and equal counts do not prove equal data. This line, before the switch, shows what differs and changes nothing:

```powershell
.\pbar compare orders-v4-2026-12 orders-v5-2026-12 --index orders --on production
```

The same line with `--repair` copies every document that differs into the new index. There is no undo, and it refuses after the switch. Documents that only the new index has stay there, and it says how many. Only `--repair --may-delete` deletes them, after you typed DELETE.

## Rights in Elasticsearch

Give the user of pbar6 no right to create indices. A late write to a deleted index would otherwise create it again, empty. pbar6 warns when it finds such an index.

## Try it

`pbar playground` has twelve months of orders in such indices. The first line starts a made-up reindex job. The second one loses some documents, so that `orders-missing` has work:

```powershell
Invoke-RestMethod -Method Post http://localhost:9202/playground/reindex
```

```powershell
Invoke-RestMethod -Method Post http://localhost:9202/playground/lose
```

The archive has calculated names. This brings its lost documents back:

```powershell
.\pbar orders-missing run --variant archive --from 2026-12-01 --until 2026-12-08
```
