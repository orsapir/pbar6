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

Claude Code stops for a person at three places:

- **The time range.** It always asks from when until when. Without dates, pbar6 starts no run and no comparison, and above a million records it asks again. See [commands.md](commands.md#a-large-run-asks-first).
- **The rule of each field.**
- **Everything that writes in production.** pbar6 itself refuses that, when Claude Code starts it.

The skills are plain text in `.claude/skills`. They work with any model, because every step is a command with a clear answer.
