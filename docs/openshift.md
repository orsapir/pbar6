# OpenShift

Put `deploy` in front of a command. Then OpenShift does the work, and your computer may go off:

```powershell
.\pbar deploy orders-details run --on load --from 2026-12-01 --until 2026-12-08
```

```powershell
.\pbar deploy orders-hermetic diffs --on load --from 2026-12-01 --until 2026-12-02
```

It works for every command of every script. pbar builds the script into an image, starts a job with it, and shows what the job says in the first minute. Then it prints how to look at it, and how to stop or pause it.

| Question | Answer |
| --- | --- |
| When does it end? | By itself, when the work is done. OpenShift stops it after 24 hours at the latest. `--most-hours 72` gives it more time. A run goes on where it was with the same command, `--name RUN` instead of the dates |
| Can it take more than I want? | No. It needs the same dates as on a computer, and pbar asks for them before it builds anything. A large run asks first, too |
| What if it does not start? | pbar shows the reason, and pauses the job. So nothing starts by surprise later. It deletes nothing, and prints the command that does |
| Is it tried again? | When a pod dies or a database is away, yes. When pbar6 refuses something, a decision is needed or a login is wrong, no |
| Which code runs? | Exactly the commit in your folder. So commit first. In production it must be merged |
| How many pods? | 2 for a run, 1 for everything else. `--pods 8` changes it. All pods share the work |
| Can it go the whole way? | Yes, with `--full` after `run`: it tries, rehearses, does a small run and then everything. In production it waits after the small run, see [commands.md](commands.md#the-whole-way-with-one-command) |
| Can I see it later? | Yes, for 7 days after its end: `oc get jobs`. The job also says which command it ran, with which settings |
| Who deletes it? | OpenShift, 7 days after its end. A paused one stays until a person deletes it: `oc delete job NAME --namespace PROJECT` |

A comparison that goes on works too: `pbar deploy orders-hermetic watch --on load --minutes 60 --last-hours 24 --most-hours 720` compares every hour for a month, and then ends.

**For a small repair in a hurry, use your computer.** OpenShift is good for many records, for long runs, and when only the cluster reaches the databases. `rehearse` counts the tasks and [suggests OpenShift](commands.md#a-large-run-asks-first) when there are more than 10. Try it on load before you need it.

## In production

A person starts it. pbar [asks twice](commands.md#production-asks-twice), and Claude Code can't answer for you. There are two ways:

- The same command with `--on production`, in a terminal of your own, after `oc login`.
- A button in GitLab, for a team that deploys only there:

  ```powershell
  .\pbar deploy orders-details run --on production --from 2026-12-01 --until 2026-12-08 --link
  ```

  It starts nothing, and prints the address of a page with everything filled in. Open it, type both answers into `PBAR_CONFIRM`, such as `production YES`, and press the button. A pipeline of the branch `main` then builds the script and starts the job. It shows the log, and is green when everything passed. For `watch`, it is green when the comparison has started.

GitLab needs this once:

1. An image with `oc` for the job `deploy`. Write it into `company/gitlab.yml`, see `company/templates/gitlab.yml`.
2. In OpenShift, a service account that may start jobs in that project, and its token. In GitLab, the token as a masked variable `OPENSHIFT_TOKEN`, with the place as its environment.
3. The right to fill in variables, under Settings, CI/CD, Variables. In many projects only maintainers have it.

Only the page starts it. A pipeline that a program or Claude Code starts with the same variables has no such jobs.

**Argo CD or another pipeline:** `--folder FOLDER` builds the image and writes `job.json`, and starts nothing.

## Once for each place

1. Copy `config/examples/production.json` to `config/places/PLACE.json`, and write your data sources and indices into it. `openShift` says where the scripts of this place run. pbar refuses every other cluster:

   ```json
   "openShift": { "server": "https://api.CLUSTER:6443", "project": "PROJECT" }
   ```

   `oc whoami --show-server` prints the address.
2. Look at the tables that pbar6 needs with `.\pbar init --on PLACE`, and create them with `--create`, or give the file of `--sql pbar6.sql` to your database team. pbar6 creates nothing by itself.
3. Create one secret for each data source, with the same name as its folder in `secretFile`. Give each place its own ones. The task tables need one too:

   ```powershell
   oc create secret generic load-orders-db --from-file=connection=PATH-TO-THE-FILE
   ```

   For Oracle the file holds the whole connection string. For Elasticsearch it is `address`, and `password` when there is one. `pbar deploy` says which secrets are missing.
4. Write the registry for the images into `company/company.props`. Claude does it with the skill `set-up-company`, stage 5.

## In a closed network

Let Claude do it with the skill `set-up-company`. [company/README.md](../company/README.md) says how to bring pbar6 in.

Everything that your cluster wants from each pod goes into `company/openshift.json`. `pbar deploy` reads it, and the pages take it with `-f company\openshift.json`:

| Setting | Meaning |
| --- | --- |
| `labels`, `annotations` | Added to every job and pod |
| `environment` | More variables, such as a proxy |
| `trustedCertificates` | `true` puts the certificates of the company into the pods |
| `resources` | CPU and memory of a pod. Without it: 0.5 CPU, 512 MB, and 1 GB at most |
| `seccomp` | `false` for OpenShift 4.10 and older |
| `podFailurePolicy` | `false` for OpenShift 4.12 and older. Then also set `replacementsForDeadPods` to 5, because such a cluster tries again what pbar6 refused |
| `replacementsForDeadPods` | How many pods that died are replaced, 1000 when you say nothing |
| `pod` | Anything else that belongs into a pod, such as `imagePullSecrets` or `nodeSelector` |

With `logging.format` set to `json`, each log line is one JSON object with `time`, `level` and `message`. `Run` and `Worker` say where it comes from. The logs are written with Serilog.

## Slow down without changing the pods

pbar6 never adds or removes pods. The number of pods stays as you set it, and the pods themselves work more or less. So it needs no autoscaler and no extra rights in the cluster.

```json
"execution": { "maxRecordsPerSecond": 100000 },
"dataSources": {
  "orders-db": {
    "type": "oracle",
    "secretFile": "/secrets/prod1-orders-db/connection",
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
