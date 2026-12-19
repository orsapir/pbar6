# The pages of pbar6

One address for the whole team: see every run, start every command, and create scripts.

| Page | What it is for |
| --- | --- |
| Runs | Every run of a place, live: progress, speed, time left, workers, and records that need a decision. Stop, continue, retry, accept and undo |
| Scripts | Every script with its code, its runs, and the way from the first look to the whole run |
| New script | Choose the tables and the index. pbar6 reads the real columns and writes the first version |
| Tools | Test the data sources, check every script, look at indices, compare two indices |

The first visit asks for your name. Your team sees it on the scripts you create and the commands you start. **There is no password.** Everybody who can open the address can use it.

## Every script has the same way

The page of a script shows its steps, in order. For a reflow: compare the fields, try, rehearse, simulate, run the first 1,000, run everything. Checks and message stores have their own shorter way.

- A mark shows who did a step and when. It only counts for the script as it is now. After a change of the script, all marks are gone.
- "Do all safe steps" does the steps that change nothing, one after the other, and stops at the first one that does not end well.
- The marks of the safe steps are forgotten when the pod of the pages restarts. Runs are remembered.

The steps are in `src/Pbar6.Web/Commands/Catalog/Workflows.cs`.

## How it works on OpenShift

| Pods | What they do |
| --- | --- |
| 1 for the pages | Shows the pages, and starts the commands |
| `workers`, 2 or more | Rest until a run is active in one of the places. Then they help by themselves |

- It needs no extra rights in the cluster. The pods find the work in the task tables.
- When the pod of the pages restarts, the workers finish the run.
- A worker only helps a run with the same version of the script. Runs of other images stay alone.
- Runs that were started with `helm` or on a computer show up too.

## Deploy it

1. Create the secrets of the place, as in [openshift.md](openshift.md#once-for-each-place).
2. Build one image. It holds the pages, all scripts, and the settings in `config`:

   ```powershell
   dotnet publish src\Pbar6.Web -t:PublishContainer -p:ContainerRegistry=YOUR-REGISTRY -p:ContainerImageTag=COMMIT
   ```

3. Install it:

   ```powershell
   helm upgrade --install pbar6-load deploy\helm\pbar6-ui --set image=YOUR-REGISTRY/pbar6/ui:COMMIT --set "places={load}" --set "secrets={pbar6-tasks,orders-db,search}"
   ```

4. Find the address:

   ```powershell
   oc get route pbar6-load
   ```

Do steps 2 and 3 again after every merge to `main`. A new script shows up then.

| Setting | Meaning |
| --- | --- |
| `places` | The places that the pages show. Use one release for each environment |
| `productionChanges` | `false` means that production can only be looked at. With `true`, everybody who can open the address can change production data, after typing the name of the place |
| `workers` | Number of worker pods. They hold their CPU and memory also while they rest |
| `mostCommandsAtOnce` | More commands wait until one has ended |
| `host` | The address. Without it, OpenShift chooses one |

In a closed network, also read [openshift.md](openshift.md#in-a-closed-network).

## Create a script

The deployed pages never run code that nobody has read. So a new script goes this way: create it, download it, try it, and open a pull request. The creator is saved in `script.json`.

## Work on the pages

`.\pbar ui` shows the pages on your own computer with the data of your places. There, a new script is saved into the folder `scripts`, and the code can be changed.

- The server is `src/Pbar6.Web`. The pages are plain files in `wwwroot`, without npm and without a build step.
- A new command of `pbar` needs a form in `src/Pbar6.Web/Commands/Catalog`. A test says so when it is missing.
