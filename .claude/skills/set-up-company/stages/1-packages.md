# Stage 1: it builds

## The .NET SDK

`look.ps1` says which one pbar6 uses. Take the first line that fits:

| What is there | Do this |
| --- | --- |
| .NET 8, 9 or 10 | Nothing. pbar6 takes the newest one, and fits itself to it |
| Only .NET 7 or older, and the folder `sdk` was brought along | `Expand-Archive (Get-Item PATH-OF-THAT-FOLDER\*.zip) company\sdk`. `pbar` finds it there by itself. For a `dotnet` command, first type `$env:Path = "$PWD\company\sdk;$env:Path"` in that terminal |
| Only .NET 7 or older, and nothing was brought along | .NET 7 cannot build pbar6. Look in Artifactory and in the software center of the company for the .NET 10 or .NET 8 SDK. Otherwise pack again at home with `-WithSdk`, see `company/README.md` |

Write into the facts which one builds pbar6. The image in stage 5 and the pipeline need the same one.

## Where packages come from

1. Copy `company/templates/nuget.config` to `nuget.config` next to `Pbar6.slnx`, and write the real address. The other project usually has it.
2. `<clear />` must stay. Without it, every build also waits for nuget.org.
3. When it needs a login, the person runs this in their own terminal, with their own name and token:

   ```powershell
   dotnet nuget update source company --username NAME --password TOKEN --configfile "$env:APPDATA\NuGet\NuGet.Config"
   ```

   When it says that the source does not exist there, use `dotnet nuget add source ADDRESS --name company` with the same options.
4. Run `look.ps1` again. The part `NuGet` now shows each package that pbar6 needs.

| It says | Do this |
| --- | --- |
| `there` | Nothing |
| `ANOTHER VERSION` | Choose the newest one with the same first number, and write it into `company/company.props`, see below |
| `MISSING` | Use the file that was brought along, see below |
| `NOT KNOWN` | The address or the login is wrong. Open the address in a browser |

## Another version

Add a line to `company/company.props`. These names exist:

| Package | Line |
| --- | --- |
| `Oracle.ManagedDataAccess.Core` | `<OracleDriverVersion>` |
| `Confluent.Kafka` and `librdkafka.redist`, always the same version | `<KafkaClientVersion>` |
| `Serilog` | `<SerilogVersion>` |
| `Serilog.Extensions.Logging` | `<SerilogExtensionsVersion>` |
| `Serilog.Sinks.Console` | `<SerilogConsoleVersion>` |

The `System.*` packages come with the Oracle driver. It chooses their versions. The three `Serilog` packages belong together, so an older one of them often needs older ones of the others too.

`look.ps1` goes on saying `ANOTHER VERSION` after your decision. That is fine.

`docs/versions.md` says which old versions were tested. When yours is older than those, stage 2 shows if it works. Write the decision into the facts.

## A package is missing

The folder `packages` that came with the code holds every file. Two ways:

1. **Better:** someone who may upload puts the missing `.nupkg` files into Artifactory. Write them a message with the exact names. Ask first if the company must check new packages.
2. **To start today:** a shared folder as a second source. Add it to `nuget.config`, and take it out again later. GitLab needs it too, so this is only for a computer.

   ```xml
   <add key="brought-along" value="PATH-OF-THE-FOLDER" />
   ```

## When the build fails

| Message | Reason |
| --- | --- |
| `NU1101` or `NU1102` | The package or this version is not in the source |
| `NU1301` | The address does not answer, the login is missing, or the certificate is not trusted |
| `NU1302` | The address starts with `http://`. Ask for the `https` one. If there is none, add `allowInsecureConnections="true"` to the source |
| `NU1605` | Two packages do not fit together. The line with `>=` says which one wants a newer version. Choose an older version of that one too, or bring the newer package along |
| `NU1603` | The exact version is missing and NuGet took another one. Write that version into `company/company.props` |
| `NETSDK1045` or `A compatible .NET SDK was not found` | There is only .NET 7 or older. See the first part of this page |

## Proof

```powershell
.\pbar check
```
