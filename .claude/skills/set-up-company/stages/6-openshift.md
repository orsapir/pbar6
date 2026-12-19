# Stage 6: it runs on OpenShift

## What the cluster wants

Copy `company/templates/openshift.yaml` to `company/openshift.yaml`. Both charts read it with `-f`. Fill it from the part `OpenShift` of `company/found.txt`:

| Found | Write |
| --- | --- |
| `imagePullSecrets` of other workloads | The same under `pod` |
| `nodeSelector`, `tolerations`, `priorityClassName`, `serviceAccountName`, `hostAliases` | The same under `pod` |
| Labels or annotations that every workload has, such as a cost center | The same under `labels` and `annotations` |
| Variables such as `HTTP_PROXY` or `NO_PROXY` | Ask for the values, and write them under `environment` |
| Servers have certificates of the company | `trustedCertificates: true`. OpenShift then puts the company certificates into the pods |
| OpenShift 4.10 or older | `seccomp: false` |
| OpenShift 4.12 or older | `podFailurePolicy: false` and `replacementsForDeadPods: 50`. Otherwise a run with a wrong setting would be started again and again |
| `resourcequota` with `limits.cpu` | Every pod needs a CPU limit, see below |
| `resourcequota` in general | Count: 1 pod for the pages, the workers, and the pods of a run have to fit together |

With a quota on `limits.cpu`, add this to `company/openshift.yaml`, with numbers that fit:

```yaml
resources:
  requests: { cpu: 500m, memory: 512Mi }
  limits: { cpu: "1", memory: 1Gi }
uiResources:
  requests: { cpu: 250m, memory: 1Gi }
  limits: { cpu: "1", memory: 3Gi }
workerResources:
  requests: { cpu: 500m, memory: 512Mi }
  limits: { cpu: "1", memory: 2Gi }
```

## Go

1. The person creates the secrets. `docs/openshift.md` has the commands.
2. Look at the result before anything is created. The charts were never installed on a real cluster, so read it with care:

   ```powershell
   helm template pbar6-load deploy\helm\pbar6-ui -f company\openshift.yaml --set image=IMAGE --set "places={load}" --set "secrets={pbar6-tasks,orders-db,search}" > pages.yaml
   ```

   ```powershell
   oc apply --dry-run=server -f pages.yaml
   ```

3. After the person's yes, install it with the same options: `helm upgrade --install` instead of `helm template`, and without `> pages.yaml`.
   - Without Helm, `oc apply -f pages.yaml` does the same.
   - With Argo CD, the same file or chart goes into its repository.
4. Look: `oc get pods`, `oc get events --sort-by=.lastTimestamp`, then open the address from `oc get route`.
5. On the pages, choose the place, then Tools, then test the data sources.
6. Take a script that the person trusts, and do its steps on the page, up to "Run the first 1,000".
7. Offer the button "Open merge request" for new scripts. `docs/ui.md` says how, under "Create a script".
8. Write the commands that worked into the facts, and correct `docs/openshift.md` when something in it was wrong.

| Problem | Reason |
| --- | --- |
| `ImagePullBackOff` | The pull secret is missing in `pod`, or the name of the image is wrong |
| `forbidden: unable to validate against any security context constraint` | Read which field it names. `seccomp: false` helps on old clusters |
| `failed quota` | A limit is missing or too high |
| The pod waits for `certificates` | The cluster does not fill the ConfigMap. Ask for the name of the one that holds the company certificate |
| `CrashLoopBackOff` | `oc logs POD --previous`. Usually a secret or a setting. The message says which |
| The page opens, but a data source does not answer | A network policy or firewall. `oc rsh` shows if the pod reaches the server. Ask for the opening with the exact host and port |

## Production

Only after load works. Use its own release, with `productionChanges` left at `false`. Then it can only look. A person decides when that changes.
