# Tasks

One task for each request. A task is ticked only when it was tested.

| Done | Request | Where | Tested by |
| --- | --- | --- | --- |
| yes | One place for all data sources and their connection settings | `config`, [docs/settings.md](docs/settings.md) | `pbar6 sources`, SettingsTests |
| yes | Service provider and logs everywhere, no console lines | `Hosting` in `src/Pbar6.Scripting`, `ExecutionServices` | ArchitectureTests |
| yes | Many settings, and easy to understand what each one does, for people and for Claude Code | `pbar6 settings`, help in editors | SettingsTests |
| yes | Old versions of Oracle and Elasticsearch: say what works, and find out the version automatically | [docs/versions.md](docs/versions.md), `pbar6 sources` | OldVersionTests. No old server was used |
| yes | Easy to add a new type of data source | [docs/new-data-source-type.md](docs/new-data-source-type.md), `src/Pbar6.Files` | SettingsTests, ManySourcesTests |
| yes | Hermeticity between more than two data sources | [docs/checks.md](docs/checks.md) | ManySourcesTests, with a table, an index, a file and an API |
| yes | Five or more code files that belong together get their own directory | all of `src` and `tests` | ArchitectureTests, at most 7 files in a directory |
| yes | Run one script several times with other data sources, without copying code | `variants` in `script.json`, [docs/scripts.md](docs/scripts.md) | SettingsTests, and two runs at the same time |
| yes | Claude does everything: writes the script, verifies it, and simulates edge cases on load or on a laptop | skill `do-reflow`, `pbar6 SCRIPT simulate` | SimulationTests. The skill itself was not tried by another model |
| yes | A run survives a blind reindex job without a person | [docs/reindex.md](docs/reindex.md) | ReindexTests, PlantedErrorTests |
| no | Kafka | | |
