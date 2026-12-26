# All commands

`pbar` shows the commands of the tool, and `pbar SCRIPT` shows the commands of that script. `--on PLACE` chooses the place, such as `load` or `production`.

What a command can change:

| Word | Meaning |
| --- | --- |
| nothing | It only reads |
| own tables | The tables of pbar6, which start with `PBAR6_`. Your data stays as it is |
| files | Files on your computer |
| **YOUR DATA** | Your tables, indices or topics |

## The commands that change your data

| Command | What it changes | Can it be undone? |
| --- | --- | --- |
| `pbar SCRIPT run` | Writes the fields of the script, or adds records | Only when the run kept old values, see [below](#undo-is-off-unless-you-ask-for-it) |
| `pbar SCRIPT retry` | The same, for the open records | Only when the run kept old values, see [below](#undo-is-off-unless-you-ask-for-it) |
| `pbar SCRIPT continue` | The same, for a run that was stopped | Only when the run kept old values, see [below](#undo-is-off-unless-you-ask-for-it) |
| `pbar SCRIPT update` | The same, with the new version of the script | Only when the run kept old values, see [below](#undo-is-off-unless-you-ask-for-it) |
| `pbar SCRIPT undo` | Puts the old values back, and removes records that the run added | No, but you can run again |
| `pbar compare OLD NEW --repair` | Adds, overwrites and **deletes** documents in the index NEW, until it is equal to OLD | **No** |

`forget` does not change your data, but after it `undo` is not possible any more. `capture` writes only to its own table of messages.

### In production, only a person changes data

These commands, `accept`, `forget`, `init --create` and every `deploy` ask for the name of the place when a person starts them in a production place. They refuse to start when Claude Code or another program started them, and wherever pbar6 can't ask a person. Claude Code can still use `fields`, `try`, `rehearse`, `status` and `stop` there. The web pages have their own question, and pods in OpenShift work without one.

### A run always needs dates

A new run needs both `--from` and `--until`, also a small one, one on the pages and one of a schedule. So it never changes more than you want.

```powershell
.\pbar orders-details run --on load --from 2026-12-01 --until 2026-12-08
```

- Without them, pbar6 starts nothing. To take everything, name a range that holds everything.
- Only helping needs no dates: `run` in a second terminal joins the run that is active, and takes its dates.
- The script names the date: `.DateField(order => order.CreatedAt)`. This works for tables and files. An index can have `dateField` in the settings instead. For stored Kafka messages, it is the time when the newest message of a record was sent.
- **A row without a date is in no run.** A table can have such rows when its date column may be empty. Look for them once. A file with such a line is refused.
- `try`, `rehearse` and `simulate` change nothing, so dates are optional there. Give the same dates anyway: then you see the records that the run will change.

### A large run asks first

A run has a fixed list of tasks, so it always ends. pbar6 counts the records before it makes the first task. With more than a million records, it only shows the size and starts nothing:

```text
This run is LARGE: it reads 84,210,000 records in about 1,872 tasks, from 2026-11-01 00:00:00 UTC until 2026-12-01 00:00:00 UTC, which is 30.0 days.
```

- Not what you want? Choose fewer days.
- When it is, start the same command with `--accept-size`. Claude Code shows the numbers to a person first, and never adds it alone.
- `execution.askAboveRecords` in the settings changes the limit. With `0`, every run and every comparison asks.
- The number is what pbar6 reads. A `.Where(...)` in the script is not counted, because pbar6 only knows a record after reading it.
- A schedule does not ask at night. Its person already chose the hours.
- `rehearse` and `simulate` ask too, when you give them no dates and the source is that large. They would look through all of it to choose their records.
- `pbar compare OLD NEW` does not ask. It always reads both indices completely, and then ends.

**Only `watch` and `capture` go on until somebody stops them.** Everything else ends by itself. They say so when they start, and Claude Code can't start them. It uses `check` and `capture --once`. In OpenShift, [`deploy`](openshift.md) ends them after a day, or after `--most-hours`.

### The whole way with one command

```powershell
.\pbar orders-details run --on load --from 2026-12-01 --until 2026-12-08 --full
```

It does four steps, and stops at the first one that finds a problem:

1. `try`: shows 5 records before and after
2. `rehearse`: computes about 2,000 records from everywhere, and stops when one of them fails
3. The same with `--first 1000`: a small run with its second pass
4. `run`: everything

- **In production it stops after step 3.** A person looks at the result, and then starts `run`.
- With `--keep-old-values --accept-cost`, the small run and the whole run can both be undone. Each has its own `undo`.
- pbar6 can't know if a new value is what you *want*. When you don't know a script yet, do the steps one by one and look at the values.
- `--first 5000` makes the small run larger. Dates count for all steps.
- It refuses to begin while a run of this script is working.
- Start it once. With [`pbar deploy`](openshift.md), several pods go the whole way together, and a new pod goes on where a dead one was. With `--remote`, the worker pods help with steps 3 and 4.

### Several runs of one script at the same time

They work side by side when their dates don't overlap:

```powershell
.\pbar orders-details run --on load --from 2026-01-01 --until 2026-07-01
```

```powershell
.\pbar orders-details run --on load --from 2026-07-01 --until 2027-01-01
```

- **Dates that overlap are refused.** Two runs never work on the same records.
- The same dates again help the run that is active.
- When several runs are active, `stop`, `continue`, `undo` and the others need `--name`. They show the names.
- All runs of one script share `maxRecordsPerSecond`. So several runs are not faster than one. They are useful when one range is more urgent, or when a long run must not block a short one.

### Start here and let OpenShift work

```powershell
.\pbar orders-details run --on load --from 2026-12-01 --until 2026-12-08 --remote
```

Your computer counts the records, opens the run and then only watches. The worker pods do the work. Close the window whenever you like, the run goes on.

- **The image must have exactly the same code of this script.** So merge the script and deploy the image first. Other code is never mixed into a run.
- If no pod starts within 2 minutes, it tells you why that can be. The run stays open.
- `--remote` also works with `--full`, `continue`, `retry`, `update` and `undo`. `try` and `rehearse` always work on your computer.
- Without `--remote`, your computer works too, and the pods help it.

### Undo is off unless you ask for it

`undo` needs the old value of every record, and saving them is expensive. Before each change, pbar6 writes one more row:

| | Measured with one changed field |
| --- | --- |
| Space in the task database | About 365 bytes for each record and each table or index. A billion records need about 365 GB |
| Time | About 15% longer |

So a run keeps nothing. To be able to undo one, start it with both options:

```powershell
.\pbar orders-details run --on load --from 2026-12-01 --until 2026-12-08 --keep-old-values --accept-cost
```

With only the first option, pbar6 shows the cost for your number of records and starts nothing. Delete the old values with `forget` when you are sure.

Without old values, this is different:

- **A mistake is corrected forward.** Fix the script and run it again. That needs a source which still has the right value.
- **The second pass corrects by itself.** When it finds another value, it reads the source again and writes the right one. The result says how many, and the log shows ten examples. With old values it can tell that somebody else changed the record, and asks a person.
- **What the script no longer wants stays.** This is a field that only an earlier version wrote, or a record that stopped fitting the filter during the run.
- **Added records are remembered during the run,** because a record that is deleted at the source must not come back. These rows are deleted when the run has passed.

## A script that fills or repairs data

| Command | How it works | Changes |
| --- | --- | --- |
| `fields` | Compares every field in the script with the real tables and indices. `--list` asks no database | nothing |
| `try` | Reads 5 records, computes the new values and shows old -> new. `--id ID` chooses the record, `--failed` takes the open ones | nothing |
| `rehearse` | Computes 2,000 records from everywhere in the source and counts what would change | nothing |
| `simulate` | Copies 300 records into memory, and plays crashes, live changes and odd values there. Refused in production | nothing |
| `run` | Splits the work into parts that all pods share. For each record it writes and reads back. A second pass then checks everything again. Needs `--from` and `--until`. `--first 1000` does a small run with the first 1,000 records that the script wants, which production needs first. `--full` does the [whole way](#the-whole-way-with-one-command). `--remote` lets [OpenShift do the work](#start-here-and-let-openshift-work). `--accept-size` is the yes to a [large run](#a-large-run-asks-first) | **YOUR DATA**, own tables |
| `status` | Reads the progress and the open records of the newest run, and of all active ones | nothing |
| `stop` | Marks the run as stopped. All pods finish the batch they are writing, and end | own tables |
| `continue` | Goes on with a stopped run at the same place, with the same script | **YOUR DATA**, own tables |
| `retry` | Does the open records again, with the same version of the script | **YOUR DATA**, own tables |
| `accept` | Marks the open records as accepted. Needs `--by` and `--reason` | own tables |
| `update` | Stops all pods, gives the run your new version of the script, and goes on | **YOUR DATA**, own tables |
| `undo` | Only for a run that was started with `--keep-old-values`. Stops all pods and puts the old values back. A field that somebody changed after the run keeps its new value | **YOUR DATA**, own tables |
| `forget` | Deletes the saved old values of one run. Needs `--name` | own tables |

- `try`, `rehearse`, `simulate` and `run` really ask the APIs of a script. Use only APIs that change nothing when they are asked.
- `RefreshFirst()` in a script refreshes the index, also in `try` and `rehearse`.
- Schedules are on the web pages, see [ui.md](ui.md#schedules).
- pbar6 never creates a table, an index or a topic by itself. When its own tables are missing, every command stops and names `pbar init`.

Dates, for `run`, `try`, `rehearse` and `simulate`: `--from 2026-12-01 --until 2026-12-08`. The first moment counts, the last one does not. A time (`2026-12-01T14:30`, UTC without a zone) or milliseconds work too. The script must name the date with `.DateField(order => order.CreatedAt)`. The database then reads only these records, so give that column an index. For a script that reads an index, `dateField` in the settings is enough.

## A check

| Command | How it works | Changes |
| --- | --- | --- |
| `fields` | The same as above | nothing |
| `check` | Compares all data sources once, and puts equal differences into one group. Needs a time range, see below | own tables |
| `watch` | Does that every 5 minutes, until you stop it. `--minutes` changes it. Needs a time range, see below | own tables |
| `diffs` | Compares now and shows the groups of differences. Needs a time range, see below. When the script saves its differences, it shows the last comparison instead. `--json` is for programs | nothing |
| `trace` | Reads one record from every data source and shows them together. Needs `--id` | nothing |
| `propose` | Saves a verdict for a group: harmless, bad or unsure. Claude Code can do this | own tables |
| `approve` | Turns the verdict into a rule. Only a person does this | own tables |

A check never changes the data that it compares, but it reads all of it. So `check`, `watch` and `diffs` always need one of these, and compare nothing without it:

| Option | It compares |
| --- | --- |
| `--from 2026-12-01 --until 2026-12-02` | These dates |
| `--last-hours 24` | The last 24 hours before each comparison. The right one for `watch` |
| `--everything` | Every record there is |

With more than a million records, they [ask first](#a-large-run-asks-first), just like a run.

## A store of Kafka messages

| Command | How it works | Changes |
| --- | --- | --- |
| `fields` | The same as above | nothing |
| `capture` | Copies new messages into its table, and saves its position together with them. Deletes messages from the table that are older than `keepDays`. Never changes the topic | own tables, and the table in `store` |
| `status` | Counts the messages that are stored, waiting or lost | nothing |

## The tool

| Command | How it works | Changes |
| --- | --- | --- |
| `list` | Reads the `script.json` of every script | nothing |
| `new` | Reads the columns of the real tables and writes the first version of a script, or of a [check](checks.md#compare-load-with-production-after-a-change) with `--compare` | files |
| `check` | Reads the settings of every place and builds every script. With `--on PLACE`, it also compares them with the real tables and indices | nothing |
| `fields` | Asks every script for its fields and searches for the one you named | nothing |
| `sources` | Connects to every data source and asks for its version | nothing |
| `init` | Shows which tables pbar6 needs for itself, what is missing, and the exact statements. `--create` creates them, `--only TABLE` takes just this one, `--sql FILE` writes them into a file for your database team | nothing, or own tables with `--create`, or files with `--sql` |
| `settings` | Shows every setting, what it does and its value. `--file FILE` writes them into one file for OpenShift, and `--schema` writes the help for editors | nothing, or files |
| `indexes` | Finds the real indices behind a name, and looks at 100 documents of each. `--documents NUMBER` looks at more, up to 10,000 | nothing |
| `compare` | Reads both indices completely and shows what differs. Only `--repair` changes something: it copies every document that differs from OLD to NEW, and deletes documents from NEW that OLD does not have | nothing, or **YOUR DATA** with `--repair` |
| `panels` | Reads the panels and their newest values from Grafana | nothing |
| `playground` | Starts databases with made-up data in the folder `laptop-data`. With `--real`, it deletes and fills its own demo users, indices and topic on the servers of this computer | files |
| `deploy` | Builds a script into an image and lets OpenShift do what comes after it: `pbar deploy orders-details run ...`. The job ends by itself, after 24 hours at the latest. `--pods` and `--most-hours` change that, `--link` only prints the page in GitLab that does the same, and `--folder` builds the image and writes the job into a file. See [openshift.md](openshift.md) | nothing, or **YOUR DATA**: the same as the command after it |
| `ui` | Starts the pages of pbar6 on this computer, to work on them. What you start there changes what that command changes | nothing |

About `compare --repair`:

- Run `compare` without `--repair` first. It shows how many documents would be added, overwritten and deleted.
- It works only before the switch to the new index. It refuses when NEW is in use already, when OLD is not in use, and when NEW is not the next version of OLD by the names in the settings.
- It looks again before every 1,000 documents, and stops when the switch happened. Still, do not switch while it works.
