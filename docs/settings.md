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
  "crm": { "type": "oracle", "secretFile": "/secrets/load-crm/connection" }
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
- **Every place says itself if it is production:** `"isProduction": true` or `false`, in its own file. Without it, pbar6 starts nothing there. Write `false` only for a place where a mistake does no harm.
- In production, a small run must come first, [a person is asked twice](commands.md#production-asks-twice), and `execution.maxRecordsPerSecond` is needed. Begin with 2000.
- **Give each place its own login files,** such as `/secrets/load-orders-db/connection` and `/secrets/prod1-orders-db/connection`. Otherwise a mistake on load could change production. pbar6 refuses a place that is not production, but would change the same tables, indices or topics as one that is. When it only reads there, write `"readOnly": true` for that data source.
- Without `--on`, the place is `laptop`. The place `practice` has the same made-up data, but works like production.

On your computer, the files with the connections are read from the same path as on OpenShift. `/secrets/load-orders-db/connection` is `C:\secrets\load-orders-db\connection` on Windows.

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

pbar6 needs two tables in the database that `taskStorage` names. Every place has to name it, and it should be a database user of its own, not one of your data sources. [needs.md](needs.md) has the rights that pbar6 needs, and what it asks your servers.

**pbar6 never creates anything by itself.** Look first, this creates nothing:

```powershell
.\pbar init --on load
```

Then create them with `.\pbar init --on load --create`, or write the statements into a file for your database team with `--sql pbar6.sql`. After that, the user of pbar6 needs no right to create tables any more.

| Table | What is in it |
| --- | --- |
| `PBAR6_TASKS` | The tasks of the runs, open and finished. A worker only looks at the open ones |
| `PBAR6_MEMORY` | Everything else that pbar6 remembers. `KIND` says what it is: runs, records that need a decision, workers, schedules, answers of APIs, verdicts about differences, positions in Kafka |

A message store also has one table for the messages of its topic. You choose its name, see [kafka.md](kafka.md). When it is in another database, `PBAR6_MEMORY` is needed there too. `pbar init` shows both.

`PBAR6_MEMORY` stays small. An older pbar6 had a third table, `PBAR6_RUNS`. It is not used any more, and pbar6 never deletes it. Its runs are not shown any more.

Then [test pbar](test.md) in this place, in small steps.

## The settings that matter most

| Setting | When to change it |
| --- | --- |
| `execution.maxRecordsPerSecond` | The database must not get more load than this. All runs of one script share it. Production needs it |
| `execution.askAboveRecords` | A run or a comparison should ask earlier or later than at a million records. See [commands.md](commands.md#a-large-run-asks-first) |
| `execution.deployAboveTasks` | pbar should suggest OpenShift earlier or later than at 10 tasks |
| `execution.allowUndo` | Almost never. It lets a run keep its old values, which is expensive. See [commands.md](commands.md#there-is-no-undo) |
| `dataSources.NAME.load` | Runs should slow down when the Grafana panels of this database are high |
| `execution.recordsPerBatch`, `megabytesPerBatch` | Records are very large, or pods run out of memory |
| `taskStorage` | The task tables should have a database of their own |
| `indices.NAME.names`, `schemas` | Index names or schemas change. See [reindex.md](reindex.md) and [schema-changes.md](schema-changes.md) |
| `openShift` | Scripts of this place should run in OpenShift, see [openshift.md](openshift.md) |
| `isProduction` | Every place says it. In production there are no simulations, a small run comes first, and a person is asked twice |
| `topics.NAME.store.keepDays` | Old messages in the table of a store should be deleted. Without it, `capture` deletes nothing |
| `dataSources.NAME.readOnly` | Scripts may only read there, such as the other production. See [repair.md](repair.md#the-other-production) |
| `logging.format` | `json` for a log system. It counts only in OpenShift: on a computer, pbar6 always writes text for people |

Everything else has a value that fits most runs.
