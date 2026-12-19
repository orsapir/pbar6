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
- `--set mode=store` keeps the messages of a Kafka topic. See [kafka.md](kafka.md).
- With `logging.format` set to `json`, each log line is one JSON object with the run and the worker.

## Slow down without changing the pods

pbar6 never adds or removes pods. The number of pods stays as you set it, and the pods themselves work more or less. So it needs no autoscaler and no extra rights in the cluster.

```json
"execution": { "maxRecordsPerSecond": 5000 },
"dataSources": {
  "orders-db": {
    "type": "oracle",
    "secretFile": "/secrets/orders-db/connection",
    "load": {
      "dashboard": "LINK-TO-THE-GRAFANA-DASHBOARD",
      "slowDown": { "CPU usage": 70 },
      "stop": { "CPU usage": 85 }
    }
  }
}
```

| The database is | All pods together |
| --- | --- |
| calm | get a fixed step faster: 5% of the highest speed, here 250, up to 5,000 records per second |
| above 70 | go at half the speed. If it is still above 70 two checks later, half again |
| above 85 | stand still. They stay alive, and go on by themselves at half the earlier speed when it is below 70 again |
| unknown, because Grafana does not answer | work at a tenth of the highest speed at most. If they were standing still, they wait until Grafana answers |

- This way is called AIMD: add a little, cut by half. TCP uses it too. A run starts at about half of the highest speed, looks every 30 seconds, and finds by itself what the database can take.
- When several runs use the same database, their speeds move toward each other.
- The speed counts for all pods of a run together. With more pods, each one does less.
- Each pod also finds out by itself how many batches it can do at the same time.
- Kafka consumers can slow a run down in the same way. See [kafka.md](kafka.md).
- A resting pod still holds the CPU and memory that it requested. When that is a problem, lower `resources.requests`, or use fewer pods.
