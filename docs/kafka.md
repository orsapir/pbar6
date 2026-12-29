# Kafka

| I want to | Example |
| --- | --- |
| Send records from a database to a topic | `scripts/orders-events` |
| Keep messages longer than Kafka does | `scripts/orders-events-store` |
| Use the kept messages in a script or a check | [below](#use-the-stored-messages) |

## Settings

```json
"dataSources": {
  "kafka": { "type": "kafka", "connection": "kafka-1:9092,kafka-2:9092" }
},
"topics": {
  "order-events": { "dataSource": "kafka", "topic": "orders.events.v1" }
}
```

With a login, add `username` and `passwordFile`. It uses `SASL_SSL` and `SCRAM-SHA-512`. Another way goes into `options`, which takes every setting of librdkafka:

```json
"options": { "security.protocol": "SASL_PLAINTEXT", "sasl.mechanism": "PLAIN" }
```

| Setting of a topic | When you need it |
| --- | --- |
| `keyField` | The Kafka key is not the record ID, but a field such as `customerId` |
| `partitioner` | The topic has too few messages to find it out: `murmur2` for Java and Flink, `crc32` for C# |
| `fieldNames` | The fields are written as `snake_case` or `PascalCase` |
| `consumers` | Consumers must not fall behind |
| `store`, `idField` | The messages are kept in a table |

## Send to a topic

```csharp
return await Reflow.From(Database("orders-db").Table<Order>("ORDERS"))
    .Send(Topic("order-events"), order => new { order.OrderId, order.Kind, order.Amount })
    .Run(args);
```

All commands work as for a database: `try`, `rehearse`, `simulate`, and `run` with [its dates](commands.md#a-run-always-needs-dates).

- Before it sends, pbar6 looks at the newest messages. A time in milliseconds instead of text is refused, and so is a wrong choice of partitions.
- When a record changes during the run, its newest version is sent again.
- pbar6 remembers what it sent in its own table, not in your messages.

Know this before you send:

- **There is no undo.** Start with a small run: `--first 10`.
- pbar6 never creates a topic. Take the right to create topics away from its user too, because some Kafka servers create a missing topic by themselves.
- **A message can come twice**, after a worker died or when you run a script again. Consumers must accept the same ID twice.
- **Live messages go on.** Your pipeline may send a newer version, and the script an older one a moment later. The second pass sends the newest one again when the database has it.
- **Only JSON.** Avro, Protobuf and a schema registry are not supported.
- Kafka before 3.0 needs the right `IdempotentWrite` for the user. Without it, pbar6 says so.

## Consumers must not fall behind

```json
"execution": { "maxRecordsPerSecond": 5000 },
"topics": {
  "order-events": {
    "dataSource": "kafka",
    "topic": "orders.events.v1",
    "consumers": { "billing": { "slowDownAbove": 50000, "stopAbove": 200000 } }
  }
}
```

The run goes at half its speed when the group `billing` has more than 50,000 unread messages. It pauses above 200,000, and goes on at half the earlier speed when the group is below 50,000 again. The exact steps are in [openshift.md](openshift.md#slow-down-without-changing-the-pods).

- pbar6 looks every 30 seconds, so the number can get higher than the limit before the run reacts. Set the limit lower than what really hurts.
- A group that never read the topic is probably a typing mistake. The run then goes slowly and says so.
- Flink saves its position only with each checkpoint, so its number of unread messages jumps. Set the limits well above one checkpoint.

## Keep messages longer than Kafka

```json
"store": { "dataSource": "orders-db", "table": "ORDER_EVENTS_LOG" }
```

**Nothing is deleted from this table,** so it grows. Your database team can clean it. Or say it here, with `"keepDays": 14`: then `capture` deletes older messages by itself.

```csharp
return await MessageStore.Of("order-events").Run(args);
```

| Command | What it does |
| --- | --- |
| `capture` | Copies every new message, until it is stopped. Claude Code can't start this one |
| `capture --once` | Copies what is there now, then ends |
| `status` | Shows what is stored, what waits, and what was lost |

- The position is saved together with the messages. After a crash, nothing is missing and nothing is there twice.
- After a crash, Kafka waits 45 seconds before another pod gets the partitions. Nothing is lost in that time.
- When Kafka deleted messages before they were copied, the log and `status` say exactly which ones. So let it always run.
- On OpenShift: `pbar deploy orders-events-store capture --on PLACE --pods 2 --most-hours 8760`. After that year it ends, so start it again before. More pods than partitions do not help.

## Use the stored messages

```csharp
Topic("order-events").Stored<Order>()
```

It is the newest message of each record, and works like a table: as a source, in a `.Join`, or in a check:

```csharp
return await Hermeticity.Chain<OrderFacts>("orders")
    .From(Database("orders-db").Table<Order>("ORDERS"), order => new OrderFacts(order.Amount, order.Kind))
    .Then(Topic("order-events").Stored<Order>(), order => new OrderFacts(order.Amount, order.Kind))
    .Run(args);
```

A message without a body means that the record was deleted. With `keepDays`, the table only knows that many days, so compare it with records of that time.

## On a laptop

`pbar playground` has a small Kafka in memory. You need no server.
