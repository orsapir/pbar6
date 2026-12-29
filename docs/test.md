# Does pbar work here?

pbar tests itself in 11 small steps, on load. Its records are made up, so your data stays as it is. The test never runs in production.

This only lists the steps, and starts nothing:

```powershell
.\pbar test --on load
```

Then do one step after the other:

```powershell
.\pbar test 1 --on load
```

Each step first says what it does and what it touches. At the end it says PASSED, and shows the command of the next one. Stop whenever you want, and go on later.

| Step | What you see | What it touches |
| --- | --- | --- |
| 1 | Every server of this place answers | only looks |
| 2 | The [two tables of pbar](settings.md#the-tables-of-pbar6) are there | only looks |
| 3 | Three made-up records, before and after | only looks |
| 4 | Played crashes and odd values, in memory | only looks |
| 5 | A small run with 60 made-up records. pbar reads all of them again to check them | the two tables of pbar |
| 6 | The same run again. It must write nothing | the two tables of pbar |
| 7 | A schedule that starts every minute | the two tables of pbar |
| 8 | It starts by itself, twice. This takes about 2 minutes | the two tables of pbar |
| 9 | It is paused, and nothing starts any more. This takes about 1 minute | the two tables of pbar |
| 10 | The small run once more, as a job in OpenShift. Left out when the place has no `openShift` in its settings | one job that ends by itself, and the two tables of pbar |
| 11 | What this test added. It is deleted only when you say so | only what the test added |

- **In the pages:** open "Test" in the menu, and press "Do it" for each step.
- **With Claude Code:** say "test pbar on load". It does one step at a time, and tells you what it saw.
- `.\pbar test all --on load` does steps 1 to 9 one after the other, and stops at the first one that does not pass.

The made-up records are one for each minute of the last hour. Your tables, indices and topics are not used. Only step 1 connects to them, and asks for their version.

**Without any server:** start `.\pbar playground` in a second terminal, and use `--on laptop`. Then everything is on your computer.

## The end

Step 11 shows how many made-up records and schedules are left, and deletes nothing. This deletes exactly them, after you typed DELETE:

```powershell
.\pbar test 11 --may-delete --on load
```

The runs of the test stay in the list of runs, under the name `pbar-test`.

## When a step does not pass

It says why. These are the usual reasons:

| Step | Reason | What to do |
| --- | --- | --- |
| 1 | A server does not answer, or a login is wrong | The line with NO says which one. The login is in the file that `secretFile` names, see [settings.md](settings.md) |
| 2 | The tables are missing. pbar never creates them by itself | `.\pbar init --on load` shows them. Your database team creates them, or you with `--create` |
| 3 to 6 | The script can't be built | Run `.\pbar check`. It says what is missing, such as a package |
| 8 | It did not start by itself | Another program with an old version of pbar may hold the schedule. Do step 9, and then steps 7 and 8 again |
| 10 | OpenShift refuses the job, or finds no image | `.claude/skills/set-up-company/stages/6-openshift.md` has a table with the reasons |

## After the test

It proves that pbar works here. It does not prove your own scripts. Go on in the same small steps with one of them, also on load:

```powershell
.\pbar MY-SCRIPT try --on load --from 2026-12-01 --until 2026-12-02
.\pbar MY-SCRIPT rehearse --on load --from 2026-12-01 --until 2026-12-02
.\pbar MY-SCRIPT run --on load --from 2026-12-01 --until 2026-12-02 --first 10
```

The first two only look. The third one changes ten records at most, and shows them with their old and new values. Look at them in the database before you run more.
