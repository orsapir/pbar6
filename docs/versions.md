# Which server versions work

You do not have to know your versions. This asks every server:

```powershell
.\pbar6 sources --on load
```

| Server | Works | Tested here | Older |
| --- | --- | --- | --- |
| Oracle | 19c and newer | 23.26 | 11.2 to 18c need an older driver, see below |
| Elasticsearch | 7.0 and newer | 9.5.8 | 6 and older do not work, because they want a type in every request |
| OpenSearch | Should work, because it comes from Elasticsearch 7.10 | Not tested | |
| Kafka | 0.11 and newer should work | 2.8.2 | |

pbar6 reads the version of Elasticsearch and leaves out options that an old server does not know.

## Oracle 11.2 to 18c

The SQL uses nothing newer than 11.2. Only the driver decides. Oracle supports the current driver with 19c and newer, and the driver line 2.19 with 11.2 and newer.

Change one line in `Directory.Build.props`:

```xml
<OracleDriverVersion>2.19.331</OracleDriverVersion>
```

This was not tested with an old Oracle.
