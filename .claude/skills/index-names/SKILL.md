---
name: index-names
description: Finds out how the team's own code chooses the Elasticsearch index of a document, and teaches pbar6 the same, with settings or with a small C# class for calculated names. Use it when someone says "look at our index logic", when the index of a new document depends on a calculation, a list, several fields or an age, when a job reindexes old documents to another name, when `pbar indexes` says WRONG, or when documents are put aside because they have no index.
---

# Teach pbar6 our index names

A document that exists is found through the read alias, and is changed where it is. pbar6 needs the names for two things: to add new documents, and to see a job that reindexes while a script runs. Without them, such a job can bring old values back.

1. **Find the logic.** Ask for the folder of the code that writes to Elasticsearch, when you do not know it. Only read there, never change anything. Search for:
   - the fixed part of the index name, such as `orders-`
   - `IndexName`, `indexName`, `getIndex`, `.Index(`, `IndexRequest`, `BulkRequest`, `setIndex`, `alias`
   - date formats such as `yyyy-MM`, `yyyy.MM` and `YYYY`

   Follow every value back to where it comes from, also into settings files, environment variables and database tables. Each place, such as load and production, can have its own.

   **Look for the job that reindexes too,** often a cron job: `_reindex`, `CronJob`, `schedule`. Which names does it read and write, and from which age on?
2. **Write down every case** in one table and show it to the person:

   | When | Index | Where you found it |
   | --- | --- | --- |
   | `createdAt` in the last 3 months | `orders-v4-2026-12` | `OrderWriter.cs:41` |
   | older, `amount` at least 500 | `orders-v4-large-2026` | `OrderWriter.cs:47` |
   | `amount` is missing | not clear, please decide | |

   Always answer these questions in it: Which date field? Which time zone? Does "last 3 months" count the current month? What happens at exactly the limit? What happens when a value is missing, empty, or in capital letters? Wait for a yes. Never guess a case.
3. **Choose the simplest way that covers the table.**

   | The name needs | Use in `pattern` |
   | --- | --- |
   | Year, month, day or quarter of `dateField`, in UTC | `{yyyy}`, `{mm}`, `{dd}`, `{quarter}` |
   | The schema version | `{version}` |
   | A field of the document, as it is | `{kind}` or `{customer.type}` |
   | Another name for the newest days or months | Two entries in `names`, the first one with `lastDays` or `lastMonths` |
   | A calculation, a list or a limit | `{size()}`, with a class from step 4 |
   | Completely own rules, such as another time zone or an own index for some customers | `orders-{version}-{place()}`, with a class that returns the whole rest of the name |

   When no calculation is needed, go to step 6.
4. **Write the class** in `src/Pbar6.IndexNames`, one file for each calculation. It is found by itself, so nothing has to be registered. `OrderSize.cs` is the example:

   ```csharp
   using Pbar6.Elasticsearch.Naming.Calculating;

   namespace Pbar6.IndexNames;

   public sealed class OrderSize : ICalculatedNamePart
   {
       private const double SmallestLargeAmount = 500;

       public string Name => "size";

       public string? Calculate(JsonObject document, DateTime utcNow) => document["amount"]?.GetValue<double>() switch
       {
           null => null,
           >= SmallestLargeAmount => "large",
           _ => "small",
       };
   }
   ```

   - `Name` without brackets is what stands in `{size()}`. Use only letters.
   - `null` means: this document has no index. It is put aside with a reason, and nothing is written.
   - The fields have the names that scripts use, which are the names of the first version in `schemas`.
   - Read text with `GetValue<string>()`, whole numbers with `GetValue<long>()`, other numbers with `GetValue<double>()`, and times with `GetValue<DateTimeOffset>()`.
5. **Write the test.** Copy `SizeDecidesIndex` in `tests/Pbar6.Tests/Suites/Schemas/CalculatedNameTests.cs`, and add yours to the list `All`. Use one line for every row of the table in step 2, also for the limits. Take the expected names from the table or from real documents, never from your own class. Then run `company/dotnet.cmd run --project tests/Pbar6.Tests -- "calculat"`.
6. **Change the settings.** Put the patterns into `indices.NAME.names` in `config/places` for every place, newest documents first, and set `dateField`. Run `./pbar.cmd check`.
7. **Compare with real documents.** This only reads:

   ```bash
   ./pbar.cmd indexes NAME --on load --documents 10000
   ```

   Every index must say that all documents belong there. WRONG names one document, its real index, and the index of your rule. Then your rule is wrong, or the old code had an exception. Look at the document, go back to step 2, and ask the person. Do the same with `--on production`.
8. **Try it on load.** Take a script that adds documents, such as `orders-missing`. Run `rehearse`, then `run --first 1000` with `--from` and `--until`, then step 7 again.
9. **Finish.** Run all tests with `company/dotnet.cmd run --project tests/Pbar6.Tests`, then `./pbar.cmd check`. Show the person the table again, with the result of step 7 for each index. An index without documents proves nothing, so say which rows were not proven.

Mistakes that happen easily when logic moves from other code:
- Java `YYYY` is the year of the week, not the year. At the end of December it is different from `yyyy`.
- Java and C# often use the local time zone. `{yyyy}` and `{mm}` are always UTC. When the old code uses local time, calculate the whole rest of the name, with `TimeZoneInfo`.
- Never use `GetHashCode()`. In C# it gives another number in every process, and it is not the same as `hashCode()` in Java. Write the old formula out, and test it with numbers from real documents.
- The remainder `%` of a negative number is negative.
- Index names are always in small letters. pbar6 changes the value to small letters, but nothing else, such as spaces.

Rules:
- The class only looks at the document and at `utcNow`. No database, no API, no file, no `DateTime.Now`. The same document must always get the same index.
- When the rule needs something that is not in the document, stop and tell the person. The script then has to write that field, or the rule has to change.
- A list of customers or limits that changes often does not belong in the code. Say so, and ask who changes it.
- Never change the code of the team's pipelines, and never create an index or an alias.
- No comments in the code. Use names that explain themselves.
