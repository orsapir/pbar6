# Which versions work

You do not have to know your versions. This asks every server:

```powershell
.\pbar sources --on load
```

GitHub starts all tests of pbar6 against real servers, for each line of these tables: a run with crashes, comparisons, messages, undo. The file `.github/workflows/versions.yml` says how.

## Servers

| Tested together | Oracle driver |
| --- | --- |
| Oracle 11.2, Elasticsearch 7.0, Kafka 1.1 | 2.19 |
| Oracle 18, Elasticsearch 7.17, Kafka 2.8 | 2.19 |
| Oracle 21, Elasticsearch 8.18, Kafka 3.9 | 3.21 |
| Oracle 21, Elasticsearch 8.18, Kafka 3.6 | 23.26 |
| Oracle 23, OpenSearch 2.19, Kafka 4.0 | 23.26 |

Oracle 19c was not there to test. It lies between 18, which passed with an old driver, and 21, which passed with newer ones.

| Server | Works | Does not work |
| --- | --- | --- |
| Oracle | 11.2 and newer. Below 19c, choose an older driver, see below | |
| Elasticsearch | 7.0 and newer. pbar6 asks for the version, and leaves out what an old server does not know | 6 and older, because they want a type in every request |
| OpenSearch | 2 | |
| Kafka | 1.1 and newer. From 0.11 on it should work | |

## .NET and libraries

| Tested together | |
| --- | --- |
| .NET 8 | Libraries of 2023: Oracle driver 3.21, Kafka client 2.3, Serilog 3.1 |
| .NET 8, 9, 10 and 11 | The newest libraries |
| .NET 10 | Old libraries: Oracle driver 2.19, Kafka client 1.9, Serilog 2.12 |

- pbar6 takes the .NET SDK 8 of the computer. Only when there is none, it takes the next newer one, and fits itself to it. There is nothing to set.
- Microsoft ended the support of .NET 8 in November 2026, so it gets no more security updates. To move on, write the new number into `global.json`, for example `10.0.100`.
- **.NET 7 and older cannot build it.** Your services can stay on .NET 7, because pbar6 is a program of its own. `company\pack.ps1 -WithSdk` brings a .NET along that needs no installation, see [company/README.md](../company/README.md).
- Choose other versions of a library in `company/company.props`. The skill `set-up-company` does that.

## Oracle 11.2 to 18c

The SQL uses nothing newer than 11.2. Only the driver decides. Oracle supports the current driver with 19c and newer, and the driver line 2.19 with 11.2 and newer. Write this into `company/company.props`:

```xml
<OracleDriverVersion>2.19.331</OracleDriverVersion>
```

- When a pod on Linux says `ORA-01882: timezone region not found`, give it the variable `TZ` with the value `UTC`.
- Oracle 11.2 does not say how many rows of a large statement were changed. So pbar6 sends the rows one by one there, which is slower.
- A slow question can't be cancelled with a driver before 23. pbar6 then waits until it ends, and stops after that.
