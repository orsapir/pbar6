# pbar6

pbar6 changes or fills old data with small C# scripts, proves the result, and compares data sources all the time. The command is `pbar`.

## How to type a command

- In your Bash: `./pbar.cmd NAME try --on load`, in this folder, with `/` in every path. The pages in `docs` write `.\pbar`, for people in PowerShell. In your Bash that fails.
- Instead of `dotnet`: `company/dotnet.cmd run --project tests/Pbar6.Tests`. It also finds a .NET that was brought along.
- `check`, `simulate`, `run --full` and the tests can take minutes. Give them 10 minutes of time.

## Read the page, not the code

Everything is explained already. Read the one page that fits before you search in `src`. For a long page, look at its headings first (`grep -n "^#" docs/commands.md`), and read only that part.

| About | Page |
| --- | --- |
| What each command does. Dates, all of time, large runs, no undo | `docs/commands.md` |
| Writing a script. A new field for all old records. Variants | `docs/scripts.md` |
| Wrong or missing data in production | `docs/repair.md` |
| Places, data sources, secrets, own tables, every setting | `docs/settings.md` |
| Comparing data sources, load with production | `docs/checks.md` |
| Sending to Kafka, keeping its messages | `docs/kafka.md` |
| Index names, a reindex, comparing two indices | `docs/reindex.md` |
| A schema that changes | `docs/schema-changes.md` |
| Running in OpenShift, `pbar deploy` | `docs/openshift.md` |
| The web pages, schedules | `docs/ui.md` |
| Which server versions were tested | `docs/versions.md` |
| A new type of database or file | `docs/new-data-source-type.md` |
| How pbar works inside, and where to change what | `docs/how-it-works.md` |
| What to say to Claude Code | `docs/claude-code.md` |
| Packages, images and the setup in the closed network | `company/README.md` |

## This company

@company/facts.md

When `company/facts.md` is missing, or a stage of the setup is still open, and the person wants to run, build or deploy something here, use the skill `set-up-company` first. When you learn something new about this company, write it into that file.

## Rules

- **Never create anything in a database, in Elasticsearch or in Kafka without a yes of the person.** No table, column, index, alias, topic or user, and no test data. pbar6 itself creates nothing either. When its own tables are missing, run `./pbar.cmd init --on PLACE`, show the person the list of what would be created and where, and ask. Only after their yes, run it with `--create`, or give them the file of `--sql pbar6.sql` for their database team.
- **Always ask for the time range: from when until when?** Ask before you create a script, a check or a run, also when the person did not mention it. Never guess it, and never take everything because nobody said anything.
- When pbar6 says LARGE, show the person the numbers and stop. Add `--accept-size` only after their yes to exactly these numbers.
- Never start or plan something that goes on by itself, such as `watch`, `capture` without `--once` or a schedule, unless the person asked for exactly that.
- Look for a fitting skill before you start.
- One script is one folder in `scripts`. Never change `src` for one script.
- No comments in C# code. Names explain themselves. At most 7 code files in one folder.
- Write to the log or `ICommandOutput`, never to the console.
- Addresses, versions and index names belong in `config` or `company`, never in code.
- Never ask for a password and never write one into a file here.
- Before something changes data in production, a person decides.
- After a change of code, run `./pbar.cmd check` and the tests that fit.
