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
.\pbar sources --on load
```

`pbar sources --types` lists the types.

## As many places as you want

A place is one file in `config/places`. Its name is what you write after `--on`, such as `load`, `staging`, `prod1` or `prod2`. Copy `config/examples/production.json` to start a new one.

- Use the same names for data sources and indices in every place. Then every script works everywhere.
- Put what is the same everywhere into `config/shared.json`, such as the names of the indices.
- Write `"isProduction": true` into every production place. Then a small run must come first, in each of them.
- Without `--on`, the place is `laptop`. The place `practice` has the same made-up data, but works like production.

On your computer, the files with the connections are read from the same path as on OpenShift. `/secrets/orders-db/connection` is `C:\secrets\orders-db\connection` on Windows.

## What a setting does

```powershell
.\pbar settings --on load
```

It shows every setting with one sentence and its value. Editors such as VS Code show the same sentence while you type, because each file names `config/pbar6.schema.json`.

A setting with a typing mistake is refused by name. `pbar check` looks at all places.

After a change in the code of the settings, write the help for editors again:

```powershell
.\pbar settings --schema
```

## The tables of pbar6

pbar6 needs three tables in the database that `taskStorage` names. Every place has to name it, and it should be a database user of its own, not one of your data sources.

**pbar6 never creates anything by itself.** Look first, this creates nothing:

```powershell
.\pbar init --on load
```

Then create them with `.\pbar init --on load --create`, or write the statements into a file for your database team with `--sql pbar6.sql`. After that, the user of pbar6 needs no right to create tables any more.

| Table | What is in it |
| --- | --- |
| `PBAR6_RUNS` | One row for each run: script, state, dates |
| `PBAR6_TASKS` | The tasks of the runs, open and finished. A worker only looks at the open ones |
| `PBAR6_MEMORY` | Everything else that pbar6 remembers. `KIND` says what it is: records that need a decision, workers, schedules, answers of APIs, verdicts about differences, positions in Kafka |

A message store also has one table for the messages of its topic. You choose its name, see [kafka.md](kafka.md). When it is in another database, `PBAR6_MEMORY` is needed there too. `pbar init` shows both.

`PBAR6_MEMORY` stays small.

## The settings that matter most

| Setting | When to change it |
| --- | --- |
| `execution.maxRecordsPerSecond` | The database must not get more load than this. All runs of one script share it |
| `execution.askAboveRecords` | A run or a comparison should ask earlier or later than at a million records. See [commands.md](commands.md#a-large-run-asks-first) |
| `execution.deployAboveTasks` | pbar should suggest OpenShift earlier or later than at 10 tasks |
| `execution.allowUndo` | Almost never. It lets a run keep its old values, which is expensive. See [commands.md](commands.md#there-is-no-undo) |
| `dataSources.NAME.load` | Runs should slow down when the Grafana panels of this database are high |
| `execution.recordsPerBatch`, `megabytesPerBatch` | Records are very large, or pods run out of memory |
| `taskStorage` | The task tables should have a database of their own |
| `indices.NAME.names`, `schemas` | Index names or schemas change. See [reindex.md](reindex.md) and [schema-changes.md](schema-changes.md) |
| `openShift` | Scripts of this place should run in OpenShift, see [openshift.md](openshift.md) |
| `isProduction` | This place is production: no simulations, a small run comes first, and only a person changes data |
| `dataSources.NAME.readOnly` | Scripts may only read there, such as the other production. See [repair.md](repair.md#the-other-production) |
| `logging.format` | `json` for a log system |

Everything else has a value that fits most runs.
