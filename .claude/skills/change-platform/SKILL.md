---
name: change-platform
description: Changes pbar6 itself, meaning the code in src, such as a new setting, a new word for scripts, a bug fix or a new safety rule. Use it when a wish cannot be done with a script or the settings alone, because every script and every running reflow depends on this code.
---

# Change the platform

1. **Is it really needed?** One script goes into `scripts`, a new server into the settings, a new kind of database into its own project. Use the other skills for those.
2. **Find the place.** `docs/how-it-works.md` says what happens in a run, and which class to read for what. Read it first, it saves a long search.

   | Wish | Where |
   | --- | --- |
   | New setting | A record in `src/Pbar6.Scripting/Configuration`, always with a `[Description]`. Then run `./pbar.cmd settings --schema` |
   | New command or option | Stop, and use the skill `new-command` |
   | New word for scripts, like `.Join` or `.Upsert` | `src/Pbar6.Scripting/Flows` |
   | How runs work, retry and recover | `src/Pbar6.Core/Execution` |
   | SQL, Elasticsearch, Oracle | `src/Pbar6.Sql`, `src/Pbar6.Elasticsearch`, `src/Pbar6.Oracle` |

3. **Write the test first.** Look for a similar one in `tests/Pbar6.Tests/Suites`, and add yours to the list `All` of its class. See it fail.
4. **Change the code.** Make a small change, and run the new test with `company/dotnet.cmd run --project tests/Pbar6.Tests -- "SOME WORDS OF ITS NAME"`.
5. **Run everything.** `company/dotnet.cmd run --project tests/Pbar6.Tests`, then `./pbar.cmd check`. Run the tests on real databases too when you changed SQL or Elasticsearch requests. `README.md` says how, under Tests.
6. **Explain it.** Change the file in `docs` that a developer would read, and the skill that uses it.

Rules, which the tests check:
- `src/Pbar6.Core` knows no database, no file format and no library of them.
- No comments. Use names that explain themselves.
- At most 7 code files in one folder. Files that belong together get their own folder.
- Write to `ICommandOutput` or the log, never to the console.

Rules that only you can keep:
- pbar6 has two tables, and that is a wish of the team. Never add one. Something new to remember gets its own `KIND` in `PBAR6_MEMORY`, with `MemoryShelf` in `src/Pbar6.Sql/Storage/Memory`.
- Nothing is ever created in a data source by itself. Only `./pbar.cmd init --create` creates tables, and a test checks that. A new column goes into the definition of its table, and `./pbar.cmd init` then offers it.
- A new column in the task tables must also work for runs that started before the change.
- A new setting needs a default that keeps the old behavior.
- pbar6 never deletes in a data source by itself. Only the option `--may-delete` allows it (`DeletePermission`), and a person is asked before.
- Everything that changes production asks a person twice (`PersonGate`), and the pages check both answers on the server.
- Nothing is ever skipped in silence. A record that cannot be done gets a reason that a person understands.
- Never weaken or delete a test to make it pass. Tell the person when a test seems wrong.
