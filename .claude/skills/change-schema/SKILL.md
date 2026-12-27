---
name: change-schema
description: Prepares pbar6 for a changed schema, so that no old script breaks. Covers a new Elasticsearch schema version, the reindex every three months, renamed or removed fields, changed index names and changed table columns. Use it before somebody changes a schema, when a reindex is planned, or when `pbar check` says that a script does not fit.
---

# Change a schema without breaking scripts

Do this before the schema changes on production.

1. **Who uses it?** For every field, table or index that changes, run `./pbar.cmd fields NAME`. Show the person the list. For a line with LOOK, read the `Program.cs` of that script.
2. **Compare the schemas.** Get the old and the new mapping or table definition. Write a list: renamed, removed, new, other type. Ask the person about every field that you cannot match with certainty. Never guess that two fields are the same.
3. **Change the settings.** In `indices.NAME` of every file in `config/places`:
   - Add the new version to `schemas` with its renamed fields: `"v6": { "country": "geo.country" }`. Left is the name that scripts use, right is the new name.
   - Write `"v6": {}` when no field was renamed.
   - Keep the old versions until no index has them.
   - When the names of the indices change, add a new entry to `names`. When the rule itself changes, use the skill `index-names`.
4. **Change the scripts**, but only for removed fields, other types and table columns. Renamed index fields need no change in a script.
5. **Test on load.** Ask the person to create the new index there. Then run:
   - `./pbar.cmd check --on load`: no script may be WRONG
   - `./pbar.cmd indexes NAME --on load`: all documents belong where they are
   - `./pbar.cmd SCRIPT rehearse --on load` for every script of step 1
6. **Merge first, reindex later.** The change of the settings must be on production before the reindex job starts there.
7. **On production**, run `./pbar.cmd check --on production` after the new index exists, and again after the reindex. It only reads.

Rules:
- WRONG means that a script would fail or write wrong data. Never ignore it, and never add `{}` only to make it go away.
- "new in this index" is normal for a script that adds a field. For an old script it means that its field has disappeared.
- Delete old scripts that nobody needs. Git keeps them.
- Never start a reindex job yourself.
