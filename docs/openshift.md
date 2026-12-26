# OpenShift

Each script is one image, and each run is one Helm release. The chart was never installed on a real OpenShift yet, so start on load.

## Once for each place

1. Copy `config/examples/production.json` to `config/places/PLACE.json`, and write your data sources and indices into it.
2. Look at the tables that pbar6 needs with `.\pbar init --on PLACE`, and create them with `--create`, or give the file of `--sql pbar6.sql` to your database team. pbar6 creates nothing by itself.
3. Create one secret for each data source, with the same name as its folder in `secretFile`. The task tables need one too:

   ```powershell
   oc create secret generic orders-db --from-file=connection=PATH-TO-THE-FILE
   ```

   For Oracle the file holds the whole connection string. For Elasticsearch it is `address`, and `password` when there is one.

## Every run

Build the image and send it to your registry:

```powershell
dotnet publish scripts\orders-details -t:PublishContainer -p:ContainerRegistry=YOUR-REGISTRY -p:ContainerImageTag=COMMIT
```

Write the settings of the place into one file. It holds no passwords:

```powershell
.\pbar settings --file settings.json --on production
```

Start a small run:

```powershell
helm install orders-details-small deploy\helm\pbar6 --set image=YOUR-REGISTRY/pbar6/orders-details:COMMIT --set from=2026-12-01 --set until=2026-12-08 --set pods=1 --set "arguments={--first,1000}" --set "secrets={pbar6-tasks,orders-db,search}" --set-file settings=settings.json
```

Look at the result:

```powershell
oc logs job/orders-details-small
```

Start the whole run with 8 pods:

```powershell
helm install orders-details-1 deploy\helm\pbar6 --set image=YOUR-REGISTRY/pbar6/orders-details:COMMIT --set from=2026-12-01 --set until=2026-12-08 --set pods=8 --set "secrets={pbar6-tasks,orders-db,search}" --set-file settings=settings.json
```

`secrets` names every secret that the settings use, also `pbar6-tasks` for the task tables, and `grafana` when you use it.

- `from` and `until` are needed. Without them, Helm installs nothing.
- With more than a million records, the pods start nothing, and their log says how many there are. When you want it, add `--set "arguments={--accept-size}"`.
- Every run is its own release, so runs never replace each other.
- `--set pods=20` with `helm upgrade` adds pods to a run.
- `--set "arguments={--variant,archive}"` runs a variant.
- `--set mode=check --set lastHours=24` starts an always-on check. Each time, it compares the last 24 hours. `lastHours=everything` compares all records.
- `--set mode=store` keeps the messages of a Kafka topic. See [kafka.md](kafka.md).
- With `logging.format` set to `json`, each log line is one JSON object with `time`, `level` and `message`. `Run` and `Worker` say where it comes from. The logs are written with Serilog.

## In a closed network

Let Claude do it with the skill `set-up-company`. [company/README.md](../company/README.md) says how to bring pbar6 in.

Everything that your cluster wants from each pod goes into `company/openshift.yaml`. Both charts read it with `-f company\openshift.yaml`:

| Setting | Meaning |
| --- | --- |
| `labels`, `annotations` | Added to every workload and pod |
| `environment` | More variables, such as a proxy |
| `trustedCertificates` | `true` puts the certificates of the company into the pods |
| `seccomp` | `false` for OpenShift 4.10 and older |
| `podFailurePolicy` | `false` for OpenShift 4.12 and older. Only for runs |
| `pod` | Anything else that belongs into a pod, such as `imagePullSecrets` or `nodeSelector` |

## Slow down without changing the pods

pbar6 never adds or removes pods. The number of pods stays as you set it, and the pods themselves work more or less. So it needs no autoscaler and no extra rights in the cluster.

```json
"execution": { "maxRecordsPerSecond": 100000 },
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
| calm | get a fixed step faster: 5% of the highest speed, here 5,000, up to 100,000 records per second |
| above 70 | go at half the speed. If it is still above 70 two checks later, half again |
| above 85 | stand still. They stay alive, and go on by themselves at half the earlier speed when it is below 70 again |
| unknown, because Grafana does not answer | work at a tenth of the highest speed at most. If they were standing still, they wait until Grafana answers |

- This way is called AIMD: add a little, cut by half. TCP uses it too. A run starts at about half of the highest speed, looks every 30 seconds, and finds by itself what the database can take.
- When several runs use the same database, their speeds move toward each other.
- The speed counts for all pods of a run together. With more pods, each one does less.
- Each pod also finds out by itself how many batches it can do at the same time.
- Kafka consumers can slow a run down in the same way. See [kafka.md](kafka.md).
- A resting pod still holds the CPU and memory that it requested. When that is a problem, lower `resources.requests`, or use fewer pods.
