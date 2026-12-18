# Let Claude Code do it

Open Claude Code in this repository and say what you need, for example:

> Fill customerName and country in the orders index from the tables ORDERS and CUSTOMERS. Use load first, then production.

| Skill | What it does |
| --- | --- |
| `do-reflow` | Everything: writes the script, proves it on load, opens the pull request, prepares production |
| `new-reflow` | Only writes the script |
| `new-check` | Creates an always-on check |
| `check-diffs` | Judges the differences of a check |

Claude Code stops for a person at two places: the rule of each field, and the start in production.

The skills are plain text in `.claude/skills`. They work with any model, because every step is a command with a clear answer.
