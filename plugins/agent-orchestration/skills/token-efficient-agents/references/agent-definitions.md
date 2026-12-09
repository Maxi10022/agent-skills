# Agent definitions, briefs and reports that keep runs cheap

The standing rules go into the agent definitions, so every run gets them exactly and a brief carries only its slice.
Examples use Claude Code's `.claude/agents/<name>.md` and a fictional bookshop build; the frontmatter keys `model`,
`effort`, `tools` and `maxTurns` were checked against Claude Code 2.1.340.

## Frontmatter per role

```markdown
---
name: bookshop-builder
description: Builds one planned slice of the bookshop in its own worktree and reports with evidence. Use for a delegated build or fix slice; the brief names the slice and the plan sections. Not for review (use bookshop-reviewer).
model: sonnet
effort: medium
maxTurns: 250
---
```

```markdown
---
name: bookshop-reviewer
description: Read-only review of one finished slice's range, returning ranked findings with failure scenarios. Not for fixing anything.
tools: Read, Grep, Glob, Bash
model: sonnet
effort: medium
---
```

```markdown
---
name: bookshop-sweeper
description: Applies one exact, mechanical recipe (rename, reformat, move) across the files a brief lists. Not for anything that needs a design decision.
tools: Read, Edit, Grep, Glob, Bash
model: haiku
effort: low
maxTurns: 150
---
```

- `model` takes an alias (`sonnet`, `opus`, `haiku`) or `inherit`; leaving it out gives the main session's model
  unless a default sub-agent model is configured. The orchestrator overrides it per call for a hard slice and writes the choice into the slice table.
- `maxTurns` is a backstop above the checkpoint in the rules below, never the plan.
- A reviewer gets no write tools: it cannot "just fix" a finding, so its run stays a read of one range.

## The token rules block for worker definitions

Paste this into every builder, reviewer and sweeper definition, with the ledger's paths filled in:

```markdown
## Token budget
Every call re-reads your whole context, so what you read and print is paid for on every later call.
- Find, then read a range: `grep -n` first, then 40-80 lines around the hit. Never print a whole file over 150 lines.
- Diffs: `git diff --stat` first, then one file at a time.
- Build and test output: keep errors, failing test names and the summary (`| tail -30`, `| grep -E ...`); write a
  full log to a file and grep it instead of rerunning.
- Don't re-read the brief's sections once read, a file you just edited, or output you already have.
- A script you run twice goes in a file; no long heredocs.
- Run the tests the slice affects while you work; the full suite once, at the end.
- Count your tool calls. Past 120, or when the slice is bigger than the brief says: commit what is green, write
  `<ledger>/progress/<slice>.md` (done, next, open points, the files that matter with line ranges) and hand back.
- Your final message is at most 15 lines; the full report goes to `<ledger>/reports/<slice>.md`.
```

## The brief

A brief names what to read; it never pastes it. The worker pays for reading it once, the orchestrator never.

```
Slice 4.2 of the bookshop build: "Gift cards at checkout".
Ledger: <ledger>/. Read master-sequence.md slice 4.2, design §6.3 and §6.5, decisions D9 and the 4.1 ruling.
Model: Opus for this slice (stored data shapes); your definition's Sonnet otherwise.
Worktree ../bookshop-4.2 on build/4.2 from <base sha>.
Look hardest at: a gift card redeemed twice in parallel; old orders without a gift card field.
First: the accepted fixes of decisions "4.1 review", items 1 and 3.
Report: 15 lines back to me; everything else in reports/4.2.md.
```

A continuation brief after a checkpoint adds one line, `Continue from progress/4.2.md; it lists what is done and the
files with line ranges`, and drops the rest of the reading list the progress file already covers.

## The report contract

The final message, at most 15 lines:

```
4.2 done | build/4.2 | 6 commits a1b2c3d..e4f5a6b
Tests: Bookshop.Tests 412 passed, 0 failed; Checkout.Tests 88 passed
Running check: checkout with a gift card shows "Paid with gift card ••• 4411" and the balance 12.50
New: event GiftCardRedeemed, setting GiftCards:MaxPerOrder (default 1)
Deviations: none | Calls made for you: gift cards cannot pay shipping (default, D9 open)
Not checked: refunds to a gift card | Risks: none known
Full report: reports/4.2.md
```

The full report holds what a reviewer or a later ruling may need: commit list, test output summary, the running
check's text, the reasons behind each deviation.

## The orchestrator's own rules

Put these in the resume file or the orchestrator's prompt, since the orchestrator has no agent definition:

- Verify with commands whose output is a few lines: exit codes, counts, `git status --short | wc -l`, the test
  summary line. Never print code, diffs or full logs into your own context.
- Read a worker's full report only in the part a ruling needs, with an offset and a limit.
- Launch the reviewer of slice N and the builder of N+1 in one message; handle hand-backs that arrive together in one
  turn.
- At a phase boundary, or past about 200k of context, update the resume file and ask the user for a fresh session.
