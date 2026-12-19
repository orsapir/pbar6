---
name: upgrade-versions
description: Changes the version of a server or a library that pbar6 works with, such as Oracle, Elasticsearch, OpenSearch, Kafka, the drivers or .NET, or finds out if an old version works. Use it before a database upgrade, when `pbar sources` says that a version is not supported, or when someone asks which versions work.
---

# Change a version

1. Run `pbar sources --on PLACE` for every place. Write down the versions that run today.
2. Read `docs/versions.md`. It says what works and what was tested.
3. Change only what is needed:
   - **Any package, only for this company**: the same name in `company/company.props`. It wins over `Directory.Build.props`.
   - **Oracle driver**: `OracleDriverVersion` in `Directory.Build.props`. For servers from 11.2 to 18c the driver must be `2.19.331`.
   - **.NET**: `TargetFramework` in `Directory.Build.props`, `global.json`, `pbar.cmd`, `pbar.sh`, `.github/workflows/check.yml`, and `OutputFolder` in `src/Pbar6.Tool/Repository/ProjectRunner.cs`.
   - **Kafka library**: `KafkaClientVersion` in `Directory.Build.props`. The feed needs `Confluent.Kafka` and `librdkafka.redist` in the same version.
   - **Elasticsearch**: usually nothing. What a server knows is decided in `src/Pbar6.Elasticsearch/Requests/ServerFeatures.cs`.
4. Run all tests: `dotnet run --project tests/Pbar6.Tests`.
5. Run the same tests on a real server of the new version. `README.md` says how, under Tests. Use a test server, never production.
6. Run `pbar check --on load` and one script on load, from `rehearse` to `run`. Then a small one with `run --new --first 1000 --from DATE --until DATE --keep-old-values --accept-cost`, and `undo`.
7. Write into `docs/versions.md` what you tested.

Rules:
- Ask before you download anything. The network is closed, so packages come from the in-house feed.
- Say clearly what was not tested.
- Never write "works" into `docs/versions.md` for a version that nobody tested.
