# The pages of pbar6

One address for the whole team: see every run, start every command, and create scripts.

| Page | What it is for |
| --- | --- |
| Runs | Every run of a place, live: progress, speed, time left, workers, and records that need a decision. Stop, continue, retry and accept |
| Scripts | Every script with its code, its runs, and the way from the first look to the whole run |
| Schedules | Scripts that start by themselves, every few minutes or at a time of the day |
| New script | Choose the tables and the index. pbar6 reads the real columns and writes the first version |
| Tools | Test the data sources, check every script, look at indices, compare two indices |
| Test | [Tests pbar itself](test.md) in small steps, with made-up records. Not in production |

The first visit asks for your name. Your team sees it on the scripts you create and the commands you start. **There is no password.** Everybody who can open the address can use it.

## Every script has the same way

The page of a script shows its steps, in order. For a reflow: compare the fields, try, rehearse, simulate, run the first 1,000, run everything. Checks and message stores have their own shorter way.

- A mark shows who did a step and when. It only counts for the script as it is now. After a change of the script, all marks are gone.
- "Do all safe steps" does the steps that change nothing, one after the other, and stops at the first one that does not end well.
- The marks of the safe steps are forgotten when the pod of the pages restarts. Runs are remembered.

The steps are in `src/Pbar6.Web/Commands/Catalog/Workflows.cs`.

## What the pages ask before they start something

- **In production, two questions,** one after the other: the name of the place, and if you are sure. This is for everything that changes data, and for adding, resuming and deleting a schedule. The server checks both answers again.
- **For deleting, one more question, in every place.** Nothing is deleted without the option "delete" in the window and your answer. See [commands.md](commands.md#nothing-is-deleted-without-your-word).
- Pausing a schedule and stopping a run ask nothing.

## Only some dates

The window of `try`, `rehearse` and `run` has "From" and "Until", as a date in your time zone or in milliseconds. "From" counts, "Until" does not. `run` always needs both.

- The database reads only these records. Give the date column an index, or a large table is still slow.
- The dates are saved with the run. Every worker, the second pass, "Continue" and "Retry" use the same ones.
- The script names the date with `.DateField(order => order.CreatedAt)`. For a script that reads an index, `dateField` in the settings is enough.
- Databases without a time zone are read as UTC.

## Schedules

A schedule belongs to one place. It says which script, how often, and which records: the last hours or days. A script without a date can't have one.

- The worker pods start it. Exactly one of them does, and another takes over when it dies.
- Each worker can start two schedules while it also helps runs. With more long schedules than that, add workers.
- If another run of the script is still working on some of the same dates, the next one waits for it.
- After a break, one run covers everything that was missed. So there is no gap in the dates.
- When a start fails, for example because the database is away, it is tried again after 10 minutes with the same dates. The page shows the reason.
- No records in the dates is not a failure.
- In production, a new version of a script needs one passed small run before its schedule works again.
- A schedule never deletes records. What only an older run added and nobody wants any more is shown as an open record.
- To see one work first, [test pbar](test.md): steps 7 to 9 add a schedule, watch it start twice, and pause it.

Besides scripts that change data, checks can compare again and again, and message stores can copy new messages. For a check, choose the last hours too, or every record there is.

## How it works on OpenShift

| Pods | What they do |
| --- | --- |
| 1 for the pages | Shows the pages, and starts the commands |
| `workers`, 2 or more | Rest until a run is active in one of the places. Then they help by themselves |

- It needs no extra rights in the cluster. The pods find the work in the task tables.
- When the pod of the pages restarts, the workers finish the run.
- A worker only helps a run with exactly the same code of the script. Runs of other code stay alone.
- A worker helps one run, and a second one when nobody else works on that. So more workers let more runs go on at the same time.
- Runs that were started with `pbar deploy` or on a computer show up too, and the workers help them. With `run --remote`, a computer only starts the run.

## Deploy it

1. Create the own tables of pbar6 and the secrets of the place, as in [openshift.md](openshift.md#once-for-each-place). The pages create no tables.
2. Build one image. It holds the pages, all scripts, and the settings in `config`:

   ```powershell
   dotnet publish src\Pbar6.Web -t:PublishContainer -p:ContainerRegistry=YOUR-REGISTRY -p:ContainerImageTag=COMMIT
   ```

3. Install it:

   ```powershell
   helm upgrade --install pbar6-load deploy\helm\pbar6-ui --set image=YOUR-REGISTRY/pbar6/ui:COMMIT --set "places={load}" --set "secrets={load-pbar6-tasks,load-orders-db,load-search}"
   ```

4. Find the address:

   ```powershell
   oc get route pbar6-load
   ```

Do steps 2 and 3 again after every merge to `main`. A new script shows up then.

| Setting | Meaning |
| --- | --- |
| `places` | The places that the pages show. Use one release for each environment |
| `productionChanges` | `false` means that production can only be looked at. With `true`, everybody who can open the address can change production data, after answering both questions |
| `workers` | Number of worker pods. They hold their CPU and memory also while they rest |
| `mostCommandsAtOnce` | More commands wait until one has ended |
| `host` | The address. Without it, OpenShift chooses one |

In a closed network, also read [openshift.md](openshift.md#in-a-closed-network).

## Create a script

The deployed pages never run code that nobody has read. So a new script goes this way: create it, open a merge request, let somebody else read it, and merge. The creator is saved in `script.json`.

The button "Open merge request" needs to know your GitLab. Without it, the pages offer a download.

1. In GitLab, open the project, then Settings, Access tokens. Create one with the role Developer and the scope `api`.
2. Put it into a secret. Only the pod of the pages gets it, the workers do not:

   ```powershell
   oc create secret generic pbar6-gitlab --from-file=token=PATH-TO-THE-FILE
   ```

3. Add this to `company/openshift.json`:

   ```json
   "gitlab": { "address": "https://gitlab.example.com", "project": "gateway/pbar6", "secret": "pbar6-gitlab" }
   ```

Protect `main` in GitLab. Then nothing gets in without a person who approves, also not with this token.

## Work on the pages

`.\pbar ui` shows the pages on your own computer with the data of your places. There, a new script is saved into the folder `scripts`, and the code can be changed.

- The server is `src/Pbar6.Web`. The pages are plain files in `wwwroot`, without npm and without a build step.
- A new command of `pbar` needs a form in `src/Pbar6.Web/Commands/Catalog`. A test says so when it is missing.
