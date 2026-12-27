---
name: set-up-company
description: Makes pbar6 work inside the company network, where packages, images and versions are different. Covers Artifactory and NuGet, the image registry, GitLab pipelines, OpenShift rules, certificates, and the versions of Oracle, Elasticsearch and Kafka. Use it when pbar6 was just brought into the closed network, when `company/facts.md` is missing or has open questions, when a package or an image cannot be found, when a build fails only at work, or when OpenShift refuses a pod.
---

# Make pbar6 work here

The code is finished and tested. Only the things around it are different in this company. Find out what they are, write them into the folder `company`, and prove each stage with a command.

## Every session starts like this

1. When `company/facts.md` is missing, copy `company/templates/facts.md` to `company/facts.md`.
2. Read it. "Progress of the setup" says which stage is next. Trust what it says, and do not ask again.
3. Look around. This changes nothing and shows no passwords:

   ```bash
   powershell -ExecutionPolicy Bypass -File company/look.ps1
   ```

4. Ask the person for the folder of another project of the team that already runs on OpenShift. It answers most questions. Then look again:

   ```bash
   powershell -ExecutionPolicy Bypass -File company/look.ps1 -Repositories PATH-OF-THAT-PROJECT
   ```

5. Write everything you found into `company/facts.md` as `found`.

## The stages

Do one stage at a time, in this order. Read its file first. When its proof works, write the stage into "Progress of the setup", and tell the person in one sentence.

| Stage | File | Proof |
| --- | --- | --- |
| 1. It builds | `stages/1-packages.md` | `./pbar.cmd check` says `right` for every script. First with the packages that were brought along, then with Artifactory |
| 2. It works on this computer | `stages/2-computer.md` | All tests pass, and `./pbar.cmd orders-details try` shows made-up orders |
| 3. GitLab checks it | `stages/3-gitlab.md` | The pipeline of `main` is green |
| 4. It knows the servers | `stages/4-servers.md` | `./pbar.cmd sources --on PLACE` shows a version for each data source |
| 5. There is an image | `stages/5-image.md` | The image is in the registry |
| 6. It runs on OpenShift | `stages/6-openshift.md` | A small run on load has passed with `pbar deploy` |

When somebody else has to do something first, such as adding a package, go on with another stage that does not need it.

## How to ask

- First look, then ask. Never ask for something that a command or a file can show.
- Ask at most five questions at once. For each one, say why you need it and who usually knows it.
- Offer what you found as the answer: "Your other project uses the image X. Use it here too?"
- When the person does not know, write `open` into the facts, and write a short message that they can send to the team that knows it. Name the exact package, version or image.
- Write each answer into `company/facts.md` as `told`, at once.

## Where a difference belongs

| Difference | File |
| --- | --- |
| Where packages come from | `nuget.config` next to `Pbar6.slnx` |
| Versions of packages, the registry, the base image | `company/company.props` |
| Runners and the image of the pipeline | `company/gitlab.yml` |
| What OpenShift wants from every pod | `company/openshift.json` |
| Servers and indices | `config/places/PLACE.json` |
| Everything else that is worth knowing | `company/facts.md` |

Copy the first four from `company/templates` when you need them. They are not in the original project, so a later update never overwrites them.

## Rules

- Never guess an address, a name of an image or a version. A wrong guess looks like a broken network. Find it or ask.
- Never ask for a password, and never write one into a file here. The person logs in, or creates the file or the secret.
- Never use the internet, and never turn off the check of certificates.
- Do not change `src`, `scripts` or `tests` to get through a stage. When nothing else helps, explain why, and use the skill `change-platform`.
- Never delete or weaken a test.
- Never create a table, an index or a topic without a yes for exactly that list. `./pbar.cmd init` shows the list.
- Ask before you push, upload a package or an image, or create something in OpenShift. Say what and where.
- Use load first. Production comes last, and only a person starts something there.
- When something fails twice for the same reason, stop. Show the exact message and what you tried.
