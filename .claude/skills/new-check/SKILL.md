---
name: new-check
description: Creates an always-on pbar6 check that compares two or more data sources, such as a table, an index or both. Use it when someone wants to know if data is the same everywhere, or wants hermeticity.
---

# Create an always-on check

1. Find out the sources in the order in which the data flows, the fields that must be equal, and the normal delay between them.
2. Read `scripts/orders-hermetic`. Copy its folder to `scripts/NAME`, and rename the `.csproj` file to `NAME.csproj`.
3. Change `script.json`, the row records and the common record. The common record holds only fields that must be equal.
4. In `Program.cs`, turn the row of each source into the common record. Put known differences in format here, such as a trimmed text.
5. Run `pbar6 NAME check`. Show the person the groups of differences.
6. Run `pbar6 check`.

Rules:
- Never hide a difference in `Program.cs` only because it appears. Propose a rule with the skill `check-diffs`.
- No comments in the code. Use names that explain themselves.
