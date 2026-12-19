# Change a schema without breaking old scripts

## Before the change

Which scripts use a field, a table or an index?

```powershell
.\pbar6 fields country
```

## Does every script still fit?

```powershell
.\pbar6 check --on load
```

It compares every field that a script reads or writes with the real tables and index mappings. It only reads, and it takes seconds. Every script and every variant is checked.

| It says | Meaning |
| --- | --- |
| `right` | The script fits |
| `WRONG` | The script would fail or write wrong data. The line names the field and the index |
| `LOOK` | Probably fine, such as a field that the script adds as a new one |
| `not compared` | pbar6 can't ask this data source for its fields, such as an API |

`pbar6 SCRIPT fields` shows the same for one script.

## When to run it

1. On load, when the new index or the new column is there.
2. On production, after the new index was created and before the reindex job starts.
3. Every night on load and production, in your CI. It ends with exit code 1 when a script no longer fits.

## A new schema version of an index

Every version must be in the settings, with the fields that got another name:

```json
"schemas": {
  "v4": {},
  "v5": { "country": "geo.country", "kind": "channel" }
}
```

Left is the name that scripts use, right is the name in that version. `{}` means that nothing was renamed. Scripts do not change.

pbar6 never reads or writes an index with a version that is not here:

- A new run does not start.
- A run that meets such an index stops before it touches it. Add the version, then start `run` again. It goes on where it was.

## What this does not cover

- Your own pipelines. It only knows the scripts in this repository.
- A field that keeps its name and type but gets another meaning. Only a person knows that, or a check like `orders-hermetic`.
