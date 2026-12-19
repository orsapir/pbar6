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

In a name you can use `{version}`, `{yyyy}`, `{mm}`, `{dd}`, `{quarter}`, and every field of the document, also `{customer.type}`. Times are read as UTC. `{version}` is the newest one behind the alias.

When the index does not exist, the document is not written anywhere. It is put aside, and the report says which index is missing.

`scripts/orders-missing` is the example. It adds orders that are in the table but not in the index:

```csharp
return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .Update(Index("orders"), order => order)
    .InsertMissing()
    .Run(args);
```

## Are my settings right?

```powershell
.\pbar indexes orders --on load
```

It takes 100 real documents from each index, and compares their index with the one that the settings would choose.

## When the job runs during a script

- An index is replaced by another one when only `{version}` in its name is higher.
- While both exist, every change is written to both.
- The job can stay as it is. The run waits until the job has switched the alias, then checks every record again in the new index. Records that the job wrote over with old data are written again, and the report says how many.
- A script that adds documents can make the two counts of the job differ for a moment. The job should count again before it gives up.
- A new schema version must be in `schemas` first. See [schema-changes.md](schema-changes.md).

## When no script runs

The job compares only the counts, and equal counts do not prove equal data. This line, before the switch, shows what differs and changes nothing:

```powershell
.\pbar compare orders-v4-2026-12 orders-v5-2026-12 --index orders --on production
```

The same line with `--repair` makes the new index equal to the old one. It also deletes documents that only the new index has, and there is no undo. It refuses after the switch.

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
