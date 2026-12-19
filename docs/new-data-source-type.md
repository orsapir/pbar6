# Add a new type of data source

A new type is a new project. No existing class changes. `src/Pbar6.Files` is the smallest complete example.

| Step | Class in the example |
| --- | --- |
| 1. The connection itself | `FileFolder` |
| 2. Its name, how to connect, and how to find its version | `FilesType`, an `IDataSourceTypeOf<FileFolder>` |
| 3. How to read records | `FileRecordSource`, an `IRecordSource` |
| 4. What a script writes | `FileReference` and `FileConnections` |
| 5. One class that registers the type | `FilesModule`, an `IDataSourceModule` |

Then add the project to `scripts/Directory.Build.props` and `src/Pbar6.Tool/Pbar6.Tool.csproj`. Its name must start with `Pbar6.`, because pbar6 finds modules by that name.

- A source that can only be asked by ID implements `IRecordReader` instead of `IRecordSource`.
- A type that can also be written implements `IRecordTarget`. It must refuse a write when the record changed since it was read.
- Another SQL database needs a class that extends `SqlDialect` and a type like `OracleType`. Reading, writing and task tables then work without more code.

`pbar6 sources --types` shows the new type when everything is right.

`tests/Pbar6.Tests/World/Contracts` has one test for every kind of source. A new type is ready when its contract passes. With Claude Code, the skill `new-data-source-type` does all of this.
