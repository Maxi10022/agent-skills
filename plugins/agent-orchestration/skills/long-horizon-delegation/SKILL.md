---
name: long-horizon-delegation
description: Run a build that outlasts one context window by orchestrating sub-agents - one builder at a time on the shared working tree, a read-only reviewer of each finished slice beside the next builder, a written ruling on every finding, and a ledger of plain files (the request verbatim, plans, an ordered slice table, decisions, resume notes, a release checklist, hand-off lists for other repositories) that survives context summaries and pauses. Covers cutting work into slices, agent definitions that carry the standing rules, briefs, verifying a hand-back before trusting it, safe defaults instead of blocking questions, resource limits on a shared machine, and a live smoke test before the handover. Use this whenever you are asked to build something large autonomously, with sub-agents or over many sessions, to orchestrate builders and reviewers, or to resume such work after a pause or a summary. Not for a change one agent can finish and verify in one sitting, nor for a one-off fan-out of research questions.
---

# Long-horizon delegation

A build of weeks of work (dozens of slices, hundreds of commits) does not fit in one agent's context, and an agent
that builds and reviews its own work misses what a fresh reader catches. This skill splits the work into an
orchestrator that never builds, builders that each finish one slice, and reviewers that read each slice cold while
the next one is built. Everything the orchestrator knows that matters is written to files, because the context will
be summarised, sessions will pause, and agents start knowing only their brief.

The method comes from one such build: about 40 slices, 430 commits and 4,000 tests over four days, with production
live throughout. Every review round found real defects; the ledger carried the work through repeated context
summaries, an IDE crash and two pauses. [references/lessons.md](references/lessons.md) lists what went wrong and the rule each mistake produced.

## When it pays off

- The work needs more than one session or context window, or several hours of building.
- Parts depend on each other in an order (a domain model before the pages that read it).
- The user wants autonomy: decisions taken and recorded, not asked one at a time.

For a change one agent can build and verify in an hour, skip all of this. For parallel research questions, spawn
agents directly; this skill is about building.

## Roles

| Role | Does | Never |
|---|---|---|
| Orchestrator (you) | plans, briefs, verifies hand-backs, rules on findings, keeps the ledger, talks to the user | builds a slice itself (a one-line fix after a smoke test is the exception) |
| Builder | one slice: code, tests, app check, commits, a report with evidence | works beside another builder |
| Reviewer | reads one finished range cold and ranks findings with failure scenarios | edits, builds or runs anything |

The loop, one slice after another:

```
builder N ──► hand-back ──► verify, update ledger ──┬──► reviewer of N  (read-only)
                                                    └──► builder N+1    (beside it)
reviewer's findings ──► rulings in decisions.md ──► accepted fixes sent to builder N+1, done first
```

**One builder at a time,** because builders share the working tree, the branch, the test database and the
machine's memory; two of them interleave commits and make each other's test runs fail. The reviewer runs beside
the next builder because it only reads, so a review costs no wall-clock time. **The next builder does the
accepted fixes first,** at its next clean commit point, so defects never pile up behind new features.

## The ledger

Keep these files outside the context, in a folder the user can read (a private plans folder, not the repository,
when they hold the user's decisions). Update them after every hand-back, before launching the next agents: after a
summary, the files are the truth and your memory of the conversation is not.

| File | Why it exists |
|---|---|
| `request.md` | the user's words verbatim; summaries paraphrase, and a paraphrase drifts |
| `plan-*.md` | what builders follow, with numbered sections so a brief can point instead of paste |
| `master-sequence.md` | the ordered slices and a status column (landed commits, test totals, review outcome): where you are at a glance |
| `decisions.md` | the user's answers and every ruling on every review, so no question is asked twice and no fix is lost |
| `RESUME.md` | what to check first after a pause, and a "Latest state" list: landed, running, next |
| release checklist | what the user must do to ship: settings, read-only checks, data migrations, open calls with the default taken |
| hand-off list | changes another repository needs that you may not make, each with your side of the contract |

Formats and examples: [references/ledger.md](references/ledger.md).

## Cutting the work into slices

- A slice lands on its own: it builds, its tests pass, and the app still works with only it applied.
- Order by dependency: domain and storage first, then the commands, then the pages that read them, then the
  dashboards that count them. A slice that waits on the user (another repository, a credential) goes last.
- Size a slice to one builder's context: one feature or one page, with its tests. A builder that runs out of context
  mid-slice leaves half-done work that the next one must untangle.
- Fold review fixes into the front of the next slice instead of separate fix slices; each fix batch is still
  reviewed, by the reviewer of the slice it rode in.
- End with a live smoke test against the real sandboxes of every external service, then the release handover.

## Agent definitions and briefs

Put the standing rules in agent definitions (in Claude Code, `.claude/agents/<name>.md`), so they reach every
builder and reviewer exactly, and a brief carries only its slice. Standing rules are the ones that never change
between slices: resource limits, commit rules, data-safety rules, sandboxes, what is off limits, the report format.
Templates for both definitions and all briefs: [references/briefs.md](references/briefs.md).

A builder brief holds the goal, the spec sections to read (with line hints), the order of the parts, where the risk
is, the user's open calls that touch it and what the app check must show. A reviewer brief holds the range, the specs
and rulings to check against, the builder's own claims to verify, and a "look hardest at" list. **Never give a
reviewer your conclusion:** it comes back confirmed. Point it at the code and say where you are worried.

## After every hand-back

A report is a claim. Before you build on it:

1. **Check the state yourself:** free memory, leftover processes and containers, a clean working tree, the new
   commits and their subject lengths. A builder that says "cleaned up" can have left a host running.
2. **Verify one claim a decision rests on.** One grep often settles it: "neither handler retries", "the other
   repository caches by these keys". A finding you rule on unverified becomes a fix that does nothing.
3. **Update the ledger:** the slice's row, RESUME's latest state, new items for the release checklist, verified
   facts for memory.
4. **Rule on the findings** in `decisions.md` and send the accepted ones to the running builder.
5. **Tell the user** in plain words what changed for them, what needs their decision, and what was not checked.
6. **Launch the next pair** (reviewer of this slice, builder of the next) in one go.

A notification that an agent "is waiting on its own background work" means it is not done. Wait for its report;
never read its transcript or poll its output, and never report a result you have not received.

## Ruling on findings

- **Accept** with the fix stated precisely enough to do without the review, plus the test that proves it.
- **Reject** with the reason (the scenario cannot occur, the cost outweighs it, it is a design decision).
- **Owner call:** when the finding is a product decision, take the safe default now, record it in the release
  checklist, and list it for the user. Do not hold the build for it.

## Owner calls without blocking

Ask the user only when the answer changes what you do next and no safe default exists. Otherwise decide, write the
decision down with its alternative, and keep going. A safe default is conservative and reversible: when an automatic
action cannot be undone (closing a sale, sending a letter, deleting data), only the strongest signal acts on its own
and weaker signals become suggestions a person confirms. The user reviews all open calls at the end, in one list.

## Working on a shared machine

The builders run where the user works: next to their IDE, their browser, their containers.

- **Memory.** Never two build or test processes at once. Cap each run (on Linux,
  `systemd-run --user --scope -p MemoryMax=20G`) with the timeout inside the scope, check free memory first and wait
  when it is low. Split a large suite into chunks run one after another, plus a check that no test class falls
  outside every chunk.
- **No polling loops.** Wait for notifications; when a wait is unavoidable, make it bounded and specific.
- **Kill only by PID** of what you started. A pattern kill matches your own shell or the user's processes.
- **Scripts live in the repository,** not in session scratch folders, which get wiped: the chunk runner, the copy of
  the dev database, the host that runs the real app with fixed users and fake models.

## Safety boundaries

- **Production is live:** data changes are additive (new events, new optional fields, enum members appended with
  explicit values), and old stored shapes must keep reading. Every slice names its new tables, columns, routes and
  settings for the release checklist.
- **External services: sandboxes only,** guarded in code (a test key prefix, a staging address) so a wrong secret
  stops the run instead of reaching production. Never print a secret; name the setting.
- **Other repositories are off limits** unless the user says otherwise: write what they need into the hand-off list,
  and check it against their code, which is how contract gaps surface.
- **Never push,** amend, reset or sweep the user's staged work, and never edit the user's own instruction files.
- **Never run the app against the user's dev database;** use a throwaway copy, neutralised before the first start
  (queued messages emptied, records that background workers would claim marked done).

## Talking to the user

- While agents run, give a short status line now and then: what is running and what comes next.
- After each hand-back, say what changed for them, not what the agent did internally. Name decisions taken for them
  with their defaults, and what was not checked.
- Never predict a pending agent's result, and never present an agent's report as verified when you only read it.

## Pauses, summaries and resumes

- Before a planned stop, bring RESUME.md up to date: what landed, what was in progress, what to check first.
- On resume, check before acting: leftover processes, the working tree, commits since the last known state, and any
  uncommitted work (inspect it critically before keeping it).
- A bare "resume" after the user deliberately stopped the work is not permission to restart everything; resume what
  was running, and ask when it is unclear which work they meant.

## Finishing

1. **Live smoke:** the whole flow across slices against the real sandboxes, by a builder that fixes what it finds.
   Tests cannot show what a real staging API answers.
2. **Release handover:** retitle the release checklist for this release, with an "at a glance" list on top (before,
   during, after the deploy; other repositories; the open calls with their defaults).
3. **Memory:** save the facts the builders verified (library behaviour, service quirks), not the history.
4. **Leave the repository ready for the next run:** the agent definitions and scripts committed, the conventions
   written where agents load them.

## References

- [references/ledger.md](references/ledger.md): the formats of the ledger files, with examples. Read when you set up
  the ledger or a file in it grows hard to scan.
- [references/briefs.md](references/briefs.md): agent definition skeletons and the builder, reviewer, fix-batch and
  smoke-test briefs. Read before writing your first brief.
- [references/lessons.md](references/lessons.md): what went wrong in practice and the rule each mistake produced.
  Read when setting up the rules for a new project.
