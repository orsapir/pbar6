# pbar6

Changes or fills old data with a small C# script, proves the result, and always compares data sources.

Every script is one folder in `scripts`. Everyone can run every script.

| I want to | Read |
| --- | --- |
| Try it on my laptop | [Start](#start) |
| Write a script | [docs/scripts.md](docs/scripts.md) |
| Add a data source or change a setting | [docs/settings.md](docs/settings.md) |
| Compare data sources all the time | [docs/checks.md](docs/checks.md) |
| Work with changing index names and a reindex job | [docs/reindex.md](docs/reindex.md) |
| Change a schema without breaking old scripts | [docs/schema-changes.md](docs/schema-changes.md) |
| Send to Kafka, or keep its messages | [docs/kafka.md](docs/kafka.md) |
| Run it on OpenShift | [docs/openshift.md](docs/openshift.md) |
| Know which server versions work | [docs/versions.md](docs/versions.md) |
| Add a new type of data source | [docs/new-data-source-type.md](docs/new-data-source-type.md) |
| Let Claude Code do it | [docs/claude-code.md](docs/claude-code.md) |

## Start

pbar6 needs the .NET 10 SDK.

Terminal 1 starts databases with made-up orders, and two made-up APIs:

```powershell
.\pbar6 playground
```

Terminal 2 uses a script:

```powershell
.\pbar6 orders-details try
```

## The tool

| Command | What it does |
| --- | --- |
| `pbar6 list` | Shows every script, what it does, who owns it, and its variants |
| `pbar6 new NAME ...` | Creates a script folder |
| `pbar6 check` | Checks the settings of every place and compiles every script. Meant for pull requests |
| `pbar6 check --on PLACE` | Also compares every script with the real tables and indices there |
| `pbar6 fields NAME` | Shows which scripts use a field, a table or an index |
| `pbar6 SCRIPT COMMAND` | Runs a command of a script |
| `pbar6 sources` | Connects to every data source and shows its version |
| `pbar6 settings` | Explains every setting and shows its value |
| `pbar6 indexes INDEX` | Shows the real indices behind a name, and if their documents are in the right one |
| `pbar6 compare OLD NEW --index INDEX` | Makes a new index equal to the old one |
| `pbar6 panels SOURCE` | Lists the Grafana panels of a data source with their values |
| `pbar6 playground` | Starts databases with made-up data |

`--on PLACE` works with every command. A place is one file in `config/places`, such as `laptop`, `load` or `production`.

## How the team works

1. `main` holds all scripts. Nobody keeps a script in a branch of their own.
2. A new script is a short branch and a pull request. `pbar6 check` must pass there.
3. A shared change in `src` is its own pull request, never part of a script.
4. OpenShift only runs images that were built from `main`.

## Where things are

| Directory | What is in it |
| --- | --- |
| `scripts` | One folder for each script and each check |
| `config` | Data sources and settings |
| `docs` | Help |
| `deploy` | Helm chart |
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
- The Helm chart has never been installed, and Grafana was only tested with made-up answers.
