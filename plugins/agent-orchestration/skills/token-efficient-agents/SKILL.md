---
name: token-efficient-agents
description: Run long, multi-session agent builds unattended and with few tokens, on any harness with sub-agents and a headless mode (Claude Code, Codex, OpenCode) - why tokens grow with context size times calls, an outer loop that restarts the orchestrator from its ledger without a human, standing rules and models pinned in agent definitions instead of briefs, a model tier per role with escalation of only the defect, short worker runs that hand back at a checkpoint, an orchestrator that never reads code, reading and command output cut at the source, and an optional script that measures a finished run from Claude Code's transcripts. Use this whenever you orchestrate sub-agents, set up or resume a build meant to run for hours without the user, write an agent definition or a brief, work as a delegated builder or reviewer, or when usage limits run out too fast. Not for the cost of an application's own API calls (prompt caching, batching or model choice in code).
---

# Token-efficient agents

An agent re-sends its whole context on every call, so the tokens one run processes are about

```
calls × mean context  +  new tokens  +  output
```

and a run twice as long processes more than twice as much: the calls and the mean context both grow. A long build
pays that twice: in workers that run long, and in an orchestrator that lives for the whole build. And it loses
autonomy wherever a step needs a human: a restart, a question, a go.

This skill keeps a build of many slices running for hours without the user, at a fraction of the tokens. It sits on
top of a delegation method with an orchestrator, builders, reviewers and a ledger of plain files (the
`long-horizon-delegation` skill describes one). Everything here works with any harness that has sub-agents and a
headless mode; file locations, keys and commands per harness are in [references/harnesses.md](references/harnesses.md).

## What it changed in one build

The same build, first without these rules (27 slices, every agent on the strongest model, one orchestrator session),
then its last phase with them (11 slices, mostly docs, skills and gates, so the comparison is rough):

| | Before | After |
|---|---|---|
| Tokens per landed slice | 37.0M | 12.5M |
| Orchestrator context, mean / peak | 368k / 666k | 98k / 143k |
| Worker cache rebuilds after long waits | 16 | 0 |
| Human messages that were only restart pastes | none (no restarts) | 3 of 6, with 27% of the wall time idle waiting for them |

The savings came from the model per role, short workers and the thin, restarted orchestrator. The lost time came
from restarts that needed a human, which is why restarts now run through a loop.

## The shape of an unattended build

```
outer loop (shell script)  ──►  orchestrator session: one phase, then exits
        ▲                             │  reads the ledger, briefs workers, verifies, rules, writes the ledger
        └──── reads ledger/STATE ◄────┘
                                      ├──► builder: one slice, fresh context, about 100 calls at most
                                      └──► reviewer: one range, read-only
```

- **The ledger is the state; every session is disposable.** Plans, the slice table, rulings, the resume file and a
  one-word `STATE` file are plain files. A session that ends loses nothing.
- **The orchestrator ends its own session.** At a phase boundary, or after about 90 of its own calls (about 150k
  context), it brings the resume file up to date, writes `continue` to `STATE` and exits. A fresh session starts near
  40k and pays a few calls of warm-up (6 calls and 0.4M tokens in the build above); the old one would have paid 150k
  and more on every further call.
- **The loop restarts it.** A script runs the harness headless with the resume prompt, waits for it to exit and reads
  `STATE`: `continue` starts the next session, `done` and `owner` stop. Each session has a wall-clock timeout and the
  loop a session cap. The loop and the headless command per harness:
  [references/harnesses.md](references/harnesses.md#the-outer-loop).
- **Start the loop from a terminal, not from inside an agent.** It must outlive every session it starts.

## Stops that need the owner

Every human message in a run is wall time lost. In the build above the only necessary ones were the start and one go
to push.

- **Decide and record instead of asking.** A product call gets the safe, reversible default now and a line in the
  ledger's open calls; the owner reviews them in one list at the end.
- **Gates the plan gives the orchestrator are its own.** It runs them and moves on; it does not wait for a human to
  confirm a passed gate.
- **What truly needs the owner** (a push, a deploy, money, a credential) goes into `owner-calls.md` with what is ready
  and what happens after the go. The orchestrator keeps working on everything that does not depend on it, and writes
  `owner` to `STATE` only when nothing else is left.
- **A finished agent is finished.** Wait for the harness's notification; never ask the user whether an agent is done.

## Standing rules live in agent definitions

A rule that reaches a worker only through its brief ("load the skill, follow block X") half fails. In the run above
2 of 10 builders read the block, read-only reviewers could not load skills at all, and agents whose definition named
no model inherited the strongest one: translation helpers took 20% of the bill that way.

- **Every agent definition names its model, its reasoning effort, its tools and a turn cap** where the harness has
  those keys, and carries the token rules block from
  [references/agent-definitions.md](references/agent-definitions.md) in its own instructions. Helpers that a worker
  launches get the same, since they never see a brief.
- **Set effort explicitly.** Defaults differ by model and harness; an unset effort is whatever the default is today.
- **Briefs carry only the slice.** What is the same for every slice belongs in the definition.

## Model per role, and escalate only the defect

| Role | Tier | Effort | Why |
|---|---|---|---|
| Orchestrator | strongest | medium | rulings and gates need judgment; kept thin, its calls are few and small |
| Builder, ordinary slice: moves, pages, docs, tests, settings | mid | medium | about half the price per token, and most slices follow a written plan |
| Builder, hard slice: security, concurrency, stored data shapes, protocols, migrations | strongest | medium | a defect there costs more than the run |
| Reviewer | mid; strongest for hard slices | medium | above, a mid-tier review cost 30% of a strong one and missed nothing a later strong review found |
| Mechanical sweep with an exact recipe; search for locations | small | low | no decisions left to make |

In Claude terms the tiers are Opus, Sonnet and Haiku; in other harnesses, the provider's equivalents.

- **Escalate only the defect.** When a review finds a high-severity defect, a strong-model fix gets that item and its
  test; the rest of the batch stays with a mid-tier builder. Above, one strong fix run took 30 items for one
  one-line defect and used a quarter of all builder tokens.
- **Override per slice** when a slice is hard, and write the model into the slice table.

## Short worker runs

- **One slice per worker, sized to finish in about 100 calls.** A worker starts near 36k and adds about 1.5k per
  call; one 200-call run processes about 38M tokens, two 100-call runs about 23M. A slice past about 25 changed files
  or two subsystems is two slices.
- **Hand back unfinished at a checkpoint.** Workers cannot see their context size, so they count calls. Past about
  120 calls, or when the slice is bigger than its brief, a worker commits what is green, writes
  `progress/<slice>.md` (done, next, open points, the files that matter with line ranges) and returns. A fresh worker
  continues from that file. A finished slice writes no progress file.
- **A turn cap is a backstop,** set well above the checkpoint (about 250): a worker cut off mid-edit leaves half-done
  work.
- **Never continue a finished worker for a fix.** Resuming it re-reads its whole context to change ten lines. Give
  the fix to the next builder as its first step, or to a fresh small worker with the ruling.

## Read less, print less

Everything an agent reads stays in its context and is re-read on every later call: a 25,000-character file printed
at call 20 of 200 is read again 180 times. These rules go into every worker definition.

- **Find, then read a range:** search for the line, then 40-80 lines around it. Never print a whole file over about
  150 lines.
- **Diffs by stat first,** then one file's diff, or part of it.
- **Filter command output at the source.** Keep errors, failing test names and the summary line; write a full log to
  a file and search it instead of rerunning.

  ```bash
  dotnet build -v q -clp:ErrorsOnly 2>&1 | tail -30
  npm test > build/test.log 2>&1; tail -25 build/test.log
  ```

- **Short scripts, not inline novels.** A long heredoc stays in the context like output does; a script used twice
  goes in a file.
- **Don't re-read** what the brief or the ledger says, a file you just edited, or output you already have.
- **Run the affected tests while working,** the full suite once at the end. A long wait also expires the prompt
  cache, and the next call writes the whole context again.

## A thin orchestrator

- **It never reads code, diffs or logs.** It verifies with commands whose output is a few lines: exit codes, counts,
  `git status --short | wc -l`, the summary line of a test run.
- **Reports are short; details live in files.** A worker's final message is at most 15 lines; the full report goes to
  `reports/<slice>.md`, which the orchestrator opens only in the part a ruling needs. Reviewers without write tools
  return their findings in the final message, at most three lines each.
- **Briefs point, never paste:** "design §7.2, decisions D14", not their text.
- **No accounting inside the build.** Measuring is a separate run afterwards (below). Above, the orchestrator spent
  9% of its own tokens on usage reports whose figures then drifted.
- **Fan out only for independent work.** Parallel agents each pay their own baseline: two builders on separate
  folders save wall time, three searchers reading the same files waste tokens.
- **No polling.** Every wake-up is a call at full context. Wait for the completion notification.

## Measuring a finished run

Optional, and never part of the build. To compare two runs or test a rule, run
[scripts/usage_report.py](scripts/usage_report.py) once over a finished run's Claude Code transcripts: tokens by
bucket and agent type, the orchestrator's peak and mean context, the most expensive agents and where tool output came
from, with a dollar view at Claude list prices. Where other harnesses keep their sessions:
[references/harnesses.md](references/harnesses.md). How to compare fairly:
[references/measuring.md](references/measuring.md).

## Before you start the loop

- Every agent definition, helpers included, names its model, effort, tools and turn cap where the harness allows,
  and carries the token rules block.
- The resume file says what to check first and where the next work is; `STATE` reads `continue`.
- The orchestrator's session prompt says when to end the session, what goes to `owner-calls.md`, and that it never
  waits on a human for anything else.
- One slice ran through the loop end to end: a session ended on its own and the next one picked up from the ledger
  without stopping on a permission prompt.
- The loop has a per-session timeout and a session cap, and runs from a terminal.

## References

- [references/harnesses.md](references/harnesses.md): per harness, where agent definitions, skills and instructions
  go, the keys for model, effort, tools and turn cap, the headless command, the outer loop and where sessions are
  stored. Read when you set up a build.
- [references/agent-definitions.md](references/agent-definitions.md): the token rules block, definitions per role,
  the brief, the report contract and the orchestrator's session prompt. Read when you write a definition or a brief.
- [references/measuring.md](references/measuring.md): what the usage report's numbers mean and how to compare two runs
  without fooling yourself. Read before you claim a saving.
