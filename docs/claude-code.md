# Let Claude Code do it

Open Claude Code in this repository and say what you need, for example:

> Fill customerName and country in the orders index from the tables ORDERS and CUSTOMERS. Use load first, then production.

It chooses the skill by itself. You can also name one, such as `/change-schema`.

| When | Skill |
| --- | --- |
| pbar6 is new in your company network, or a package, an image or OpenShift makes trouble | `set-up-company` |
| Data must be filled or repaired, and Claude should do everything | `do-reflow`. In an emergency, it reads [repair.md](repair.md) |
| You only want the script | `new-reflow` |
| Data sources should be compared all the time, or load with production after a change | `new-check` |
| A check shows differences | `check-diffs` |
| A run did not pass, hangs, or wrote wrong data | `fix-run` |
| An index or table gets a new schema, or the reindex is planned | `change-schema` |
| A database, an API, an index or a whole place is new or moved | `add-data-source` |
| Claude should read your own code and learn how your index names work | `index-names` |
| A new kind of database or file should work | `new-data-source-type` |
| Oracle, Elasticsearch, the driver or .NET gets another version | `upgrade-versions` |
| `pbar` should get a new command or option | `new-command` |
| pbar6 itself should do something else new | `change-platform` |
| You want to see that pbar6 works, on load and in small steps | `test-pbar` |

Claude Code stops for a person at three points:

- **The time range.** It always asks from when until when. Without dates, pbar6 starts no run and no comparison, and above a million records it asks again. See [commands.md](commands.md#a-large-run-asks-first).
- **The rule of each field.**
- **Everything that writes in production, and everything that deletes.** pbar6 asks you, and Claude can't answer.

## You never have to type a command

Claude types them. Two things are yours:

- **A run in production.** When Claude starts it, a new window opens on your screen, with the title "pbar asks you". It shows the whole command and asks you twice. Nothing starts before you answered, and closing the window cancels it. When it has ended, tell Claude: it reads what the window said in `window.txt`, on your computer. When no window can open, Claude gives you the line for a terminal of your own. When OpenShift does the work, it can also give you the page in GitLab, where you press a button.
- **Deleting,** in every place. The same window asks you to type DELETE. See [commands.md](commands.md#nothing-is-deleted-without-your-word).
- **What stays open until you stop it,** such as `.\pbar playground` and `.\pbar ui`.

## What Claude may do without a question

`.claude/settings.json` says it, for everybody who opens Claude Code in this folder:

- Everything that only looks starts at once: `fields`, `try`, `rehearse`, `simulate`, `status`, `diffs`, `sources` and so on.
- Everything that changes data asks you each time, also on load: `run`, `retry`, `continue`, `update`, `deploy`, `init --create`, `compare --repair`.
- So does every command that deletes, in pbar6 and outside of it, and every change in `config/places`.

Claude types in Bash, also on Windows. There the command is `./pbar.cmd`, because `.\pbar` only works in PowerShell.

The skills are plain text in `.claude/skills`. They work with any model, because every step is a command with a clear answer.
