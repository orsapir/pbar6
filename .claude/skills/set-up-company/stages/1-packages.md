# Stage 1: it builds

Is there a folder `packages` next to the folder `pbar6`? Then begin with it, so that the person can practice today, whatever Artifactory has. **No such folder? That is fine.** The code was brought without compiled files. Leave out the part "First", and go on with "Then: Artifactory".

## The .NET SDK

`look.ps1` says which one pbar6 uses. Take the first line that fits:

| What is there | Do this |
| --- | --- |
| A zip `dotnet-sdk-...` was brought along | `mkdir -p company/sdk && /c/Windows/System32/tar.exe -xf PATH/dotnet-sdk-*.zip -C company/sdk`. Git Bash has no `unzip`. pbar6 finds the .NET there by itself, and the .NET of the computer stays as it is. |
| .NET 8 on the computer | Nothing. pbar6 takes it, also when there are newer ones |
| Only a newer one than .NET 8 | Nothing. pbar6 fits itself to it. The versions of some packages are others then, and `company/packages.txt` is for .NET 8. What counts is that `./pbar.cmd check` builds |
| Only .NET 7 or older, and nothing was brought along | .NET 7 cannot build pbar6. Look in Artifactory and in the software center of the company for a newer .NET SDK. Otherwise pack again at home with `-WithSdk`, see `company/README.md` |

Write into the facts which one builds pbar6. The image in stage 5 and the pipeline need the same one.

## First: the packages that were brought along

1. The folder `packages` came together with the code. It is usually next to the folder `pbar6`. Write this into `nuget.config`, next to `Pbar6.slnx`:

   ```xml
   <configuration>
     <packageSources>
       <clear />
       <add key="brought-along" value="../packages" />
     </packageSources>
   </configuration>
   ```

2. Run `./pbar.cmd check`. Is every script `right`? Then do stage 2 now, and come back here after it.
3. Never commit this `nuget.config`. Other computers do not have the folder.

When a package is missing here too, you build with another .NET than 8. Go on with Artifactory.

## Then: Artifactory

GitLab and the other computers need the packages from there.

1. Copy `company/templates/nuget.config` over `nuget.config`, and write the real address. The other project usually has it.
2. `<clear />` must stay. Without it, every build also waits for nuget.org.
3. When it needs a login, the person runs this in PowerShell, in this folder, with their own name and token. Fill in the address for them. For an `http://` address, add `--allow-insecure-connections`:

   ```powershell
   .\company\dotnet.cmd nuget add source ADDRESS --name company --username NAME --password TOKEN --configfile "$env:APPDATA\NuGet\NuGet.Config"
   ```

   When it says that the name exists already, `nuget update source company` with the same options changes it.
4. Run `look.ps1` again. The part `NuGet` now shows each package that pbar6 needs.

| It says | Do this |
| --- | --- |
| `there`, or a newer one that fits | Nothing |
| `ANOTHER VERSION` | Below the list, it writes the lines for `company/company.props`. Copy them exactly |
| `MISSING` | See "A package is missing" below |
| A `System.*` package is `MISSING`, or there are `only older ones` | Go on. The Oracle driver brings these packages, and an older driver needs older ones. Only when `./pbar.cmd check` fails with `NU1101` or `NU1102`, the package is really needed |
| `NOT KNOWN` | The login is missing, or the address or the login is wrong. It says which. This does not mean that a package is missing |

5. Run `./pbar.cmd check`, then all tests of stage 2 again: they show if another version works. `docs/versions.md` says which old versions were tested. Write the decision into the facts.

The three `Serilog` packages belong together, so an older one of them often needs older ones of the others too.

## A package is missing

1. No folder `packages`? Then somebody with internet downloads exactly these files from nuget.org, with the versions in `company/packages.txt`. Show the person the list, only with the ones that are missing.
2. Someone who may upload puts the missing `.nupkg` files into Artifactory. Write them a message with the exact names. Ask first if the company must check new packages.
3. Until then, the computers can use a folder with these files. A shared folder in `value` works for the whole team. GitLab can't use it, so stage 3 waits. Go on with stage 4.

## When the build fails

| Message | Reason |
| --- | --- |
| `NU1101` or `NU1102` | The package or this version is not in the source. For a `System.*` package, choose an older Oracle driver, or bring the package along |
| `NU1301` | The address does not answer, the login is missing, or the certificate is not trusted |
| `NU1302` | The address starts with `http://`. Ask for the `https` one. If there is none, add `allowInsecureConnections="true"` to the source |
| `NU1605` | Two packages do not fit together. The line with `>=` says which one wants a newer version. Choose an older version of that one too, or bring the newer package along |
| `NETSDK1045` or `A compatible .NET SDK was not found` | There is only .NET 7 or older. See the first part of this page |

## Proof

`./pbar.cmd check` says `right` for every script, with the packages of Artifactory.
