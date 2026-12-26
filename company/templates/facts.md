# What we know about our company

Claude reads this file at the start of every session. It holds no passwords.

"How we know" is `found` when a command showed it, `told` when a person said it, or `open` when nobody knows yet.

| Question | Answer | How we know |
| --- | --- | --- |
| **Progress of the setup** | stage 1 | |
| **Packages** | | |
| Address of the NuGet repository in Artifactory | | open |
| Who can upload a package that is missing | | open |
| How people log in to it. Only the way, never the password | | open |
| Which .NET SDK builds pbar6, 8 or newer | | open |
| **Images** | | |
| Address of the image registry, and our folder in it | | open |
| Base image with the same version of ASP.NET Core | | open |
| Image with the same .NET SDK for the pipeline | | open |
| Who can add an image that is missing | | open |
| **GitLab** | | |
| Address and project | | open |
| Tags of our runners, and if they run Windows or Linux | | open |
| Templates that every pipeline has to include | | open |
| **OpenShift** | | |
| Version, and the project for each place | | open |
| How we deploy to load and to production: `oc` by hand, GitLab, or Argo CD | | open |
| Pull secret, labels, limits and other rules | | open |
| Company certificate authority: needed inside the pods or not | | open |
| Pattern of the web addresses | | open |
| **Servers of each place** | | |
| Oracle version | | open |
| Elasticsearch version | | open |
| Kafka version, and its login | | open |
| Grafana address, and the panel for the load of the database | | open |
| **People and rules** | | |
| Who approves a change in production, and when it is not allowed | | open |
| Who gives us a database user for the task tables | | open |

## Decisions

Write each decision in one line, with the date and the reason.
