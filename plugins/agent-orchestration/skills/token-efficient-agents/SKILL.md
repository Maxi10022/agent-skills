---
name: token-efficient-agents
description: Keep the token cost of agent work low without losing quality - why cost grows with context size times calls, a model and effort per role (orchestrator, builder, reviewer, mechanical sweep), short worker runs of one slice each that hand back at a checkpoint, an orchestrator that stays thin and restarts per phase from its ledger, briefs and reports that point to files instead of pasting, reading and command output cut at the source, few wake-ups, and a bundled script that measures every run per agent from Claude Code's session transcripts. Use this whenever you orchestrate sub-agents, write an agent definition or a brief, run a long or multi-session build, work as a delegated builder or reviewer, or when usage limits run out too fast, a run costs too much, or two runs' costs need comparing. Not for the cost of an application's own API calls (prompt caching, batching or model choice in code).
---

# Token-efficient agents

An agent re-sends its whole context on every call. With prompt caching the unchanged part is billed as a cache read,
the new part as a cache write, and the answer as output, so one agent run costs about

```
calls × mean context × read price  +  new tokens × write price  +  output × output price
```

A run twice as long costs more than twice as much, because the number of calls and the mean context both grow. Every
rule below shrinks one of those factors: the price (model and effort), the calls (short runs, few wake-ups) or the
context (read less, print less, restart).

List prices per million tokens, as of November 2026 ([scripts/usage_report.py](scripts/usage_report.py) holds them):

| Model | Input | Cache write 5 min / 1 h | Cache read | Output |
|---|---|---|---|---|
| Opus 5.5 | $4 | $5 / $8 | $0.20 | $20 |
| Sonnet 5.5 | $2 | $2.50 / $4 | $0.10 | $10 |
| Haiku 5.5 (prompts up to 100K) | $0.10 | $0.125 / $0.20 | about $0.01 | $0.50 |

## Where the money went in one build

A 16-hour orchestrated build (one orchestrator, 27 builder runs, 21 reviews, all on Opus) cost $333 at list price:

- **By bucket:** cache reads 57%, cache writes 23%, output 20% (input outside the cache: nil).
- **By role:** builders 73%, reviewers 12%, orchestrator 10%.
- **Builders:** about 135 calls a run, a first call of 36k tokens (system prompt, tool definitions, instruction files,
  skill list), then 1.5k more context per call, peaking at 270k-460k. Tool output, mostly whole files and diffs
  printed through the shell, was 28% of their cache reads; their own tool inputs and messages made up most of the
  rest.
- **Orchestrator:** 310 calls at a mean context of 368k, peaking at 666k, because it ran the whole build in one
  session.

## The levers, biggest first

| Lever | What it saves | Section |
|---|---|---|
| Builders and reviewers on Sonnet unless the slice is hard | half of 85% of the bill | [Model and effort](#model-and-effort-per-role) |
| Runs of about 100 calls, handing back at a checkpoint | about 40% of a 200-call run | [Short runs](#short-worker-runs) |
| Find, then read a range; filter command output | much of the 28% of a worker's reads that is tool output | [Read less, print less](#read-less-print-less) |
| A thin orchestrator, restarted per phase | most of its own 10% | [Thin orchestrator](#a-thin-orchestrator) |
| Only the tools an agent uses; no polling | its baseline on every call; full-context calls | [Baseline and wake-ups](#baseline-and-wake-ups) |

None of them is worth a fix round. A cheap run whose defects need another builder and another review is not cheap;
measure cost per landed slice next to the review findings ([Measure every run](#measure-every-run)).

## Model and effort per role

| Role | Model | Effort | Why |
|---|---|---|---|
| Orchestrator | Opus | medium | rulings and gates need judgment; kept thin, its calls are few and small |
| Builder, ordinary slice: moves, pages, docs, tests, settings | Sonnet | medium | half of Opus in every bucket, and most slices follow a written plan |
| Builder, hard slice: security, concurrency, stored data shapes, protocols, migrations | Opus | medium | a defect there costs more than the run |
| Reviewer | Sonnet, Opus for hard slices | medium | reads one range once against a checklist |
| Mechanical sweep with an exact recipe: rename, reformat, move | Haiku | low | no decisions left to make |
| Search ("where is X used") | Haiku | low | returns paths and line numbers, not judgment |

- **Set both in the agent definition.** In Claude Code, `model:` and `effort:` in the frontmatter of
  `.claude/agents/<name>.md`; without `model:` an agent inherits the main session's model, which is how builders end
  up on the most expensive one. Set `effort:` explicitly too: the defaults differ by model (Opus 5.5 medium, Sonnet 5.5
  high).
- **Override per call for a hard slice** (the Agent tool takes a `model`), and write the choice into the slice table
  so a measurement can tell the two kinds apart.
- **Escalate, don't start high.** A Sonnet builder that fails a gate, or whose review finds a high-severity defect,
  hands its next round to Opus. That costs one Opus run for the slices that need it, not for all of them.

Frontmatter for each role, and the standing rules that go with it:
[references/agent-definitions.md](references/agent-definitions.md).

## Short worker runs

- **One slice per agent, sized to finish in about 100 calls.** With the numbers above (36k to start, 1.5k more per
  call), one run of 200 calls reads about 38M tokens from the cache; two runs of 100 read about 23M. Cut slices by
  files touched: a slice past about 25 changed files or two subsystems is two slices.
- **Hand back at a checkpoint.** Agents cannot see their own context size, so they count calls. Past about 120 calls,
  or when the slice turns out bigger than its brief, a builder commits what is green, writes a progress file (done,
  next, open points, the files that matter with line ranges) and returns. A fresh builder continues from that file
  and reads only what it points to.
- **A turn cap is a backstop, not the plan.** Claude Code agent definitions accept `maxTurns`; set it well above the
  checkpoint (say 250), because an agent cut off mid-edit leaves half-done work for the next one to untangle.
- **Never continue a finished worker for a fix.** A message to a finished agent resumes its whole context; its next
  call re-reads 300k tokens to change ten lines. Give the fix to the next builder as its first step, or to a fresh
  small agent with the ruling.

## Read less, print less

Everything an agent reads stays in its context and is re-read on every later call: a 25,000-character file printed
at call 20 of 200 is read again 180 times. These rules belong in every worker's definition.

- **Find, then read a range.** `grep -n` or `git grep -n` for the place, then 40-80 lines around it (a ranged read,
  or `sed -n 120,180p`). Never print a whole file over about 150 lines, and never through `cat` when the agent has a
  file-reading tool with offset and limit.
- **Diffs by stat first.** `git diff --stat A..B`, then one file's diff, or a part of it. A reviewer reads the files it
  judges, not the whole range in one dump.
- **Filter command output at the source.** Keep what you act on: errors, failing test names, the summary line.

  ```bash
  dotnet build -v q -clp:ErrorsOnly 2>&1 | tail -30
  dotnet test --project Bookshop.Tests 2>&1 | grep -E 'error|Failed|Passed!|Failed!' | tail -40
  npm test > /tmp/test.log 2>&1; tail -25 /tmp/test.log   # grep the log later instead of rerunning
  ```

- **Short scripts, not inline novels.** A tool call's input stays in the context like its output; a 200-line heredoc
  script costs its length on every later call. Put a script used twice in a file and run it.
- **Don't re-read.** Not what the brief or the ledger already says, not a file you just edited (the edit tool fails
  loudly when it misses), not a test's output you already have.
- **Search agents return locations.** `path:line` and one line of context each, never excerpts.

## A thin orchestrator

The orchestrator is the one agent that lives for the whole build, so every token it reads is paid for on hundreds of
calls.

- **It never reads code, diffs or logs.** It verifies with commands whose whole output is a few lines: exit codes,
  counts (`git log --oneline A..B | wc -l`), `test -z "$(git status --short)" && echo clean`, the summary line of a
  test run.
- **Reports are short; details live in files.** A worker returns at most 15 lines (outcome, commits, test totals,
  deviations, risks) and writes the full report to the ledger (`reports/<slice>.md`). The orchestrator reads a part of
  that file only when a ruling needs it.
- **Briefs point, never paste:** "design §7.2, decisions D14", not their text. The worker reads them; the
  orchestrator's context never holds them.
- **Restart per phase.** The ledger is the state, so the session can go. At the end of a phase, or once the context
  passes about 200k, bring the resume file up to date and ask the user to start a fresh session with the resume
  prompt (in Claude Code: `/clear`, then paste it). A fresh orchestrator starts near 40k instead of 400k-600k, and
  every later call costs a tenth. An agent cannot clear its own context; when the user is away, keep going.
- **Fan out only for independent work.** Parallel agents cost no more per token, but each pays its own baseline and
  re-reads the shared background. Two builders on separate folders save wall time; three searchers reading the same
  files waste money.

## Baseline and wake-ups

- **Only the tools an agent uses.** Every tool definition is part of every call. A `tools:` allowlist in the agent
  definition (reviewers read-only, sweepers without web or browser tools) shrinks the baseline every call pays.
- **No polling.** Every wake-up of the orchestrator is a call at its full context. Wait for the completion
  notification; don't ask a running agent for its state, and don't read its transcript.
- **Mind the cache lifetime.** After a pause longer than the cache keeps (five minutes for the sub-agents measured
  above), the next call writes the whole context again at the write price. In the build above, 16 builder waits on
  long test runs cost about $20 that way. Run the affected tests, not the whole suite, while a slice is in progress.

## Measure every run

[scripts/usage_report.py](scripts/usage_report.py) reads Claude Code's transcripts (main session and every
sub-agent) and prints the cost by bucket and agent type, the orchestrator's peak and mean context, the most expensive
agents and where tool output came from. Python 3.10, standard library only.

```bash
python3 scripts/usage_report.py ~/.claude/projects/<project>/<session-id>.jsonl          # text report
python3 scripts/usage_report.py <session>.jsonl <next-session>.jsonl --json > run.json    # several sessions, rows
```

After every phase, save the JSON beside the ledger and add one line per slice to the slice table: model, calls, peak
context and cost of its builder and its reviewer, the review's findings by severity, and fix rounds. Claude Code
deletes transcripts after `cleanupPeriodDays` (30 by default), so a saved report is the only lasting record. How to
compare two runs fairly: [references/measuring.md](references/measuring.md).

## Before you finish

- Every agent definition names its `model:` and `effort:`, and its `tools:` when it needs fewer than all.
- Every brief points to files instead of pasting them, names the model when it differs from the definition, and asks
  for a short report with the details in a file.
- No worker ran past about 150 calls; one that did is a slice to split next time.
- The orchestrator restarted at each phase boundary, or the resume file says why not.
- The run's usage report is saved and the slice table has its cost lines.

## References

- [references/agent-definitions.md](references/agent-definitions.md): frontmatter per role, the token rules block for
  worker definitions, the brief and the report contract. Read when you write or change an agent definition or a
  brief.
- [references/measuring.md](references/measuring.md): where transcripts live, what each number in the report means,
  the per-slice table, and how to compare a run before and after a change without fooling yourself. Read before you
  claim a saving.
