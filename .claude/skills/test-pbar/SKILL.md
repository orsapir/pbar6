---
name: test-pbar
description: Tests pbar itself in small steps with made-up records, first a normal run and then a schedule, on load and never in production. Use it when somebody asks if pbar works, wants to test or try pbar, has just installed or updated it, or wants to see a schedule start by itself.
---

# Test pbar in small steps

The person should see that pbar works, and never be scared. One small step at a time, and always say what comes next.

1. **Where?** Take the place `load`. When there is none in `config/places`, use the skill `add-data-source` first. To see it without any server, take `laptop`: the person starts `.\pbar playground` in PowerShell first, and keeps it open. Never a place that is production, pbar refuses it.
2. **Show the way.** Run `./pbar.cmd test --on load`. It starts nothing. Tell the person: 11 small steps, all with made-up records, and their data stays as it is.
3. **Steps 1 to 4 only look.** Do them one after the other: `./pbar.cmd test 1 --on load`, then `test 2`, `test 3` and `test 4`. After each one, say in one sentence what it showed.
4. **Steps 5 to 9 write only into the two tables of pbar.** Before each one, say in one sentence what it does, and then start it. Claude Code asks the person each time. Steps 8 and 9 wait for a schedule and take up to 2 minutes, so give the command 10 minutes of time.
5. **Step 10 starts one job in OpenShift.** Ask before. Leave it out when the person does not use OpenShift.
6. **The end.** `./pbar.cmd test 11 --on load` shows what the test left behind, and deletes nothing. Ask: "Shall I delete exactly this? It harms nobody." Only after a yes, run `./pbar.cmd test 11 --may-delete --on load`. pbar then asks the person once more, in a window on their screen. When they say that it has ended, read `window.txt`.
7. **Tell the result in a small table:** the step, and passed or not. Then offer to go on in the same small steps with a script and dates of their choice, on load: `try` and `rehearse`, which only look, and then `run --first 10`, which changes ten records at most.

Rules:
- When a step does not pass, stop there. Show the person the reason it gave. `docs/test.md` has a table under "When a step does not pass". Repair it together, and do the same step again.
- When step 2 says that the tables are missing, show the list of `./pbar.cmd init --on load`, and ask before anything is created, as `CLAUDE.md` says.
- Do not use `test all`, unless the person wants to see everything at once.
- Never use real records for this test, and never change the script `pbar-test`.
