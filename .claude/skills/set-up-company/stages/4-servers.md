# Stage 4: it knows the servers

Start with load, or the place that is most like production but may break. Use the skill `add-data-source` for the files. This page only says what is special in a company.

## Versions

`./pbar.cmd sources --on PLACE` shows the version of every server. Compare with `docs/versions.md`.

| Server | Do this |
| --- | --- |
| Oracle 19c or newer | Nothing |
| Oracle 11.2 to 18c | Write `<OracleDriverVersion>2.19.331</OracleDriverVersion>` into `company/company.props`, and do stages 1 and 2 again. When a pod says `ORA-01882`, set `TZ` to `UTC` under `environment` in `company/openshift.json` |
| Elasticsearch 7 or newer, OpenSearch | Nothing. pbar6 adapts by itself |
| Elasticsearch 6 or older | Does not work. Tell the person |
| Kafka 0.11 or newer | Nothing |

## The database for the task tables

pbar6 keeps its work lists in an Oracle of its own user, never in a production schema. Ask the person who manages the databases for a user `PBAR6` with `create session`, `create table`, and room in a tablespace: 20 GB is a good start. Each place needs a user of its own. The connection of load goes into the secret `load-pbar6-tasks`. Name the data source as `taskStorage` in the file of the place. Never name one of the data sources of the team there.

pbar6 creates nothing by itself. Ask before anything is created:

1. Run `./pbar.cmd init --on PLACE`. It changes nothing, and lists every table that is missing.
2. Show the person this list, and the database it would go to. When the command warns about other tables in that database, say so first.
3. Ask: "Shall I create these tables there, or do you want a file for your database team?"
4. After a yes: `./pbar.cmd init --on PLACE --create`. For only some of them, add `--only TABLE` for each. For the file: `./pbar.cmd init --on PLACE --sql pbar6.sql`.
5. Run the first command again. It must say that everything is there.

## Logins

| Server | What is needed |
| --- | --- |
| Oracle | A connection text in a file. For production, a user that may only read while scripts are written |
| Elasticsearch | `username` and `passwordFile`. It needs to read, write and refresh the indices, and to see aliases and mappings. Ask for a user that may **not** create indices, because Elasticsearch makes a missing index by itself when somebody writes to it |
| Kafka | `username` and `passwordFile` mean `SASL_SSL` with `SCRAM-SHA-512`. Copy anything else from the other project into `options`, such as `security.protocol`, `sasl.mechanism` and `ssl.ca.location`. See `docs/kafka.md` |

The person writes the files with passwords. Tell them the exact path. `/secrets/load-orders-db/connection` is `C:\secrets\load-orders-db\connection` on Windows. Every place has its own files, so that a mistake on load can never reach production.

`docs/needs.md` lists all rights, and what pbar6 asks each server. It is made to be sent to the database team.

## Certificates

| Message | Do this |
| --- | --- |
| `The remote certificate is invalid`, `PartialChain` or `UntrustedRoot` on a computer | The company certificate is not installed. Ask the help desk |
| The same inside a pod | `"trustedCertificates": true` in `company/openshift.json`, see stage 6 |
| Kafka says `certificate verify failed` | `ssl.ca.location` in `options` must name the certificate file. In a pod it is `/certificates/ca-bundle.crt` |

## Index names

Use the skill `index-names`, and give it the code of the pipelines, and of the job that reindexes, if there is one. Then `./pbar.cmd indexes NAME --on PLACE` must say that all documents belong where they are.

## Prove it

Use the skill `test-pbar` on load. It goes in small steps, with made-up records: steps 1 to 4 only look, 5 and 6 are a run, 7 to 9 are a schedule. The records of the team stay as they are.
