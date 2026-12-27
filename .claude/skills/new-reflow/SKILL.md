---
name: new-reflow
description: Creates a pbar6 script that fills or repairs data, such as a reflow or a backfill. Use it when someone wants only the script. Use do-reflow when Claude should do everything up to production.
---

# Create a reflow script

1. Find out the source, the target, the fields to change and the rule for each field. Ask when one of them is unclear. **Always ask for the time range too: from when until when?** Never guess it. "All of time" is an answer too: then `--everything` stands instead of the two dates.
2. Run `./pbar.cmd settings` for the names of data sources and indices. Run `./pbar.cmd list` and read a similar script in `scripts`. When an old script does the same with other data sources, add a variant to its `script.json` and stop here.
3. Create the folder. Never write the files by hand.
   - Tables to an index: `./pbar.cmd new NAME --table DB/TABLE --join DB/TABLE --index INDEX --owner WHO --about TEXT`
   - Tables to a Kafka topic: the same with `--topic TOPIC` instead of `--index INDEX`. Read `docs/kafka.md` first
   - An index through APIs: `./pbar.cmd new NAME --index INDEX --ask API/PATH --owner WHO --about TEXT`
   - A table and its index together: `./pbar.cmd new NAME --dataset DATASET --owner WHO --about TEXT`
   - A copy of what is missing: `./pbar.cmd new NAME --copy OTHER-INDEX --index INDEX --owner WHO --about TEXT`, or `--copy OTHER-DB/TABLE --table DB/TABLE`
4. Edit `Program.cs`: keep only the wanted fields and write the rules. Keep only the needed properties in the row records. Write `?` behind a type that can be empty.
5. Run `try`, `rehearse` and `simulate`, each with `--from DATE --until DATE`. Show the person the values before and after, fields that would become empty, failures and odd values, and how many records are in this time range. Fix the script until they agree.
6. **A run always needs dates, so every script names one:** `.DateField(...)`. When the new script says `NameTheDateHere`, or the date that pbar6 chose looks wrong, ask the person which column says when a record belongs to a range. Ask also if that column can be empty, because only a run with `--everything` takes a row without a date. An index can have `dateField` in the settings instead. Keep a property for the column by which the table is partitioned, even when the rule does not need it: pbar6 is then much faster. `./pbar.cmd NAME fields` says LOOK when it is missing.
7. Run `./pbar.cmd check`.

Rules:
- When pbar6 says LARGE, show the person the numbers and stop. Add `--accept-size` only after their yes to exactly these numbers.
- Every script is one folder in `scripts`. Never change `src` for one script.
- Never write a real index name in a script. Names, versions and renamed fields belong in the settings.
- No comments in the code. Use names that explain themselves.
- Do not compute a field from its own old value. pbar6 refuses that, because a record can be done twice.
- Use `AllowNewFormat` only when the person says that the format should change.
- Messages in Kafka can't be taken back. Tell the person before the first run, and ask if the consumers accept the same ID twice.
- `Update` changes existing records. `.Upsert()` also adds missing ones. `.InsertMissing()` only adds.
