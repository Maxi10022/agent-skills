# Agent definitions, briefs, reports and the orchestrator's prompt

The standing rules go into the agent definitions, so every run gets them exactly, helpers included, and a brief
carries only its slice. Examples use a fictional bookshop build. Keys per harness are in
[harnesses.md](harnesses.md).

## The token rules block

Paste this into the instructions of every builder, reviewer, sweeper and helper definition, with the ledger's path
filled in. Reviewers drop the two lines about committing and progress files.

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
- Run the tests the slice affects while you work; the full suite once, at the end.
- Count your tool calls. Past 120, or when the slice is bigger than the brief says, and the slice is not finished:
  commit what is green, write <ledger>/progress/<slice>.md (done, next, open points, the files that matter with line
  ranges) and hand back. A finished slice writes no progress file.
- Your final message is at most 15 lines; the full report goes to <ledger>/reports/<slice>.md.
```

## Definitions per role

Claude Code, `.claude/agents/bookshop-builder.md`:

```markdown
---
name: bookshop-builder
description: Builds one planned slice of the bookshop in its own worktree and reports with evidence. Use for a delegated build or fix slice; the brief names the slice and the plan sections. Not for review (use bookshop-reviewer).
model: sonnet
effort: medium
maxTurns: 250
---

<standing rules: worktree, commits, resource limits, what is off limits>

<the token rules block>
```

The reviewer gets `tools: Read, Grep, Glob, Bash` and no turn cap; a sweeper `model: haiku`, `effort: low`,
`maxTurns: 150`. A reviewer without write tools cannot "just fix" a finding, so its run stays one read of one range,
and it returns its findings in its final message, at most three lines each: severity, `file:line`, the failing
scenario, the smallest fix.

Codex, `.codex/agents/bookshop-builder.toml`:

```toml
name = "bookshop-builder"
description = "Builds one planned slice of the bookshop and reports with evidence. Not for review."
model = "<mid-tier model>"
model_reasoning_effort = "medium"
developer_instructions = """
<standing rules>

<the token rules block>
"""
```

OpenCode, `.opencode/agents/bookshop-builder.md`:

```markdown
---
description: Builds one planned slice of the bookshop and reports with evidence. Not for review.
mode: subagent
model: <provider>/<mid-tier model>#medium
steps: 250
---

<standing rules>

<the token rules block>
```

Agents that workers launch themselves (translators, test helpers) need the same pins. In the build behind this
skill, three helper definitions without a model ran on the strongest one and took a fifth of the bill.

## The brief

A brief names what to read; it never pastes it. The worker pays for reading it once, the orchestrator never.

```
Slice 4.2 of the bookshop build: "Gift cards at checkout".
Ledger: <ledger>/. Read master-sequence.md slice 4.2, design §6.3 and §6.5, decisions D9 and the 4.1 ruling.
Model: strongest tier for this slice (stored data shapes).
Worktree ../bookshop-4.2 on build/4.2 from <base sha>.
Look hardest at: a gift card redeemed twice in parallel; old orders without a gift card field.
First: the accepted fixes of decisions "4.1 review", items 1 and 3.
```

A continuation brief after a checkpoint is one line plus the worktree: `Continue slice 4.2 from progress/4.2.md; it
lists what is done and the files with line ranges.`

An escalation brief carries only the defect: `Fix decisions "4.2 review" item 1 (high) and add the test it names.
Nothing else from that review.` The other accepted items go to the next mid-tier builder.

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

## The orchestrator's session prompt

The orchestrator usually has no definition of its own, so its rules go into the resume file, which every session
reads first. The loop's prompt only points there.

```markdown
## How this session runs
- First: leftover processes, the working tree, commits since "Latest state" below. Then the next slice in
  master-sequence.md.
- Launch workers so the call waits for their result; a reviewer of slice N and the builder of N+1 go in one message.
- Verify with commands whose output is a few lines. Never print code, diffs or full logs. Open a worker's
  reports/<slice>.md only in the part a ruling needs.
- Decide product calls with the safe default and record them in decisions.md. Put what needs the owner (push,
  deploy, money, credentials) in owner-calls.md and keep working on everything else.
- Update the ledger after every hand-back.
- End the session at the end of a phase, or after about 90 of your own calls: update "Latest state", write
  `continue` to STATE (or `owner` when only owner calls are left, `done` when the plan is finished) and stop.
```
