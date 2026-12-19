# Data sources and settings

## Where they are

| File | What is in it |
| --- | --- |
| `config/shared.json` | What is the same everywhere |
| `config/places/laptop.json` | Data sources on a laptop |
| `config/places/PLACE.json` | Data sources of that place. Its settings win over the shared ones |
| `config/examples/production.json` | A template to copy |

Passwords are never in these files. `secretFile` and `passwordFile` name a file that holds them.

## Add a data source

Add one entry to `dataSources` in the file of the place:

```json
"dataSources": {
  "crm": { "type": "oracle", "secretFile": "/secrets/crm/connection" }
}
```

Then look if it works:

```powershell
.\pbar6 sources --on load
```

`pbar6 sources --types` lists the types.

## What a setting does

```powershell
.\pbar6 settings --on load
```

It shows every setting with one sentence and its value. Editors such as VS Code show the same sentence while you type, because each file names `config/pbar6.schema.json`.

A setting with a typing mistake is refused by name. `pbar6 check` looks at all places.

After a change in the code of the settings, write the help for editors again:

```powershell
.\pbar6 settings --schema
```

## The settings that matter most

| Setting | When to change it |
| --- | --- |
| `execution.maxRecordsPerSecond` | The database must not get more load than this |
| `dataSources.NAME.load` | Runs should slow down when the Grafana panels of this database are high |
| `execution.recordsPerBatch`, `megabytesPerBatch` | Records are very large, or pods run out of memory |
| `taskStorage` | The task tables should have a database of their own |
| `indices.NAME.names`, `schemas` | Index names or schemas change. See [reindex.md](reindex.md) and [schema-changes.md](schema-changes.md) |
| `isProduction` | This place is production: no simulations, and a small run comes first |
| `logging.format` | `json` for a log system |

Everything else has a value that fits most runs.
