---
name: add-data-source
description: Adds a database, Elasticsearch cluster, Kafka, API, index, topic or a whole new place such as load or production to the pbar6 settings, or changes one. Use it when someone gives connection details, when an address changes, or when a script must run on another environment.
---

# Add a data source or a place

1. Run `./pbar.cmd sources --types` and `./pbar.cmd settings --on PLACE`. When the place does not exist, copy `config/examples/production.json` to `config/places/PLACE.json` and change it. Ask the person: "Is PLACE production?" and write their answer as `"isProduction": true` or `false`. Never guess it.
2. Add one entry to `dataSources` in `config/places/PLACE.json`. The editor help is in `config/pbar6.schema.json`.
3. For a connection with a password, write only the path of a secret file, with the name of the place in it: `"secretFile": "/secrets/PLACE-NAME/connection"`. Ask the person to create this file. Two places never share one. On OpenShift it comes from a Secret, see `docs/openshift.md`.
4. For an index, also add an entry to `indices`: `dataSource`, `readAlias`, `idField`, `names`, `schemas`, and `dateField` when scripts add documents. `docs/reindex.md` explains them. When the index of a document depends on a calculation, use the skill `index-names`.
   For a Kafka topic, add an entry to `topics`. `docs/kafka.md` explains it.
5. Run `./pbar.cmd sources --on PLACE`. Every data source must answer. When its version is not supported, read `docs/versions.md`.
6. For an index, run `./pbar.cmd indexes NAME --on PLACE`. It must say that all documents belong where they are. When it does not, `names` or `dateField` is wrong.
7. Run `./pbar.cmd check --on PLACE`.
8. For a new place that is not production, offer the skill `test-pbar`.

Rules:
- Use the same names in every place. Scripts name `orders-db`, and each place says which server that is.
- For a new place, name a database of its own in `taskStorage`, and use `./pbar.cmd init --on PLACE` as `CLAUDE.md` says. Never create a table without a yes.
- Never write a password into a file of this repository, and never ask for one in the chat.
- Every place says `isProduction` in its own file. A production place also needs `execution.maxRecordsPerSecond`: begin with 2000.
- When pbar6 says that a place would change data of production, the login or an address is the one of production. Show it to the person. Never write `"readOnly": true` or change `isProduction` only to get past it.
- For production, use a database user that may only read while a script is being written.
