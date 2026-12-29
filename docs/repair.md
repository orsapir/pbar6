# Repair data in production

For an emergency: some records are wrong or missing, and you know which ones.

## Five rules, also in a hurry

1. **Stop the cause first.** Otherwise the wrong values come back, or the service and the repair overwrite each other.
2. **Count the wrong records** with a question of your own, before and after. pbar6 proves that the data is what the script says. It can't know if the script is right.
3. **There is no undo.** A mistake is corrected with a better script. So look at old and new values before each step.
4. **A small run first.** Look at its records before you start the rest.
5. **A second person** reads the script and some values before and after.

## Which script

**A field is empty or wrong, and the tables know the right value:**

```csharp
return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .DateField(order => order.CreatedAt)
    .Where(order => order.Country == null)
    .Join(Database("crm").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
    .Set(order => order.Country, (order, customer) => customer.Country)
    .Run(args);
```

**An API computes the right value from the document.** `try` and `rehearse` ask it for real too, so it must change nothing when it is asked:

```csharp
return await Reflow.From(Index("orders"))
    .Where(document => (string?)document["riskLevel"] == "unknown")
    .Ask(Api("risk").Post<RiskAnswer>("/risk/score"), document => document)
    .Update(Index("orders"), (document, risk) => new { RiskLevel = risk.Level, RiskScore = risk.Score })
    .Run(args);
```

**Documents are missing here, and the other production has them.** They are copied whole, with every field. `pbar new my-repair --copy other-orders --index orders` writes this:

```csharp
return await Reflow.From(Index("other-orders"))
    .Update(Index("orders"), document => document)
    .InsertMissing()
    .Run(args);
```

**Rows are missing here, and the other production has them.** `pbar new my-repair --copy other-orders-db/ORDERS --table orders-db/ORDERS` writes this, and a record with every column. When a column is forgotten, nothing starts:

```csharp
return await Reflow.From(Database("other-orders-db").Table<Order>("ORDERS"))
    .DateField(order => order.CreatedAt)
    .Update(Database("orders-db").Table<Order>("ORDERS"), order => order)
    .InsertMissing()
    .Run(args);
```

`.InsertMissing()` only adds. `.Upsert()` also overwrites what differs, even when the record here is newer. So use it only together with `.Where(...)`.

**Messages must be sent again:** see [kafka.md](kafka.md#send-to-a-topic). There is no undo, and every reader of the topic gets them. The rest also sends the messages of the small run once more, so the readers must accept the same ID twice.

## Only these records

The broken value is the best way to choose them, as above. When a record does not show that it is wrong, use a list of IDs. This turns a file with one ID in each line into code, so the list belongs to the version of the script:

```bash
{ echo 'public static class WrongRecords { public static readonly HashSet<string> Ids = ['; tr -d '\r' < wrong-ids.txt | sed '/^$/d; s/.*/"&",/'; echo ']; }'; } > scripts/MY-REPAIR/WrongRecords.cs
```

```csharp
.Where(document => WrongRecords.Ids.Contains(document["orderId"]!.ToString()))
```

pbar6 still reads all records between the two dates, so choose dates that fit. With more than a million, it says how many and [asks first](commands.md#a-large-run-asks-first).

## The way

`prod1` is the place that is repaired. Look at the fields and at the wrong records first. This changes nothing:

```powershell
.\pbar my-repair fields --on prod1
.\pbar my-repair try --on prod1 --id 186200 --id 186210
```

Then go [the whole way](commands.md#the-whole-way-with-one-command). `--full` tries, rehearses, and then does a small run with the first 10 records that the script wants. It stops at the first problem. In production it waits after the small run, and shows the ten records with their old and new values:

```powershell
.\pbar my-repair run --on prod1 --from 2026-12-01 --until 2026-12-08 --full --first 10
```

Look at these records without pbar6. When they are right, start the same command without `--full --first 10`. Then count the wrong records again.

- pbar6 [asks twice](commands.md#production-asks-twice) before it changes something in production. Where it can't ask, it starts nothing. On Windows, use PowerShell, not Git Bash.
- **Claude Code can't answer these questions.** When it starts such a command, a window opens on your screen and asks you.
- The rest only starts after a small run of the same version that changed something.
- When it can wait, do it on load first.

## The small run was wrong

Don't start the rest. Keep the text of the small run: it names the ten records and their old values.

Correct the script, and look at the same records with `try --id`. A script that chooses by the broken value, such as `Country == null`, no longer takes them, because they are not empty any more. Then choose them by their IDs too, see [Only these records](#only-these-records).

## The other production

Write it into the place that you repair, and mark it as read only. A script that would copy in the wrong direction is then refused:

```json
"dataSources": {
  "orders-db": { "type": "oracle", "secretFile": "/secrets/prod1-orders-db/connection" },
  "other-orders-db": { "type": "oracle", "secretFile": "/secrets/prod2-orders-db/connection", "readOnly": true }
}
```

Use a login that can only read there too.

## Practice it before you need it

The place `practice` is the playground, but with every gate of production. Its other production is the archive.

```powershell
.\pbar playground
```

In a second terminal, lose some documents, and bring them back with `orders-missing`:

```powershell
Invoke-RestMethod -Method Post http://localhost:9202/playground/lose
```

## What it can't do

- Delete wrong records. It only deletes what it added itself, and only [when you say so](commands.md#nothing-is-deleted-without-your-word).
- Take a message in Kafka back.
- Find a row without a date between two dates. Only a run with [`--everything`](commands.md#a-run-always-needs-dates) takes it.
