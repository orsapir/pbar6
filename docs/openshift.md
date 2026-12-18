# OpenShift

Build the image of a script:

```powershell
dotnet publish scripts\orders-details -t:PublishContainer -p:ContainerRegistry=YOUR-REGISTRY -p:ContainerImageTag=COMMIT
```

Write the settings of the place into one file:

```powershell
.\pbar6 settings --json --on production > settings.json
```

Start a small run:

```powershell
helm install orders-details-small deploy\helm\pbar6 --set image=YOUR-REGISTRY/pbar6/orders-details:COMMIT --set pods=1 --set "arguments={--first,1000}" --set "secrets={orders-db,search}" --set-file settings=settings.json
```

Start the whole run with 8 pods:

```powershell
helm install orders-details-1 deploy\helm\pbar6 --set image=YOUR-REGISTRY/pbar6/orders-details:COMMIT --set pods=8 --set "secrets={orders-db,search}" --set-file settings=settings.json
```

- Every run is its own release, so runs never replace each other.
- `--set pods=20` with `helm upgrade` adds pods to a run.
- `--set "arguments={--variant,archive}"` runs a variant.
- `--set mode=check` starts an always-on check.
- With `logging.format` set to `json`, each log line is one JSON object with the run and the worker.
