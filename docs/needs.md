# What pbar needs, and what it asks your servers

For your database team, and for everybody who gives rights.

## Tables

**pbar has two tables of its own.** They are in the database that `taskStorage` names. Give pbar a database user of its own there, such as `PBAR6`, and one for each place.

| Table | What is in it | How large |
| --- | --- | --- |
| `PBAR6_TASKS` | The tasks of the runs: which records, how far, how many written | One row for about 45,000 records, or fewer in a small run |
| `PBAR6_MEMORY` | Everything else, and `KIND` says what: runs, records that need a decision, workers, schedules, answers of APIs during a run, sent messages, decisions about differences | Small. During a run that adds records, asks an API or sends messages, one row for each of them |

- A store of Kafka messages has one more table for each topic that you keep. You choose its name. See [kafka.md](kafka.md#keep-messages-longer-than-kafka).
- **pbar never creates a table, an index, an alias or a topic by itself.** `.\pbar init --on PLACE` shows what is missing. A person creates it with `--create`, or your database team with the file of `--sql pbar6.sql`.
- 20 GB are enough to begin with. A run over a billion records needs less than one.
- After the tables are there, their user needs no right to create anything any more.

## Rights

| Where | pbar needs | It does not need |
| --- | --- | --- |
| Its own user in Oracle | `create session`. Once also `create table` and space, when it creates the tables itself | Rights on other tables |
| Your tables in Oracle | `select` on the tables that a script reads. `insert` and `update` on those that it writes | `delete`, until somebody uses [`--may-delete`](commands.md#nothing-is-deleted-without-your-word) there |
| Elasticsearch | Read, write and refresh the indices, and see their aliases, mappings and settings | The right to create indices. Take it away |
| Kafka | Read the topic. To send, write to it. Before Kafka 3.0 also `IdempotentWrite` | The right to create topics. Take it away |
| OpenShift, only for `deploy` | In its own project: create, see and change jobs, see pods, their logs and events, and ask if a secret is there | Rights on other projects |
| Grafana, only to slow down | See one dashboard, and ask its data source | Anything else |

**While you write scripts, a user that can only read is enough.** `fields`, `try`, `rehearse` and `simulate` never write.

## What it asks your servers

| Server | When | What |
| --- | --- | --- |
| Oracle | `fields`, `try`, start of a run | The columns, the partitions and the version. It counts the records of the chosen dates |
| Oracle | During a run | Reads records by their IDs or by minutes, 1,000 at a time. Updates only the fields of the script, only where nobody changed the row in between. Each batch is one short transaction, and nothing stays locked |
| Elasticsearch | `fields`, `try`, start of a run | Its version, aliases, mappings and settings, and how many documents there are |
| Elasticsearch | During a run | `_search` with 1,000 documents, `_mget` by ID, and `_bulk` with the version of each document. So a newer document is never overwritten. `_refresh` only when a script says so, or for a comparison |
| Kafka | `try`, start of a run | The partitions, the newest positions and some of the newest messages, with the group `pbar6-looks`. It saves no position there, so nobody loses a message |
| Kafka | Sending | Only with `.Send` in a script. Waits until all replicas have the message |
| Kafka | A store | The group `pbar6-store-TOPIC` reads every message once |
| Your APIs | A script with `.Ask`, or `.Join` with an API | **They are really asked, also in `try`, `rehearse` and `simulate`.** Use only APIs that change nothing when they are asked. Answers are saved until the run has passed |
| Grafana | During a run, every 30 seconds | The panels that the settings name |
| OpenShift | `deploy` | Creates one job, and looks at its pods, logs and events. When a job can't start, pbar pauses it |

pbar asks no other server, and nothing in the internet.

## How much load that is

- One program works on several batches of 1,000 records at the same time, at most 16 MB each. It begins with 4, and finds out by itself if more help, up to 32.
- **`execution.maxRecordsPerSecond` limits all pods of a script together.** In production every place has to say it. Begin with 2000, look at your database, and raise it.
- `load` in the settings also lets a run slow down when a Grafana panel is high, and wait when it is too high. See [openshift.md](openshift.md#slow-down-without-changing-the-pods).
- A run reads each record twice: once to do the work, and once more to prove it.

## In OpenShift

| What | How many | How large |
| --- | --- | --- |
| A job of `pbar deploy` | 2 pods for a run, 1 for anything else. It ends by itself, after 24 hours at the latest | 0.5 CPU and 512 MB, at most 1 GB |
| The web pages | 1 pod for the pages and 2 workers, all the time | 0.25 CPU and 1 GB for the pages, 0.5 CPU and 512 MB for a worker, at most 3 GB |

Each data source needs one secret with its login, and the images need a place in your registry. See [openshift.md](openshift.md).

## To build it

The .NET SDK 10, git, and the packages in `company/packages.txt`. See [company/README.md](../company/README.md).
