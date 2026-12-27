---
name: add-data-source
description: Adds a database, Elasticsearch cluster, Kafka, API, index, topic or a whole new place such as load or production to the pbar6 settings, or changes one. Use it when someone gives connection details, when an address changes, or when a script must run on another environment.
---

# Add a data source or a place

1. Run `./pbar.cmd sources --types` and `./pbar.cmd settings --on PLACE`. When the place does not exist, copy `config/examples/production.json` to `config/places/PLACE.json` and change it.
2. Add one entry to `dataSources` in `config/places/PLACE.json`. The editor help is in `config/pbar6.schema.json`.
3. For a connection with a password, write only the path of a secret file: `"secretFile": "/secrets/NAME/connection"`. Ask the person to create this file. On OpenShift it comes from a Secret, see `docs/openshift.md`.
4. For an index, also add an entry to `indices`: `dataSource`, `readAlias`, `idField`, `names`, `schemas`, and `dateField` when scripts add documents. `docs/reindex.md` explains them. When the index of a document depends on a calculation, use the skill `index-names`.
   For a Kafka topic, add an entry to `topics`. `docs/kafka.md` explains it.
5. Run `./pbar.cmd sources --on PLACE`. Every data source must answer. When its version is not supported, read `docs/versions.md`.
6. For an index, run `./pbar.cmd indexes NAME --on PLACE`. It must say that all documents belong where they are. When it does not, `names` or `dateField` is wrong.
7. Run `./pbar.cmd check --on PLACE`.

Rules:
- Use the same names in every place. Scripts name `orders-db`, and each place says which server that is.
- For a new place, name a database of its own in `taskStorage`, and use `./pbar.cmd init --on PLACE` as `CLAUDE.md` says. Never create a table without a yes.
- Never write a password into a file of this repository, and never ask for one in the chat.
- A production place needs `"isProduction": true`.
- For production, use a database user that may only read while a script is being written.
