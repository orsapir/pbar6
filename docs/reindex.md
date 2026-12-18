# Index names that change, and the reindex job

Scripts only say `Index("orders")`. The settings hold everything about names:

```json
"orders": {
  "dataSource": "search",
  "readAlias": "read-orders",
  "idField": "orderId",
  "namePattern": "orders-{version}-{yyyy}-{mm}",
  "renamedFields": {
    "v5": { "country": "geo.country", "kind": "channel" }
  }
}
```

- The real indices are looked up behind `readAlias`, again before and after every write.
- An index is replaced by another one when only `{version}` in its name is higher.
- While both exist, every change is written to both.
- `renamedFields` says how a schema version names a field. Scripts always use the old name.

## When the job runs during a script

The job can stay as it is. The run waits until the job has switched the alias, then checks every record again in the new index. Records that the job wrote over with old data are written again, and the report says how many.

## When no script runs

The job compares only the counts, and equal counts do not prove equal data. One more line before the switch makes both indices equal:

```powershell
.\pbar6 compare orders-v4-2026-12 orders-v5-2026-12 --index orders --on production
```

## Rights in Elasticsearch

Give the user of pbar6 no right to create indices. A late write to a deleted index would otherwise create it again, empty. pbar6 warns when it finds such an index.

## Try it

`pbar6 playground` has three monthly indices. This starts a made-up reindex job in it:

```powershell
Invoke-RestMethod -Method Post http://localhost:9202/playground/reindex
```
