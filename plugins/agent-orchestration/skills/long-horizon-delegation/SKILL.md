---
name: long-horizon-delegation
description: Run a build that outlasts one context window by orchestrating sub-agents, unattended and with few tokens, on any harness with sub-agents and a headless mode (Claude Code, Codex, OpenCode) - an orchestrator that never builds or reads code, parallel builders on independent slices, a read-only reviewer per landed slice, rulings on every finding, and a plain-file ledger that survives summaries and restarts. Covers an outer loop that restarts the orchestrator per phase, a model tier per role, definitions that pin model and token rules, effort per launch from a table, short worker runs, output cut at the source, briefs, safe defaults instead of questions and a live smoke. Use this whenever you are asked to work as the (top-level) orchestrator or lead agent, build something large autonomously, with sub-agents or over many sessions, brief or work as a builder or reviewer, resume such work, or when usage limits run out too fast. Not for a change one agent finishes in one sitting, nor a fan-out of research questions.
---

# Long-horizon delegation

A build of weeks of work (dozens of slices, hundreds of commits) does not fit in one agent's context, and an agent
that builds and reviews its own work misses what a fresh reader catches. This skill splits the work into an
orchestrator that never builds, builders that each finish one slice, and reviewers that read each slice cold while
the next one is built. Everything that matters is written to files, so sessions can end at any time: the build runs
for hours without the user, restarting itself from its ledger.

Every agent re-sends its whole context on every call, so the tokens a run processes are about
`calls × mean context + new tokens + output`. A run twice as long processes more than twice as much. Most rules below
exist to keep calls few and contexts small: short workers, a thin orchestrator restarted per phase, less read and
printed.

The method comes from two runs of real builds. The first (about 40 slices, 430 commits, four days) proved the roles
and the ledger; every review round found real defects. The second measured tokens: the same build before and after
the token rules, 37.0M tokens per landed slice before and 12.5M after, the orchestrator's mean context down from 368k
to 98k, no loss in review findings. Its one big loss was a human pasting each restart, which is why restarts now run
through a loop. Every number in this skill comes from those runs, which used one builder at a time and, in the token
run, effort pinned in each agent definition; parallel builders and effort per launch came later and are unmeasured.
[references/lessons.md](references/lessons.md) lists what went wrong and the rule each mistake produced. File
locations, keys and commands per harness: [references/harnesses.md](references/harnesses.md).

## When it pays off

- The work needs more than one session or context window, or several hours of building.
- Parts depend on each other in an order (a domain model before the pages that read it).
- The user wants autonomy: decisions taken and recorded, not asked one at a time.

For a change one agent can build and verify in an hour, skip all of this. For parallel research questions, spawn
agents directly.

## Roles and models

| Role | Does | Never | Model tier |
|---|---|---|---|
| Orchestrator | plans, briefs, verifies hand-backs, lands slices, rules on findings, keeps the ledger | builds, or reads code, diffs or logs | strongest |
| Builder | one slice in its own worktree: code, tests, app check, commits, a short report | edits paths its slice does not own, or the shared ledger | mid; strongest for security, concurrency, stored data shapes, protocols, migrations |
| Reviewer | reads one landed range cold, ranks findings with failure scenarios | edits, builds or runs anything | mid; strongest for hard slices |
| Sweeper, searcher | an exact mechanical recipe; locations as `path:line` | decides anything | small |

In Claude terms the tiers are Opus, Sonnet and Haiku. A mid-tier builder costs about half per token; a mid-tier
review cost 30% of a strong one and missed nothing a later strong review found.

**Escalate only the defect.** When a review finds a high-severity defect, a strong-model fix gets that item and its
test; the other accepted items go to the next mid-tier builder that owns their paths. One strong fix run that took
a whole 30-item batch for one one-line defect used a quarter of all builder tokens.

The loop, one wave after another:

```
builders of a wave ──► hand-backs ──► verify, land in dependency order ──┬──► one reviewer per landed slice
(independent slices, up to the cap)                                      └──► builders of the next wave, beside them
reviewers' findings ──► rulings in decisions.md ──► accepted fixes go first into the next slice that owns their paths
```

Reviewers run beside the next builders because they only read. **Accepted fixes come first** in the slice that
takes them, so defects never pile up behind new features. With a cap of 1 this is the measured one-builder loop.

## Parallel builders

Several builders may run at once when their slices are independent. Both measured runs used one, so this is unmeasured.

- **Isolation per builder:** its own worktree and branch, its own test database or containers, its own ports, all
  from a numbered slot the brief names. Builders in one working tree interleave commits; a shared database lets one
  builder's reset wipe another's fixtures; a shared port sends one builder's app check to the other's app.
- **Independence is decided when planning,** not at launch, because the orchestrator never reads code. Each slice in
  `master-sequence.md` lists the paths it owns and the slices it depends on; two slices run together only when
  neither depends on the other and they own no path in common. Files every slice touches (solution and project files,
  package versions, DI registration, migrations, shared contracts) belong to one slice at a time, or go into a short
  integration slice that runs alone first.
- **A fixed cap:** the lowest of free memory over memory per builder, cores over cores per builder, and 3, computed
  once at setup and written into `RESUME.md`. The hard cap is there because a wave waits for its slowest slice,
  conflicts at landing grow with every slice in flight, and the orchestrator reads every hand-back.
- **Landing:** the builder rebases on main, runs its end-of-slice suite and hands back. The orchestrator lands slices
  in dependency order with commands whose output is a few lines: a count of files outside the owned paths, a
  fast-forward merge, a rebase that prints `clean` or `conflict`. **A conflict goes back to a builder,** never to the
  orchestrator, because resolving it means reading code.
- **Reviews:** one read-only reviewer per landed slice, beside the builders still running. Accepted fixes go first
  into the next slice that owns their paths, so no fix edits a running builder's paths from outside.
- **Ledger:** only the orchestrator writes the shared files. Builders write only `reports/<slice>.md` and
  `progress/<slice>.md`: when two agents write one file, the later write loses the earlier one's change.
- **The cost:** parallel runs cut wall time, not tokens. Every builder processes what it would alone, rebases and
  conflicts add runs, and each extra hand-back, verification and landing grows the orchestrator's context, which
  every later call re-reads.

Slots, the cap with an example, waves and the landing commands: [references/parallel.md](references/parallel.md).

## An unattended run

```
outer loop (shell script)  ──►  orchestrator session: one phase, then exits
        ▲                             │  reads the ledger, briefs workers, verifies, rules, writes the ledger
        └──── reads ledger/STATE ◄────┘
```

- **Every session is disposable.** After a summary or a restart, the files are the truth and memory of the
  conversation is not.
- **The orchestrator ends its own session** at a phase boundary, or after about 90 of its own calls (about 150k
  context): it brings `RESUME.md` up to date, writes `continue` to `STATE` and exits. A fresh session starts near 40k
  and needs a few calls of warm-up; the old one would pay 150k and more on every further call.
- **A loop restarts it.** A script runs the harness headless with a prompt that points to `RESUME.md`, waits, and
  reads `STATE`: `continue` starts the next session, `owner` and `done` stop. Each session has a timeout, the loop a
  session cap. Start it from a terminal, never from inside an agent. The loop and the headless command per harness:
  [references/harnesses.md](references/harnesses.md#the-outer-loop).
- **In a headless session, launch workers so the call waits for them;** the session ends with the orchestrator's
  turn. A wave (its builders and the reviewers of the slices the last wave landed) goes out in one message, runs side
  by side and returns together.
- **Dry-run one slice through the loop** before leaving it alone: one session that launches a worker, verifies,
  writes the ledger and exits shows the permissions and the hand-over work.

Without the loop (the user present, a harness without a headless mode), the same rule holds: at a phase boundary,
update the ledger and ask the user to start a fresh session with the resume prompt.

## The ledger

Keep these files outside the context, in a folder the user can read (a private plans folder, not the repository,
when they hold the user's decisions). Update them after every hand-back, before launching the next agents.

| File | Why it exists |
|---|---|
| `request.md` | the user's words verbatim; summaries paraphrase, and a paraphrase drifts |
| `plan-*.md` | what builders follow, with numbered sections so a brief can point instead of paste |
| `master-sequence.md` | the ordered slices with the paths each owns, the slices it depends on, its model and effort, and a status column (landed commits, tests, review outcome) |
| `decisions.md` | the user's answers and every ruling on every review, so no question is asked twice and no fix is lost |
| `RESUME.md` | what to check first, how a session runs and ends, and a "Latest state" list: landed, running, next |
| `STATE` | one word for the loop: `continue`, `owner` or `done` |
| `owner-calls.md` | what only the owner can do (push, deploy, money, credentials), with what is ready and what follows the go |
| `reports/<slice>.md` | a worker's full report; the orchestrator opens only the part a ruling needs |
| `progress/<slice>.md` | where an unfinished worker handed back; a fresh worker continues from it |
| release checklist | what the user must do to ship: settings, read-only checks, data migrations, open calls with the default taken |
| hand-off list | changes another repository needs that you may not make, each with your side of the contract |

Workers write only their own `reports/` and `progress/` files; every other ledger file is the orchestrator's.
Formats and examples: [references/ledger.md](references/ledger.md).

## Cutting the work into slices

- A slice lands on its own: it builds, its tests pass, and the app still works with only it applied.
- Order by dependency: domain and storage first, then the commands, then the pages that read them, then the
  dashboards that count them. A slice that waits on the user (another repository, a credential) goes last.
- **Size a slice to about 100 worker calls.** A worker starts near 36k and adds about 1.5k per call: one 200-call run
  processes about 38M tokens, two 100-call runs about 23M. A slice past about 25 changed files or two subsystems is
  two slices.
- **Give each slice its kind** (mechanical, feature, risky), **the paths it owns and the slices it depends on.** The
  kind decides its effort; the paths and dependencies decide what may run beside it.
- Fold review fixes into the front of the next slice that owns their paths instead of separate fix slices; each fix
  batch is reviewed by the reviewer of the slice it rode in.
- End with a live smoke test against the real sandboxes of every external service, then the release handover.

## Agent definitions and briefs

**Standing rules live in agent definitions,** so they reach every worker exactly. A rule that reaches workers only
through briefs ("load the skill, follow block X") half fails: in the measured run 2 of 10 builders read the block,
read-only reviewers could not load skills at all, and helper agents whose definitions named no model inherited the
strongest one and took 20% of the bill.

- Every definition, helpers included, names its **model, tools and a turn cap** where the harness has those keys,
  and carries the token rules (below) in its own instructions. **Effort stays out of it;** the launch sets it.
- Standing rules are the ones that never change between slices: resource limits, commit rules, data safety,
  sandboxes, what is off limits, the report format.
- **A brief carries only its slice and points, never pastes:** the goal, the plan sections with line hints, the order
  of the parts, where the risk is, the user's open calls that touch it, what the app check must show, its effort,
  its slot and owned paths, and the model when it differs from the definition.
- A reviewer brief holds the range, the specs and rulings to check against, the builder's claims to verify, and a
  "look hardest at" list. **Never give a reviewer your conclusion:** it comes back confirmed.

Definitions, the token rules block and every brief: [references/briefs.md](references/briefs.md).

## Effort per launch

**The orchestrator looks the level up for every launch** in [references/effort.md](references/effort.md), by role
and the slice's kind, writes it into the brief and the slice's row in `master-sequence.md`, and sets it on the launch.
It never picks a level by judgement: a judged level drifts between sessions, nobody can review it, and two runs
become incomparable. Without a per-launch setting, one definition per level is generated from one source text.

## Worker runs

- **Hand back unfinished at a checkpoint.** Workers cannot see their context size, so they count calls. Past about
  120 calls, or when the slice is bigger than its brief, a worker commits what is green, writes `progress/<slice>.md`
  (done, next, open points, the files that matter with line ranges) and returns. A fresh worker continues from it. A
  finished slice writes no progress file.
- **The turn cap is a backstop,** well above the checkpoint (about 250): a worker cut off mid-edit leaves half-done
  work.
- **Never continue a finished worker for a fix.** Resuming it re-reads its whole context to change ten lines. The fix
  goes first to the next builder that owns its paths, or to a fresh small worker with the ruling.
- **The final message is at most 15 lines**: outcome, commits, test totals, deviations, risks. The full report goes
  to `reports/<slice>.md`. A reviewer without write tools returns its findings in the message, three lines each.

## Read less, print less

Everything an agent reads stays in its context and is re-read on every later call: a 25,000-character file printed
at call 20 of 200 is read again 180 times. These rules go into every worker definition.

- **Find, then read a range:** search for the line, then 40-80 lines around it; never a whole file over 150 lines.
- **Diffs by stat first,** then one file's diff, or part of it.
- **Filter command output at the source:** errors, failing test names and the summary line
  (`dotnet build -v q -clp:ErrorsOnly 2>&1 | tail -30`). Write a full log to a file and search it instead of
  rerunning.
- **No long inline scripts;** a script used twice goes in a file. **No re-reading** of the brief, a file just edited,
  or output already seen.
- **Affected tests while working,** the full suite at the end. A long wait also expires the prompt cache, and the
  next call writes the whole context again.

## After every hand-back

A report is a claim. The orchestrator checks it with commands whose output is a few lines (exit codes, counts,
`git status --short | wc -l`, a test summary line), never by reading code, diffs or logs.

1. **Check the state:** free memory, leftover processes and the slot's containers, a clean worktree, the new
   commits on the slice's branch. A builder that says "cleaned up" can have left a host running.
2. **Verify one claim a decision rests on.** One grep often settles it. A finding ruled on unverified becomes a fix
   that does nothing.
3. **Land it** in dependency order, from the main checkout ([references/parallel.md](references/parallel.md#landing)).
4. **Update the ledger:** the slice's row with its model and effort, RESUME's latest state, the release checklist,
   facts for memory.
5. **Rule on the findings** in `decisions.md`: accept with the fix, the test that proves it and the slice that owns
   its paths, reject with the reason, or take an owner call's safe default and list it.
6. **Launch the next wave** (one reviewer per landed slice, builders up to the cap) in one message.

A notification that an agent "is waiting on its own background work" means it is not done. Wait for its report;
never poll its output or read its transcript. Every wake-up is a call at full context.

## Owner calls without blocking

Every human message in a run is wall time lost. In the measured run the only necessary ones were the start and one
go to push.

- **Decide and record instead of asking,** whenever a safe default exists. A safe default is conservative and
  reversible: when an automatic action cannot be undone (closing a sale, deleting data), only the strongest signal
  acts on its own. The user reviews all open calls at the end, in one list.
- **Gates the plan gives the orchestrator are its own;** it does not wait for a human to confirm a passed gate.
- **What needs the owner** goes into `owner-calls.md`. Work continues on everything that does not depend on it;
  `STATE` becomes `owner` only when nothing else is left.
- When the user is present, a short status line now and then; never predict a pending agent's result, and never
  present a report as verified when you only read it.

## Working on a shared machine

- **Memory.** Each builder runs one build or test process at a time, in its own capped scope (on Linux,
  `systemd-run --user --scope -p MemoryMax=20G`) with the timeout inside; all scopes together stay below free memory
  minus what the user needs, which is what the parallelism cap computes. Check free memory before every launch and
  launch fewer builders when it is short. Split a large suite into chunks run one after another.
- **No polling loops;** a wait that cannot be avoided is bounded and specific.
- **Kill only by PID** of what you started. A pattern kill matches your own shell or the user's processes.
- **Scripts live in the repository,** not in session scratch folders, which get wiped.

## Safety boundaries

- **Production is live:** data changes are additive, and old stored shapes keep reading. Every slice names its new
  tables, columns, routes and settings for the release checklist.
- **External services: sandboxes only,** guarded in code (a test key prefix, a staging address). Never print a
  secret.
- **Other repositories are off limits** unless the user says otherwise: their changes go into the hand-off list.
- **Never push,** amend, reset or sweep the user's staged work, and never edit the user's instruction files. The
  headless permissions allow the build's commands and leave pushes, deploys and deletes out.
- **Never run the app against the user's dev database;** use a neutralised copy.

## Pauses and resumes

- On resume, check before acting: leftover processes, the working tree, commits since the last known state, and
  uncommitted work (inspect it critically before keeping it).
- A bare "resume" after the user deliberately stopped the work is not permission to restart everything; resume what
  was running, and ask when it is unclear which work they meant.

## Finishing

1. **Live smoke:** the whole flow across slices against the real sandboxes, by a builder that fixes what it finds.
2. **Release handover:** the release checklist with an "at a glance" list on top, and the open calls with their
   defaults.
3. **Memory:** the facts the builders verified (library behaviour, service quirks), not the history.
4. **Leave the repository ready for the next run:** agent definitions and scripts committed.
5. **Measure, if a comparison is wanted,** once and outside the build: [scripts/usage_report.py](scripts/usage_report.py)
   reads a finished run's Claude Code transcripts and prints tokens by bucket and agent type, the orchestrator's
   context, and where tool output came from. Accounting inside the build cost the orchestrator 9% of its tokens
   in the measured run, and its figures drifted. Method: [references/measuring.md](references/measuring.md).

## References

- [references/ledger.md](references/ledger.md): formats of the ledger files, with examples. Read when you set up the
  ledger or a file grows hard to scan.
- [references/briefs.md](references/briefs.md): agent definitions with the token rules block, the builder, reviewer,
  continuation, escalation, fix-batch and smoke briefs, the report contract and the orchestrator's session rules.
  Read before writing your first definition or brief.
- [references/parallel.md](references/parallel.md): owned paths and dependencies, slots, the cap with an example,
  waves, the landing commands and what to do on a conflict. Read before the first wave.
- [references/effort.md](references/effort.md): the effort table by role and kind with the reason for each level,
  per-level definitions and how to record the level. Read before the first launch of a session.
- [references/harnesses.md](references/harnesses.md): per harness, where definitions, skills and instructions go,
  the keys for model, tools and turn cap, the effort levels and how a launch sets them, headless commands, the outer
  loop and where sessions are stored. Read when you set up a build.
- [references/lessons.md](references/lessons.md): what went wrong in practice and the rule each mistake produced.
  Read when setting up the rules for a new project.
- [references/measuring.md](references/measuring.md): what the usage report's numbers mean and how to compare two
  runs fairly. Read before you claim a saving.
