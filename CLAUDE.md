# pbar6

pbar6 changes or fills old data with small C# scripts, proves the result, and compares data sources all the time. The command is `pbar`. `README.md` says where everything is.

## This company

@company/facts.md

When `company/facts.md` is missing, or a stage of the setup is still open, and the person wants to run, build or deploy something here, use the skill `set-up-company` first. When you learn something new about this company, write it into that file.

## Rules

- **Never create anything in a database, in Elasticsearch or in Kafka without a yes of the person.** No table, column, index, alias, topic or user, and no test data. pbar6 itself creates nothing either. When its own tables are missing, run `pbar init --on PLACE`, show the person the list of what would be created and where, and ask. Only after their yes, run it with `--create`, or give them the file of `--sql pbar6.sql` for their database team.
- Look for a fitting skill before you start. `docs/claude-code.md` lists them.
- One script is one folder in `scripts`. Never change `src` for one script.
- No comments in C# code. Names explain themselves. At most 7 code files in one folder.
- Write to the log or `ICommandOutput`, never to the console.
- Addresses, versions and index names belong in `config` or `company`, never in code.
- Never ask for a password and never write one into a file here.
- Before something changes data in production, a person decides.
- After a change of code, run `.\pbar check` and the tests that fit.
