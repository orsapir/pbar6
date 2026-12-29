# Stage 6: it runs on OpenShift

`docs/openshift.md` says how it works for people. Read it first.

## What the cluster wants

Copy `company/templates/openshift.json` to `company/openshift.json`. Fill it from the part `OpenShift` of `company/found.txt`:

| Found | Write |
| --- | --- |
| `imagePullSecrets` of other workloads | The same under `pod` |
| `nodeSelector`, `tolerations`, `priorityClassName`, `serviceAccountName`, `hostAliases` | The same under `pod` |
| Labels or annotations that every workload has, such as a cost center | The same under `labels` and `annotations` |
| Variables such as `HTTP_PROXY` or `NO_PROXY` | Ask for the values, and write them under `environment` |
| Servers have certificates of the company | `"trustedCertificates": true`. OpenShift then puts the company certificates into the pods |
| OpenShift 4.10 or older | `"seccomp": false` |
| OpenShift 4.12 or older | `"podFailurePolicy": false` and `"replacementsForDeadPods": 5`. Such a cluster tries again what pbar6 refused, also a wrong login |
| `resourcequota` with `limits.cpu` | Every pod needs a CPU limit: `"resources": { "requests": { "cpu": "500m", "memory": "512Mi" }, "limits": { "cpu": "1", "memory": "1Gi" } }` |
| `resourcequota` in general | Count: the pods of a run have to fit in |

## Scripts

1. Write `openShift` with `server` and `project` into the file of the place. `oc whoami --show-server` and `oc project` print both.
2. The person creates the secrets. `docs/openshift.md` has the commands.
3. Commit. Then look at the job before anything is created:

   ```bash
   ./pbar.cmd deploy pbar-test try --on load --folder deployment
   ```

   ```bash
   oc apply --dry-run=server -f deployment/job.json
   ```

4. After the person's yes, let it look at five made-up records. This changes nothing: `./pbar.cmd deploy pbar-test try --on load`
5. Then the small run with made-up records, which writes only into the two tables of pbar6: `./pbar.cmd test 10 --on load`
6. After that, a script of the person: first `./pbar.cmd deploy SCRIPT try --on load`, then `./pbar.cmd deploy SCRIPT run --on load --from DATE --until DATE --first 1000`. Ask for the dates.
7. Write into the facts that it works. Correct `docs/openshift.md` when something in it was wrong.

| Problem | Reason |
| --- | --- |
| `ImagePullBackOff` | The pull secret is missing in `pod`, or the name of the registry is wrong |
| `forbidden: unable to validate against any security context constraint` | Read which field it names. `"seccomp": false` helps on old clusters |
| `exceeded quota` | A limit is missing or too high, or other pods use all of it |
| `No place for this pod` | No node has room. Ask for less in `resources`, or start fewer pods with `--pods` |
| The pod waits for `certificates` | The cluster does not fill the ConfigMap. Ask for the name of the one that holds the company certificate |
| pbar says that a secret or a login is wrong | The secret holds another text than the file on your computer. The person creates it again |
| A data source does not answer | A network policy or firewall. Ask for the opening with the exact host and port |

## GitLab, when the team deploys only there

1. `docs/openshift.md` lists what GitLab needs once. The person does it.
2. Run `./pbar.cmd deploy SCRIPT try --on load --link`. It starts nothing, and prints a page of GitLab. The person opens it and presses the button.
3. `x509: certificate signed by unknown authority` in the job `deploy`: take the image that the other projects deploy with. It knows the cluster.

## The pages, only when the team wants them

1. Look at the result before anything is created. The chart was never installed on a real cluster, so read it with care:

   ```bash
   helm template pbar6-load deploy/helm/pbar6-ui -f company/openshift.json --set image=IMAGE --set "places={load}" --set "secrets={load-pbar6-tasks,load-orders-db,load-search}" > pages.yaml
   ```

   ```bash
   oc apply --dry-run=server -f pages.yaml
   ```

2. After the person's yes, install it with the same options: `helm upgrade --install` instead of `helm template`, and without `> pages.yaml`. Without Helm, `oc apply -f pages.yaml` does the same.
3. With a quota on `limits.cpu`, `company/openshift.json` also needs `uiResources` and `workerResources`, written like `resources`.
4. Look: `oc get pods`, `oc get events --sort-by=.lastTimestamp`, then open the address from `oc get route`.
5. Offer the button "Open merge request" for new scripts. `docs/ui.md` says how, under "Create a script".

| Problem | Reason |
| --- | --- |
| `CrashLoopBackOff` | `oc logs POD --previous`. Usually a secret or a setting. The message says which |
| The page opens, but a data source does not answer | A network policy or firewall. `oc rsh` shows if the pod reaches the server |

## Production

Only after load works. `"isProduction": true` in the place, `execution.maxRecordsPerSecond`, its own project and its own secrets. pbar6 asks a person twice before everything that changes something there. The pages get their own release, with `productionChanges` left at `false`. Then they can only look.
