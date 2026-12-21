# Measuring a run and comparing two

A saving you did not measure is a guess, and a cost drop that brings a fix round with it is not a saving. This file
says where the data is, what the report's numbers mean, what to record per slice and how to compare two runs.

## Where the data is

Claude Code writes one transcript per session, plus one per sub-agent:

```
~/.claude/projects/<working directory, "/" replaced by "-">/<session-id>.jsonl
~/.claude/projects/<...>/<session-id>/subagents/agent-<id>.jsonl
~/.claude/projects/<...>/<session-id>/subagents/agent-<id>.meta.json    # agentType, description, model, effort
```

- `/clear` and a new session each start a new `<session-id>.jsonl`, so a build that restarts per phase spans several;
  pass them all to the script.
- One API response can span several transcript lines with the same message id and the same usage; the script counts
  it once.
- Transcripts are deleted after `cleanupPeriodDays` (30 by default). Run the report once the build is done (not from
  inside it, where it costs the orchestrator calls) and save its JSON beside the ledger; it is the record a later
  comparison uses.
- To find a session, list the project folder by time, or grep the transcripts for a phrase of the first prompt.

## What the report says

| Number | Meaning | What to do when it is high |
|---|---|---|
| `read` / `cost_by_bucket.read` | cache reads: the context re-read on every call | shorter runs, less reading, a thinner orchestrator |
| `write_5m`, `write_1h` | new context written once, plus rebuilds after the cache expired | look at `cache_rebuilds`; long waits inside a run |
| `output`, `thinking_tokens` | the answer, including thinking | lower `effort` in the effort table, shorter reports |
| `calls` | API calls, one per response | slices too big; polling; re-reading |
| `peak_context`, `mean_context` | context of the largest and the average call | restart the orchestrator; hand back at a checkpoint |
| `cache_rebuilds` | calls that wrote more than half their context (the first call of every agent counts) | waits longer than the cache lifetime |
| `tool_result_chars` | characters of tool output read, by tool (about four per token) | `Bash` high: whole files and unfiltered output through the shell |
| `unpriced_models` | models without a price | add them with `--prices prices.json` |

Costs use list prices. Compare at list prices even on a subscription: they weigh the buckets and models the way the
API does, which is the best proxy available for how fast a limit is used.

## The per-slice table

For a comparison, build this table afterwards from the saved report and the ledger, matching agents to slices by
their description; the orchestrator keeps only the model and effort columns of `master-sequence.md` during the
build. Each agent's `.meta.json` has an `effort` field, which the report's `--json` prints per agent; check once
that it shows the launch's level and not only the definition's before you rely on it.

```
| Slice | Builder model | Effort B/R | Calls | Peak ctx | Builder $ | Reviewer $ | Findings H/M/L accepted | Fix rounds | Changed lines |
|---|---|---|---|---|---|---|---|---|---|
| 4.1 | sonnet | medium/medium | 96 | 141k | 3.10 | 0.90 | 0/2/1 | 0 | +412 -120 |
| 4.2 | opus | high/high | 118 | 188k | 9.80 | 2.40 | 1/1/0 | 1 | +655 -40 |
```

`--json` gives each agent's `description`, so a brief whose description starts with the slice id ("Slice 4.2 gift
cards") makes the rows easy to match. Changed lines: `git diff --shortstat <before>..<after>` of the landed range.

## Comparing two runs

1. **The same unit.** Cost per landed slice, and per hundred changed lines as a second view. Neither is fair alone:
   a docs slice changes many lines cheaply, a concurrency fix few lines expensively. Group the slices by kind (moves,
   features, docs, sweeps) and compare within a kind where both runs have some.
2. **Quality next to cost.** Per slice: accepted review findings by severity, gate failures, fix rounds, and defects
   a later slice or the live check found. A run that is 50% cheaper and needs one more fix round per three slices may
   still win, but only the numbers say so.
3. **Per role, then per lever.** Builder cost per slice (with model and effort fixed, and with each changed),
   reviewer cost per review, orchestrator mean context and calls per slice, tool output's share of reads. That tells
   which rule earned the saving and which did nothing.
4. **Parallel against one builder at a time:** wall time per landed slice next to tokens per landed slice, and the
   orchestrator's calls per slice. The claim to test is shorter wall time at no more tokens; nothing has measured it
   yet.
5. **Small samples honestly.** With a handful of slices, show every slice, not only a mean, and name what else
   changed: slice kinds, model versions, a machine that crashed, a review that ran twice. Say what the data cannot
   show.
6. **The same prices.** Run both reports with the same script version and price table.
