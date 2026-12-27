---
name: new-check
description: Creates an always-on pbar6 check that compares two or more data sources, such as a table, an index or both. Use it when someone wants to know if data is the same everywhere, or wants hermeticity.
---

# Create an always-on check

To compare load with production after a change, read "Compare load with production after a change" in `docs/checks.md`. `./pbar.cmd new NAME --compare` creates that one.

1. When one of the sources is a Kafka topic, its messages must be stored first. See `docs/kafka.md` and `scripts/orders-events-store`.
2. Find out the sources in the order in which the data flows, the fields that must be equal, and the normal delay between them. **Always ask for the time range too: from when until when, or the last how many hours?** Never guess it.
3. Read `scripts/orders-hermetic`. Copy its folder to `scripts/NAME`, and rename the `.csproj` file to `NAME.csproj`.
4. Change `script.json`, the row records and the common record. The common record holds only fields that must be equal.
5. In `Program.cs`, turn the row of each source into the common record. Put known differences in format here, such as a trimmed text. Keep `date:` at each table, with the column that says when a record belongs to a range. Without it, a check can't be limited to dates.
6. Run `./pbar.cmd NAME diffs --from DATE --until DATE`, first for one hour. Show the person how many records it compared, and the groups of differences. Then take their whole time range. When it reads many records, OpenShift can do it: commit, then after their yes `./pbar.cmd deploy NAME diffs --on PLACE --from DATE --until DATE`.
7. Run `./pbar.cmd check`.
8. When it should go on by itself, ask all three: how often, which hours each time, and until when. Then commit, and after their yes to exactly this command, start it in OpenShift, with 5 minutes of time for the command: `./pbar.cmd deploy NAME watch --on PLACE --minutes 60 --last-hours 24 --most-hours 168`. In production, the person starts it: give them the command, or the page in GitLab that it prints with `--link`. When the team uses the pages, "Schedules" there does it too, also at a fixed time.
9. Say how they see the result: the end of `oc logs job/NAME-OF-THE-JOB --namespace PROJECT --tail 40` shows the last comparison. `HERMETIC` means that nothing differs. "Alerts" in `docs/checks.md` says how their log system can warn them.

Rules:
- When pbar6 says LARGE, show the person the numbers and stop. Add `--accept-size` only after their yes to exactly these numbers. Never use `--everything` on your own.
- Never hide a difference in `Program.cs` only because it appears. Propose a rule with the skill `check-diffs`.
- No comments in the code. Use names that explain themselves.
