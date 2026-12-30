# pbar6

Changes or fills old data with a small C# script, proves the result, and always compares data sources.

Every script is one folder in `scripts`. Everyone can run every script.

| I want to | Read |
| --- | --- |
| Try it on my laptop | [Start](#start) |
| See that it works on load, in small steps | [docs/test.md](docs/test.md) |
| Write a script | [docs/scripts.md](docs/scripts.md) |
| Know what each command does, and which ones change data | [docs/commands.md](docs/commands.md) |
| Repair data in production, also in an emergency | [docs/repair.md](docs/repair.md) |
| Add a data source or change a setting | [docs/settings.md](docs/settings.md) |
| Know which tables and rights it needs, and what it asks our servers | [docs/needs.md](docs/needs.md) |
| Compare data sources all the time | [docs/checks.md](docs/checks.md) |
| Work with changing index names and a reindex job | [docs/reindex.md](docs/reindex.md) |
| Change a schema without breaking old scripts | [docs/schema-changes.md](docs/schema-changes.md) |
| Send to Kafka, or keep its messages | [docs/kafka.md](docs/kafka.md) |
| Use or deploy the web pages for the team | [docs/ui.md](docs/ui.md) |
| Run it on OpenShift | [docs/openshift.md](docs/openshift.md) |
| Bring it into a closed company network | [company/README.md](company/README.md) |
| Know which server versions work | [docs/versions.md](docs/versions.md) |
| Add a new type of data source | [docs/new-data-source-type.md](docs/new-data-source-type.md) |
| Know how pbar works inside, and where to change what | [docs/how-it-works.md](docs/how-it-works.md) |
| Let Claude Code do it | [docs/claude-code.md](docs/claude-code.md) |

## Start

pbar6 needs the .NET SDK 8. A newer one works too. The project is called pbar6, and its command is `pbar`.

Terminal 1 starts databases with made-up orders, and two made-up APIs:

```powershell
.\pbar playground
```

Terminal 2 uses a script:

```powershell
.\pbar orders-details try
```

## The tool

| Command | What it does |
| --- | --- |
| `pbar list` | Shows every script, what it does, who owns it, and its variants |
| `pbar new NAME ...` | Creates a script folder |
| `pbar check` | Checks the settings of every place and compiles every script. Meant for merge requests |
| `pbar check --on PLACE` | Also compares every script with the real tables and indices there |
| `pbar fields NAME` | Shows which scripts use a field, a table or an index |
| `pbar SCRIPT COMMAND` | Runs a command of a script |
| `pbar sources` | Connects to every data source and shows its version |
| `pbar test` | Tests pbar itself in small steps, with made-up records, see [docs/test.md](docs/test.md) |
| `pbar settings` | Explains every setting and shows its value |
| `pbar indexes INDEX` | Shows the real indices behind a name, and if their documents are in the right one |
| `pbar compare OLD NEW --index INDEX` | Shows what differs between an old and a new index. `--repair` copies what differs into the new one |
| `pbar panels SOURCE` | Lists the Grafana panels of a data source with their values |
| `pbar playground` | Starts databases with made-up data |
| `pbar deploy SCRIPT COMMAND` | Lets OpenShift do the work instead of this computer, see [docs/openshift.md](docs/openshift.md) |
| `pbar ui` | Shows the web pages on this computer. The team uses the deployed ones |

`--on PLACE` works with every command. A place is one file in `config/places`, such as `laptop`, `load` or `production`.

## How the team works

1. `main` holds all scripts. Nobody keeps a script in a branch of their own.
2. A new script is a short branch and a merge request. `pbar check` must pass there.
3. A shared change in `src` is its own merge request, never part of a script.
4. In production, OpenShift only runs what was merged into `main`.

## Where things are

| Directory | What is in it |
| --- | --- |
| `scripts` | One folder for each script and each check |
| `config` | Data sources and settings |
| `docs` | Help |
| `deploy` | The Helm chart of the web pages |
| `company` | What is different in your company: packages, images, OpenShift |
| `src` | The platform |
| `tests` | Tests |

## Tests

```powershell
dotnet run --project tests\Pbar6.Tests
```

Words after `--` select tests by name, and `--part 1/4` runs a quarter of them. With `PBAR6_TEST_DATABASES=real` they run on an Oracle, an Elasticsearch and a Kafka on this computer.

## Not done yet

- Kafka messages in Avro or Protobuf. Only JSON works.
- Replacing whole records and deleting records.
- Building a new index from zero and switching the alias.
- `pbar deploy` was tried on a small Kubernetes cluster, not on a real OpenShift. The Helm chart of the pages has never been installed. Grafana was only tested with made-up answers.
