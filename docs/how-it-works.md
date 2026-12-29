# How pbar works inside

Read this before you change pbar itself, or when you want to know why it does something. To use pbar, you don't need it.

## The words

| Word | Meaning |
| --- | --- |
| Place | One file in `config/places`, such as load or production. It says where the databases are |
| Script | One folder in `scripts`: which records, and the rule for each field |
| Run | One start of a script, for some dates. It has a name, and it always ends |
| Task | A part of a run, some ten thousand records. When its worker dies, another one does it again. In the code it is a `Chunk` |
| Worker | A program that works on tasks: your computer, or a pod |
| Target | Where a script writes: a table, an index or a topic |
| Second pass | After the work, every record is read and computed once more. That proves the result |
| Open record | A record that could not be done, with the reason. A person decides |
| Check | Compares data sources and changes nothing there. In the code it is `Hermeticity` |
| Store | Keeps the messages of a topic in a table |

## What happens in a run

1. **The wish.** `Program.cs` of the script says what it wants. `ScriptAssembler` connects it to the data sources of the place.
2. **The start.** `RunOpener` compares the fields with the real tables and indices, counts the records, and stops to ask when there are very many. It learns how dates and numbers are written today. Then it cuts the run into tasks, and saves them in the tables of pbar.
3. **The work.** Every worker takes a task and reserves it for a few minutes (`LeaseHolder`). It does this for about 1,000 records at a time, in `BatchWorker`:
   - read the target, and after it the source
   - compute the values (`TypedRecordComputation`)
   - keep only what differs (`ChangePlanner`), and refuse a format that the target does not know (`FormatGuard`)
   - write, but only where nobody changed the record in the meantime (`GuardedWriter`)
   - read it back and compare (`ReadBackChecker`)
4. **The proof.** `SecondPassStep` does all of that again for every record, and corrects what changed during the run.
5. **The end.** `PhaseAdvancer` goes from one step to the next. It says PASSED only when no record is open. A record that only this run added, and that nobody wants any more, stays open until a person decides (`SweepStep`).

A worker can die at any moment. Nothing is lost: the progress of each batch is in the tables of pbar too, and a record can be done twice without harm.

## The parts in `src`

| Folder | What is in it | Read first |
| --- | --- | --- |
| `src/Pbar6.Core` | How a run works. Knows no database | `ReflowEngine` |
| `src/Pbar6.Scripting` | The words of a script, its commands, and the settings | `FlowBuilder` |
| `src/Pbar6.Sql` | Tables: read, write, and the own tables of pbar | `SqlRecordTarget` |
| `src/Pbar6.Oracle` | What is special in Oracle | `OracleDialect` |
| `src/Pbar6.Elasticsearch` | Indices: read, write, names, schemas, reindex | `ElasticsearchTarget` |
| `src/Pbar6.IndexNames` | Your own code that calculates an index name | `OrderSize` |
| `src/Pbar6.Kafka` | Topics: send, keep, look | `KafkaTopic` |
| `src/Pbar6.Files` | Files as a source | `FileRecordSource` |
| `src/Pbar6.Hermetic` | The checks that compare data sources | `ChainInspector` |
| `src/Pbar6.Grafana` | Slows a run down when a database has much to do | `GrafanaLoadSignal` |
| `src/Pbar6.Tool` | The command `pbar`: `new`, `check`, `deploy` and others | `DeployCommand` |
| `src/Pbar6.Web` | The web pages, and the workers that start the schedules | `CommandCatalog` |
| `src/Pbar6.Laptop` | Made-up databases for a laptop, and `simulate` | `SimulateCommand` |
| `src/Pbar6.LaptopServer` | The playground | `ServeCommand` |
| `src/Pbar6.TestData` | Made-up orders for the playground and the tests | `MadeUpData` |
| `src/Pbar6.MadeUp` | The made-up records of `pbar test` | `MinuteSource` |

## Where to change what

| Something about | Look at |
| --- | --- |
| A word in scripts, such as `.Where` or `.Upsert` | `FlowBuilder`, and then `ScriptAssembler` |
| The text or the options of a command | The class with its name, such as `RunCommand` or `TryCommand` |
| `run --full` | `FullWay` |
| Dates, and "how many records is too many" | `RunRequest`, `RunSize` |
| Who may start something in production, and the questions before it | `PersonGate`, `PersonQuestion`, `ProductionGate` |
| When something may be deleted | `DeletePermission`, `SweepStep` |
| Places that must not share data | `PlacesApart` |
| `pbar test` | `TestStep`, `RunTest`, `ScheduleTest` |
| Speed | `ParallelismTuner`, `SpeedLimiter`, `LoadFollower` |
| A setting | `ExecutionConfiguration` for runs, `PlatformSettings` for the rest |
| What `fields` says about an index | `IndexFieldInspector` |
| Which index a document belongs into | `IndexNaming`, `IndexFamilyReader` |
| Renamed fields, a reindex | `IndexSchemas`, `NextIndexFollower` |
| A table with partitions by date | `PartitionGuide` |
| The own tables of pbar | `TaskTables`, `MemoryShelf`, and `RunShelf` for the runs |
| What `pbar new` writes | `ScriptTemplates` |
| Jobs in OpenShift | `JobWriter`, `OpenShiftCluster` |
| A form on the web pages | `CommandCatalog` |

The skill `change-platform` has the steps for a change and the rules that must stay true.

## Find something without reading everything

Every class has a file of its own with the same name. This finds one:

```bash
git ls-files "src/*GuardedWriter.cs"
```

The names of the tests say what pbar promises. This shows all promises about a subject, and the test shows how it works:

```bash
git grep -h 'new("' -- tests | grep -i "read-only"
```

Then run only these tests: `dotnet run --project tests/Pbar6.Tests -- "read-only"`.
