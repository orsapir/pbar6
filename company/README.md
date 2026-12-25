# Bring pbar6 into a closed network

Everything that is different in your company goes into this folder. The code stays the same, so you can take updates later.

## 1. At home, with internet

```powershell
powershell -ExecutionPolicy Bypass -File company\pack.ps1
```

This makes `pbar6-for-work.zip`, with the code, its history, and every NuGet package. Bring it in the way your company allows.

Two things are not in it, because companies usually have their own:
- The .NET 10 SDK for Windows. With `-WithSdk` at the end of the command, it is in the folder `sdk`: a zip that needs no installation. .NET 8 works too, and its packages are inside
- A base image with ASP.NET Core 10, or 8. Only OpenShift needs it

## 2. At work

Unpack the file, and open a terminal in that folder:

```powershell
git clone pbar6.bundle pbar6 --branch main
```

Keep the folder `packages`. Claude needs it when a package is missing in Artifactory.

## 3. Let Claude do it

Open Claude Code in the folder `pbar6` and write:

> /set-up-company

It looks around, asks you only what it cannot find out, and goes through six stages: build, tests, GitLab, servers, image, OpenShift. It writes everything it learns into `company/facts.md`, so you can stop at any time and go on the next day.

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
| `templates` | Examples of the files that Claude fills in |
| `facts.md` | What is known about your company. Claude makes it |
