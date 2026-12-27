---
name: new-data-source-type
description: Adds a new type of data source to pbar6, such as Iceberg, PostgreSQL, MongoDB, S3 or RabbitMQ, so that scripts and checks can use it. Use it when someone wants pbar6 to work with a kind of database, file or service that `pbar sources --types` does not list. For another server of a type that exists already, use add-data-source.
---

# Add a new type of data source

A new type is one new project. Nothing that exists has to change, except three lists of projects.

1. **Check that it is new.** Run `./pbar.cmd sources --types`. When the type is there, stop and use the skill `add-data-source`.
2. **Choose what it must do.** Ask the person when you do not know.

   | The data source can | Write a class that implements | Example to read |
   | --- | --- | --- |
   | List all records in the order of their IDs | `IRecordSource` | `src/Pbar6.Files/FileRecordSource.cs` |
   | Only answer a question for an ID | `IRecordReader` | `src/Pbar6.Scripting/Apis/ApiRecordReader.cs` |
   | Only receive messages | `IMessageTopic` | `src/Pbar6.Kafka/Topics/KafkaTopic.cs` |
   | Be changed by scripts | `IRecordTarget` too | `src/Pbar6.Sql/Tables/SqlRecordTarget.cs` |
   | Understand SQL | Nothing of these. Extend `SqlDialect` | all of `src/Pbar6.Oracle` |

3. **Create the project.** Copy the folder `src/Pbar6.Files` to `src/Pbar6.TYPE`, without `bin` and `obj`. Rename the `.csproj` file. The name must start with `Pbar6.`, because pbar6 finds types by this name.
4. **Write the classes.** Change one class after the other, in this order: the connection, the type, the source, the target if there is one, the reference, the module. Keep one class in each file.
5. **Tell the projects.** Add the new project in these places:
   - `company/dotnet.cmd sln add src/Pbar6.TYPE/Pbar6.TYPE.csproj --solution-folder src`
   - `scripts/Directory.Build.props`: one `ProjectReference`, and one static `Using` for the class that scripts call
   - `src/Pbar6.Tool/Pbar6.Tool.csproj` and `tests/Pbar6.Tests/Pbar6.Tests.csproj`: one `ProjectReference` each
6. **Prove it.** Add a test to `tests/Pbar6.Tests/Suites/Sources/ContractTests.cs`. Use the contracts that are there:
   - `SourceContract.Check` for an `IRecordSource`
   - `ReaderContract.Check` for an `IRecordReader`
   - `TargetContract.Check` for an `IRecordTarget`

   Run `company/dotnet.cmd run --project tests/Pbar6.Tests -- contract`. Every contract must pass. They find missing records, double records, wrong order and late writes.
7. **Try it for real.** Run `./pbar.cmd sources --types`. Add a data source of the new type to `config/places/laptop.json`, run `./pbar.cmd sources`, and write a small script or check with it.
8. **Finish.** Run all tests with `company/dotnet.cmd run --project tests/Pbar6.Tests`, then `./pbar.cmd check`. Add a line to `docs/versions.md`.

Rules for the classes:
- A range starts after `AfterId` and ends with `UpToId`. The record with `AfterId` is not in it, the one with `UpToId` is.
- `ReadNext` returns at most `limit.Records` records. An empty list means that the range is finished.
- The order of the IDs must be the same in every method. The order of the server counts, not the order of C#.
- A target must refuse a write when the record changed since it was read. Answer `ChangedBySomeoneElse`. Put what you need for that into `StoredRecord.ChangeMarker`, such as a version number.
- When the server is busy or the network breaks, throw `TransientProblemException`. pbar6 then tries again. Every other exception stops the run.
- When the data source can tell its columns or fields, implement `IInspectableFields`. Then `./pbar.cmd check --on PLACE` finds scripts that no longer fit. Example: `src/Pbar6.Sql/Tables/TableFieldInspector.cs`.

Rules:
- Ask before you add a NuGet package. The network is closed, so the package must come from the in-house feed.
- Never write a password into a file of this repository.
- Do not change `src/Pbar6.Core` for one type. When it seems necessary, stop and explain why to the person.
- No comments in the code. Use names that explain themselves. At most 7 code files in one folder.
