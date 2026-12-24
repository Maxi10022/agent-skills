# When a feature is finished

Contents: [Why](#why) · [Feature cards](#feature-cards) · [The builder stops](#the-builder-stops) ·
[The bar for a finding](#the-bar-for-a-finding) · [One review, one fix round](#one-review-one-fix-round) ·
[Gates outside agents](#gates-outside-agents) · [Few open slices](#few-open-slices) ·
[Adopting it in the middle of a build](#adopting-it-in-the-middle-of-a-build)

## Why

A reviewer asked for findings finds some, every time, and a builder told to fix them writes new code for the next
reviewer to read. Nothing in that circle ends it. In a third measured build (826 worker runs in two days, many lanes at
once):

- a phase's design took more than fifty lines for each line of the specification it served, and had no list of what the
  features leave out;
- about nine in ten low findings were accepted, and fix slices were the largest item, a third of the usage;
- one chain of fixes ran four rounds, and rounds two to four found nothing of high severity;
- about 40% of the usage was agents waiting for builds and tests until their prompt cache had expired;
- one run of 826 reached the call checkpoint. Half-finished work came from about a hundred worktrees being open at once.

The rules below answer those numbers. They were written after that build, so their own effect is not measured yet.

## Feature cards

One card per feature, at most 20 lines, in `cards.md` beside the plan. The user approves them before a builder starts:
it is the one question worth blocking on, since every later token depends on the answer. The plan says how, the card
says how much, and the card wins.

```markdown
State: approved 2026-03-02

## Gift cards at checkout
Does: a customer pays an order fully or partly with a gift card; the balance drops at once, in every open tab.
Does not:
- pay shipping with a gift card;
- combine two gift cards on one order (new);
- send a reminder before a card expires (new).

Done when:
1. `RedeemGiftCardTests.Given_Two_Tabs_The_Balance_Is_Spent_Once`
2. `CheckoutTests.Given_A_Card_That_Covers_The_Order_No_Payment_Is_Asked`
3. Seen in the app: a partial payment, and the balance afterwards

Slices: D2, D3
```

- **The orchestrator drafts the cards** when it plans, from the specification and the plan, and names the "(new)" cuts
  in its question. For an unattended run, draft them for every phase while the user is still there. A phase whose cards
  are drafts waits; the others go on, and `STATE` becomes `owner` only when nothing else is left.
- **"Does not" is the part that saves work.** List what a user could expect or a builder could add. Mark with "(new)"
  what neither the specification nor the plan had decided, so that the user knows which lines to read.
- **"Done when" holds three to six checks,** each a named test or something seen in the running app. "Works reliably" is
  none.
- What stands neither on the card nor in a check it needs is not built. A gap is a change of the card, which the user
  makes.
- What another feature or repository takes from this one gets a card of its own, or it looks like surplus and is cut.

## The builder stops

- When the "Done when" lines of its slice are green, the builder stops: no hardening, no second pass over working code.
  What it noticed goes into the report, at most five lines.
- Validation at trust boundaries, security and the safety of stored data belong to every card without being named.
- At the call checkpoint with lines still open, it names them. The orchestrator splits the rest into a new slice or asks
  the user to cut the card. A slice continued a second time without either is a card that was too large.

## The bar for a finding

A finding is fixed only when

1. it breaks a "Done when" line, or
2. normal use can reach data loss, a security or privacy hole, or a crash. Normal use is what "Does" describes, with
   real data and two users at once. An attacker counts at every public endpoint and for every text from outside.
3. For pages also: a user would notice it at first sight.

Everything else is one line under "Known limits" in the report to the user: no ruling, no test, no fix. Put the bar into
the reviewer's definition, together with "no finding is a good result: never fill the list". A reviewer that ranks from
high to low always has a low one.

## One review, one fix round

The findings that pass become one batch, each with the test that proves it: at the front of the next slice that owns the
paths, or in one short fix slice. The fix is not reviewed again.

The exception is a fix that touches stored data, money, erasure, security or a queue that other work waits on. It gets
one check, of that fix's diff alone, for the cases of items 1 and 2 alone. In the measured build two later rounds did
find something high: one fix would have stalled a whole queue, one had replaced a privacy rule another slice owned. What
the check finds is fixed with a test, and the slice is closed.

## Gates outside agents

An agent that waits longer than its prompt cache lives (five minutes for sub-agents in Claude Code by default) writes
its whole context again on the next call, about 210k tokens each time in the measured build. So:

- the builder runs the build, the format check and the test classes its slice touches;
- a script runs the full gate in the slice's worktree and prints a few lines: one per test project, then the failing
  tests. The orchestrator starts it in the background and is woken by its end;
- red goes to a fresh small builder with those lines and the log folder, never back to the builder with the large
  context.

A longer cache lifetime (`subagentPromptCacheTtl` in Claude Code 2.1.242 and later) looks simpler, but its writes cost
more. Replayed on the same transcripts it would have paid off with many lanes queueing for the machine, and saved almost
nothing with few builders.

## Few open slices

Open means launched and not landed. At most three, and nothing new starts while a finished slice waits to land. A stop,
a usage limit or a lost machine then costs three unfinished slices, not a hundred.

## Adopting it in the middle of a build

1. Write the cards from the specification, the plan and its acceptance tests, and have them approved.
2. Sort the open findings by the bar. The ones below it move to "Known limits".
3. Strike the unwritten parts that no card needs. Code that is written, green and harmless stays: removing it costs a
   run too.
4. Close fix slices that hold nothing above the bar. Delete nothing unread.
