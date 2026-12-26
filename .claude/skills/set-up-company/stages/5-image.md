# Stage 5: there is an image

The build makes the image by itself. It needs no Docker, no Dockerfile and no internet. It only takes the base image from your registry.

1. Copy `company/templates/company.props` to `company/company.props` when it is missing, and write the registry, the folder and the base image.
   - In Artifactory the address has the name of the repository in it. `docker.company.com/team/app` means the registry `docker.company.com` and the folder `team`.
2. Choose the base image. Take the first one that the registry has:

   | Base image | Good to know |
   | --- | --- |
   | The company's own ASP.NET Core 10 image | Usually UBI with the company certificate |
   | Red Hat's UBI image for ASP.NET Core 10 | It has SQLite |
   | `mcr.microsoft.com/dotnet/aspnet:10.0` through the registry | It has no SQLite, so "Simulate" on the pages says that it is missing. Everything else works |
   | None of them | Ask for one. Write a message with these names |

   The image needs the .NET version that you build with. The names above are for .NET 10. For another one, take the image with that number from the same places.
   `pbar deploy` builds the image of a script by itself, from the same file. What follows here builds the image of the pages. It is also the test that the registry works.
3. The person logs in once, in their own terminal, with `podman login` or `docker login`. Without both of them, they set `DOTNET_CONTAINER_REGISTRY_UNAME` and `DOTNET_CONTAINER_REGISTRY_PWORD` in their terminal. In GitLab, these two are masked variables.
4. After their yes, build and send it. `COMMIT` is the output of `git rev-parse --short HEAD`:

   ```powershell
   dotnet publish src\Pbar6.Web -t:PublishContainer -p:ContainerImageTag=COMMIT
   ```

| Problem | Do this |
| --- | --- |
| `CONTAINER1013`, `CONTAINER1005` or a 401 | The login is missing, or may not write into this folder |
| `CONTAINER1015` or `CONTAINER1016` | The name or the tag of the base image is wrong, or the login may not read it. Open the registry in a browser, and copy the exact name |
| `CONTAINER1017`, or the connection was refused | The address of the registry is wrong, or the certificate is not trusted |
| `CONTAINER1011` | The base image is not for Linux on x64 |
| The registry refuses the upload in parts | Set `DOTNET_CONTAINER_REGISTRY_PARALLEL_UPLOAD=false` |
| It may only be built inside OpenShift | Use the way below for the pages. For scripts, let GitLab build them, see stage 6 |

## Build inside OpenShift

```powershell
dotnet publish src\Pbar6.Web -c Release -o publish
```

Copy `deploy\Dockerfile` into the folder `publish`. Then, after the person's yes:

```powershell
oc new-build --name pbar6-ui --binary --strategy docker --build-arg BASE=BASE-IMAGE
```

```powershell
oc start-build pbar6-ui --from-dir publish --follow
```
