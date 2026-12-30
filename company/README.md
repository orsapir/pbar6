# Bring pbar6 into a closed network

Everything that is different in your company goes into this folder. The code stays the same, so you can take updates later.

## 1. At home, with internet

```powershell
powershell -ExecutionPolicy Bypass -File company\pack.ps1
```

This makes `pbar6-for-work.zip`, with the code, its history, and every NuGet package for .NET 8. Bring it in the way your company allows.

**Your computers at work have only .NET 7 or older?** Add `-WithSdk` to the command. Then the .NET of this computer is inside too, about 300 MB more, and nothing has to be installed. With .NET 8 at work, you do not need this.

A base image with ASP.NET Core is not inside. Only OpenShift needs it, and most companies have one.

## 2. At work

Unpack the file, and open a terminal in that folder:

```powershell
git clone pbar6.bundle pbar6 --branch main
```

Keep the folder `packages`. Claude needs it when a package is missing in Artifactory.

Only when you brought .NET along with `-WithSdk`, unpack it into the folder `company\sdk`. `pbar` finds it there by itself, and the .NET of your computer stays as it is:

```powershell
Expand-Archive (Get-Item sdk\*.zip) pbar6\company\sdk
```

## 3. Let Claude do it

Open Claude Code in the folder `pbar6` and write:

> /set-up-company

It looks around, asks you only what it cannot find out, and goes through six stages: build, tests, GitLab, servers, image, OpenShift. It builds with the packages that you brought along first, so you can practice on the same day, whatever Artifactory has. Then it finds out which packages Artifactory has in another version, and chooses the ones that fit. It writes everything it learns into `company/facts.md`, so you can stop at any time and go on the next day.

Have this ready. It saves most of the questions:
- The folder of another project of your team that already runs on OpenShift
- A login with `oc login`, for load
- The name of somebody who may add packages and images to Artifactory

## Later: bring in an update

Pack again at home. At work, in the folder `pbar6`:

```powershell
git pull --no-rebase --no-edit PATH-TO-THE-NEW\pbar6.bundle main
```

Your files in `company` and your places stay as they are.

## What is in this folder

| File | What it is |
| --- | --- |
| `pack.ps1` | Packs everything for the way in |
| `look.ps1` | Looks at packages, versions and OpenShift. It changes nothing and shows no passwords |
| `packages.txt` | Every NuGet package that pbar6 needs |
| `dotnet.cmd` | Runs `dotnet`, with the .NET in `company/sdk` when there is one |
| `templates` | Examples of the files that Claude fills in |
| `facts.md` | What is known about your company. Claude makes it |
