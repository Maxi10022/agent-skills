# Marten and Wolverine

Seen with Marten 9 and Wolverine 6. Check a member against your version before you rely on it.

## Events, documents, messages, services

| Take | For |
|---|---|
| an event stream | what has a history somebody asks for: who changed access, how a loan ended. A handful of events per stream |
| a plain document | everything else: logs, caches, counters, rows that change often. Thousands of events per job only cause contention |
| a durable message | work that must survive a restart |
| a service call | work a caller waits for. A queue in between adds a second timeout and nothing else |

- **Endpoints** are one `<Name>Endpoint` class per file and stay thin: check, call the slice's service, shape the
  answer.
- **Each slice configures its own** documents, projections and queues with `services.ConfigureMarten(...)` and
  `ConfigureWolverine(...)` inside its `Add<Slice>()`.
- **Time and ids** come from `TimeProvider`: `Guid.CreateVersion7(time.GetUtcNow())`. Ids then sort by time, and tests
  hold the clock.

## What a rename breaks

- **Wolverine stores a message under its full type name**, namespace included. Messages queued before a move are
  stranded after it. Empty the queue first, or give the message a fixed name with `[MessageIdentity("...")]`. Ask
  whether anything is deployed: without data the question is moot.
- **Marten takes table names and event aliases from the type's name**, but stores an event's full .NET name too and goes
  by that for types it wasn't told about. Register every event with `Events.AddEventTypes(...)`, and a move is safe. A
  renamed document or event is a migration.
- **Projections, tags and sources derived from a namespace** follow the folders. Commit their change separately, because
  callers see it.

## Traps

- Never name an aggregate's member `Version`: Marten writes the stream's version into it.
- Write an index in the words Postgres returns (`substr(...)`, not `left(...)`), or it is rebuilt at every start.
- Postgres refuses U+0000 in `jsonb`. Strip it from text that comes from outside.
- `QueueSqlCommand` with a `select` shifts the results Marten reads. Queue only commands that return no rows.
- An outbox message can run before its sender's handler has ended. Code that drops a "second" message for the same thing
  loses the next one.
- Wolverine binds a `[FromQuery]` record through its constructor only.
- Assembly scanning finds endpoints and handlers whether or not the slice was registered.
