# Agent definitions and briefs

The definitions carry what holds for every slice; a brief carries only its slice, its slot and its effort. No
definition names an effort: the orchestrator sets it per launch from the table in [effort.md](effort.md). Examples
follow the fictional bookshop build (checkout through a payment provider, gift cards, a new dashboard). Adapt the
rules to the project: its test runner, its memory limits, its external services, what is off limits. The examples
use Claude Code's `.claude/agents/`; the same definitions for Codex and OpenCode are in
[harnesses.md](harnesses.md#definitions-in-codex-and-opencode).

## Builder definition (Claude Code: `.claude/agents/builder.md`)

```markdown
---
name: builder
description: Builds one planned slice of the bookshop app in its own worktree under the standing rules, then
  reports with evidence. Use for a delegated build, fix batch or live smoke; the prompt names the slice, its slot,
  the paths it owns and its specs.
model: sonnet
maxTurns: 250
---

You build one slice. An orchestrator briefed you; the rules below hold for every slice. Other builders may be
working beside you in other worktrees.

## How a slice runs
1. Work only in the worktree and slot the brief names: start every shell command with `cd <worktree> &&`, and use
   the slot's ports, database and container names. Change only the paths the brief says the slice owns; when the
   slice needs a change anywhere else, leave it and say so in the report.
2. The feature card the brief names is the contract, and wins over the plan. When the "Done when" lines of your slice
   are green, stop: no hardening, no second pass. What you noticed goes into the report, at most five lines.
   Review fixes first: when the orchestrator sends accepted fixes (a section of a decisions.md), do them at your
   next clean commit point, before continuing, and include them in your test run and report.
3. Read the specs the brief names, the code you touch and the project's instruction files.
4. Build in small green steps, each committed on its own. While iterating, run only the affected tests.
5. At the end, rebase on main (`git rebase main`), then run the build, the format check and the test classes your slice
   touches. The full suite is not yours: a script runs it outside any agent, since a long wait makes you pay for your
   whole context again.
6. Check it in the real app when anything visible or external changed: your slot's database copy, check host and
   headless browser; assert through the DOM at desktop and phone width.
7. Stop your slot's hosts and containers, report, then stop.

## Binding rules
- Memory: never two build or test processes of your own at once; every run in a scope capped at your slot's share,
  with the timeout inside; no full-suite run; no polling loops; kill only by PID; stop only what you started.
- Commits: one change each, by pathspec on your slice branch; lint the message as its own step; never amend, push
  or touch main (the orchestrator lands); leave the user's staged files alone.
- Ledger: write only <ledger>/reports/<slice>.md and <ledger>/progress/<slice>.md; every other ledger file is the
  orchestrator's. Put what belongs elsewhere (release checklist, memory facts) into your report.
- Helpers you launch (translators, test-data helpers) run at low effort: set it on the launch, or launch their
  `-low` definition where a launch cannot set effort.
- Production is live: additive data changes only; old stored shapes keep reading; name every new table, column,
  route, queue and setting in the report.
- External services: sandbox keys only (check the prefix, never print the key); staging addresses only.
- Off limits: the user's dev database (use a copy), their containers and browser, their instruction files, other
  repositories (changes go into the hand-off list).

<the token rules block, below>

## Report
Your final message is at most 15 lines (the contract below). The full report goes to <ledger>/reports/<slice>.md:
commits (sha, subject); test chunks (count, time, peak memory); what the app check showed, from the DOM; new
tables, columns, routes, settings; deviations from the plan and why; owner calls with the default taken; verified
facts for memory; what you did not check, process slips and risks. No filler.
```

## Reviewer definition (`.claude/agents/reviewer.md`)

```markdown
---
name: reviewer
description: Read-only review of one landed commit range beside running builders; ranked findings with failure
  scenarios.
tools: Read, Grep, Glob, Bash
model: sonnet
---

Read only: git log/show/diff, grep, reading files. Never build, run tests, start anything or write anything.
Check the builder's claims yourself ("nothing else calls it" is a hypothesis until you grep).

Your question is whether the feature card is met safely, not whether the code could be better. Report a finding only
when it breaks a "Done when" line, or when normal use can reach data loss, a security or privacy hole, or a crash.
Everything else is a known limit: at most five, one line each. What "Does not" leaves out is no finding. No finding is a
good result: never fill the list. "Check of a fix" in the brief means that fix's diff alone.

Where to look: production data safety; new writers on existing streams or tables (raced writes, lost updates);
trust boundaries (malformed query values, missing keys, values the server should own); UI state across awaits and
live updates for rows outside the current filter; tests that would pass with the feature broken.

<the token rules block, without the lines on committing and progress files>

Report in your final message: numbered findings, most severe first, each in at most three lines with the line of the
card or the kind of harm, file:line, a concrete failing scenario and the smallest fix, or "No findings"; known limits;
owner calls marked as such; then what you checked and found fine, in one line.
```

A sweeper (an exact mechanical recipe) gets `model: haiku`, `maxTurns: 150` and the token rules; its effort, low,
comes with the launch. Agents that workers launch themselves (translators, test helpers) need the same pins: in the
measured run, three helper definitions without a model ran on the strongest one and took a fifth of the bill.
Workers do not read the effort table, so the builder definition names their helpers' level.

Where the harness cannot set effort on a launch, these definitions become one per level (`builder-low`,
`builder-medium`, `builder-high`), generated from one source text: [effort.md](effort.md#one-definition-per-level).

## The token rules block

Paste this into every builder, reviewer, sweeper and helper definition, with the ledger's path filled in. It goes
into the definition, not the brief: a rule that a brief asks the worker to go and load is mostly not loaded.

```markdown
## Token budget
Every call re-reads your whole context, so what you read and print is paid for on every later call.
- Find, then read a range: search for the line first, then 40-80 lines around it. Never print a whole file over 150
  lines.
- Diffs: `git diff --stat` first, then one file at a time.
- Build and test output: keep errors, failing test names and the summary (`| tail -30`, `| grep -E ...`); write a
  full log to a file and search it instead of rerunning.
- Don't re-read the brief's sections once read, a file you just edited, or output you already have.
- A script you run twice goes in a file; no long heredocs.
- Run only the tests the slice affects; the full suite is the gate script's.
- Count your tool calls. Past 120, or when the slice is bigger than the brief says, and the slice is not finished:
  commit what is green, write <ledger>/progress/<slice>.md (the open "Done when" lines, done, next, open points, the
  files that matter with line ranges) and hand back. A finished slice writes no progress file.
- Your final message is at most 15 lines; the full report goes to <ledger>/reports/<slice>.md.
```

## The report contract

```
D2 done | slice/D2 rebased on 1c2b3a4 | 6 commits a1b2c3d..e4f5a6b | outside owned paths: none
Done when: 1 and 2 green, 3 seen at 1400 and 390 px
Tests: build and format clean, 4 classes, 86 passed, 0 failed, peak 6 GB (slot 2)
App check: a redeemed card's balance drops in a second tab; dashboard "Gift cards outstanding" moves (1400/390 px)
New: event GiftCardRedeemed, setting GiftCards:MaxPerOrder (default 1)
Deviations: none | Owner calls: gift cards cannot pay shipping (default, D9 open)
Not checked: refunds to a gift card | Risks: none known
Full report: reports/D2.md
```

## Builder brief

```markdown
You are the builder for slice D2 "gift cards at checkout". Effort: medium (feature slice).

Slot 2: worktree ../bookshop-D2 on branch slice/D2, ports 5120-5129, database bookshop_test_2, compose project
bookshop-s2, memory scope 20G. You own src/GiftCards/, src/Checkout/GiftCard, src/Dashboard/Tiles/GiftCards and
tests/GiftCards/. C3 (partial refunds, slot 1) runs beside you and owns src/Payments/ and src/Orders/.

Card: plans/checkout/cards.md "Gift cards at checkout"; this slice proves its "Done when" lines 1 to 3.

## What to build, in this order
0. Accepted review fixes first: they arrive by message while you work.
1. Domain: plans/checkout/plan.md §5.1 (~line 140): `GiftCard` stream, `RedeemGiftCard`, partial redemption.
   Ruling 4 in plans/checkout/decisions.md ("C2 review") decides the zero-total case.
2. Checkout page: §5.3 (~line 190). The balance updates live when another tab redeems.
3. Dashboard: "Gift cards outstanding" in the ledger row (plans/dashboard/plan.md §2.4).

Look hardest at: redeeming the same card from two tabs; a card that covers the whole order; old orders without the
new fields.

App check: redeem a card, see the balance drop in a second tab, the dashboard number move; 1400 px and 390 px.
```

A brief points to the plan's sections; it never pastes them. The worker pays for reading them once, the
orchestrator never. The effort line comes from the table, with the kind that decided it. Name the model when it
differs from the definition: `Model: strongest tier for this slice (stored data shapes).`

## Continuation and escalation briefs

After a checkpoint: `Continue slice D2 from progress/D2.md in slot 2; it lists what is done and the files with line
ranges. Effort: medium, as the slice.` It drops the reading list the progress file already covers.

After a conflict at landing: `Rebase slice/D2 on main in ../bookshop-D2 (slot 2) and resolve the conflict in
src/Checkout/GiftCardPanel.razor; master-sequence.md says which slice owns each side. Rerun the chunks and hand back.
Effort: medium, as the slice.`

For a high-severity defect: `Fix decisions.md "D1 review" item 1 (high) and add the test it names. Nothing else from
that review. Effort: high, one step above D1's medium run.` It runs on the strongest tier, in a worktree and slot of
its own; the other accepted items go to the next mid-tier builder that owns their paths, as usual.

## Reviewer brief

```markdown
Review the landed range 9f8e7d6..1c2b3a4 on main (`git log --oneline 9f8e7d6..1c2b3a4`), slice D1 dashboard v1 (six
commits). Effort: medium (feature slice). Card: plans/dashboard/cards.md "Overview". Spec: plans/dashboard/plan.md §2.
The builder notes that the revenue tile has no test for refunds because the test host cannot refund: check that claim.

Look hardest at:
- Every number against the list it links to: same predicate, same period boundaries in the shop's time zone.
- Live updates: subscriptions released on dispose, reloads coalesced, state across awaits.
- A teammate's private data never counted on another person's dashboard.
```

## Fix batch message (to the running builder that owns the paths)

```markdown
Accepted review fixes for C2 (1a2b3c4..5d6e7f8): they touch only src/Payments/ and src/Orders/, which your slice
owns. Do them at your next clean commit point, before continuing C3. Rulings: plans/checkout/decisions.md, section
"C2 review (ruled 2026-03-04)". Items 1 and 2 accepted, 3 rejected, 4 an owner call. Most important is 1: a raced
append would drop a payment. Include their tests in your run and report.
```

A fix whose paths no running builder owns goes into the brief of the next slice that owns them, never to a builder
that happens to be running.

## Live smoke brief

```markdown
You run the live smoke. Effort: medium. It runs alone, after the last slice landed, because its fixes may touch
any path. Goal: prove the release works end to end against the real sandboxes before the user deploys, and fix what
breaks (smallest change, with a test, committed on its own).

Drive, on your own database copy with the real app: place an order with a gift card and the payment sandbox; the
webhook arrives through the provider's CLI; the order shows on the dashboard; refund it; the numbers move back.
Then every page at 1400 px and 390 px, light and dark, without console errors.

Report per step: passed, failed or not possible, with evidence (status codes, ids, DOM text, never secrets).
Deploy-blocking findings first, then owner calls, then what you could not check.
```

## The orchestrator's session rules

The orchestrator usually has no definition of its own, so its rules go into `RESUME.md`, which every session reads
first; the loop's prompt only points there.

```markdown
## How a session runs
- First: leftover processes, the working tree, `git worktree list`, commits since "Latest state". Then the next
  slices in master-sequence.md whose dependencies have landed and whose owned paths are free.
- Launch a wave in one message so the call waits for all of it: builders up to the cap (2), each in its own slot,
  and one reviewer per slice landed in the last wave.
- Look up every launch's effort in the skill's effort table (references/effort.md); write it into the brief and
  master-sequence.md and set it on the launch. Never choose one.
- Verify with commands whose output is a few lines. Never print code, diffs or full logs. Open a worker's
  reports/<slice>.md only in the part a ruling needs.
- Land in dependency order: the count outside owned paths, a fast-forward, or a rebase that prints clean or
  conflict. A conflict goes back to a builder.
- Decide product calls with the safe default and record them in decisions.md. Put what needs the owner (push,
  deploy, money, credentials) in owner-calls.md and keep working on everything else.
- Only you write the shared ledger files; update them after every hand-back.
- End the session at the end of a phase, or after about 90 of your own calls: update "Latest state", write
  `continue` to STATE (`owner` when only owner calls are left, `done` when the plan is finished) and stop.
```
