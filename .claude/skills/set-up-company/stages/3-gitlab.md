# Stage 3: GitLab checks it

`.gitlab-ci.yml` is ready. It checks every script, runs the tests in four parts, and builds the image on `main`. It only needs to know the runners.

1. Ask the person to create an empty project in GitLab. Then, after their yes:

   ```powershell
   git remote add company ADDRESS-OF-THE-PROJECT
   ```

   ```powershell
   git push company main
   ```

2. Copy `company/templates/gitlab.yml` to `company/gitlab.yml`. Take `image` and `tags` from the `.gitlab-ci.yml` of the other project.
   - A Windows runner without Docker needs only `tags`. Delete the line `image`. The runner needs the .NET SDK, version 8 or newer.
   - A Linux runner needs an image with this SDK and SQLite (`libsqlite3.so.0`). Images based on UBI have SQLite.
   - The job `deploy` needs an image with `oc`. Take the one that the other project deploys with. Without one, delete these two lines for now.
   - When the company has templates that every pipeline includes, add their `include` to this file.
3. When Artifactory needs a login, the person adds a variable in GitLab, under Settings, CI/CD, Variables, masked:
   - Name: `NuGetPackageSourceCredentials_company`
   - Value: `Username=NAME;Password=TOKEN`
4. Until stage 5 is done, the job `image-of-pages` fails or does not start. That is fine.

| Problem | Reason |
| --- | --- |
| The job waits and never starts | No runner has these tags |
| `include` with `exists` is refused | GitLab is older than 14.2. Write the content of `company/gitlab.yml` into `.gitlab-ci.yml` |
| `NU1301` only in GitLab | The variable for the login is missing, or the image does not trust the company certificate |
| Tests fail only on Linux | pbar6 was built and tested on Windows. Show the person the message. This is a real problem of pbar6, so use `change-platform` |

Protect `main` in GitLab: merge only after a green pipeline, and one other person has to approve.
