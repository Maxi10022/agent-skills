# The ledger files

The examples follow one fictional build: a bookshop app gains a checkout through a payment provider, gift cards,
and a redesigned dashboard. Keep the files in one folder per initiative, plus three files shared by all of them.

```
plans/
  master-sequence.md          the ordered slices of every running initiative
  RESUME.md                   what to check first, how a session runs and ends, and the latest state
  STATE                       one word for the outer loop: continue, owner or done
  owner-calls.md              what only the user can do (push, deploy, credentials), ready for their go
  reports/<slice>.md          each worker's full report
  progress/<slice>.md         where an unfinished worker handed back
  release-checklist.md        what the user does to ship the release main now holds
  storefront-diff-list.md     changes the storefront repository needs (one file per repository you may not edit)
  checkout/
    request.md                the user's request, verbatim
    plan.md                   the plan builders follow, numbered sections
    decisions.md              answers and rulings
  dashboard/
    request.md, plan.md, decisions.md
```

## master-sequence.md

One row per slice, in build order, with a status column you update after every hand-back. The status names the
commits, so anyone can find the code, and the review outcome, so nobody wonders whether it was reviewed.

```markdown
| # | Slice | Plan | Status |
|---|---|---|---|
| 1 | C1 orders domain (Order stream, PlaceOrder, OrderPlaced) | checkout §3 | landed a1b2c3d..e4f5a6b (chunks green, 612; reviewed: 4 fixes with C2) |
| 2 | C2 payment webhook + order intake (+ C1 review fixes) | checkout §4 | landed 1a2b3c4..5d6e7f8 (sandbox round trip OK; reviewed: no high, 6 fixes with D1) |
| 3 | D1 dashboard v1 (+ C2 review fixes) | dashboard §2 | (building) |
| 4 | Storefront diff list (user) | checkout §7 | user |
| 5 | Live smoke (payment sandbox, the new pages) | — | |
```

Below the table, one paragraph of the user calls taken as defaults, so a fresh orchestrator sees them first.

## decisions.md

Answers the user gave, then one section per review. A ruling is precise enough for a builder that never saw the
review, and every rejection carries its reason.

```markdown
## C2 + C1-fix review (ruled 2026-03-04; review of e4f5a6b..5d6e7f8) — ACCEPTED, D1 builder does them first
1. `ReceivePayment` retries a raced append (`OnException<ConcurrencyException>().RetryTimes(3)`): the refund
   handler writes the same stream since C2. Test: two payments for one order both land.
2. The webhook answers 200 only after the order command is in the outbox, not before. Test: a failing outbox
   store answers 500.
3. REJECTED: "validate the currency against a list". The provider rejects unknown currencies before we see them.
4. Owner call (recorded in the release checklist): a gift card that covers the whole order skips the payment page.
   Default: it still shows the page with 0.00, as the plan says.
```

## RESUME.md

Written for an orchestrator that knows nothing: the first steps, then the state, newest first.

```markdown
# Resume here

## On resume, first
1. `free -g`; list our leftover processes (test hosts, app hosts, headless browsers) and stop only ours, by PID.
2. `git status --short && git log --oneline -15`: main is local only beyond what the user pushed.
3. A builder that stopped mid-slice: read its last report or decisions section; inspect uncommitted work before
   keeping it.

## Latest state (2026-03-05)
- Landed: C1, C2 and their fixes (a1b2c3d..5d6e7f8), D1 dashboard v1 (9f8e7d6..1c2b3a4). 1,204 tests green.
- Running: reviewer of 5d6e7f8..1c2b3a4 beside the D2 builder.
- Next: D2, then the storefront diff list check, then the live smoke.
- The app refuses to start without `Payments__SecretKey` once C2 deploys (release checklist item 3).
```

## The release checklist

The user's document for shipping what main holds. Keep it current slice by slice, so it is done when the build is.

```markdown
# Release checklist: checkout, gift cards and the new dashboard (2026-03-08)

Production runs 0a1b2c3. Main is 214 commits ahead. Live smoke on 2026-03-08 against the payment sandbox: passed.

## At a glance
1. Before: back up; run the two read-only queries below and send the output; set `Payments__SecretKey` and
   `Payments__WebhookSecret`; register the webhook.
2. Right after: watch the order intake for an hour (query below).
3. Storefront: apply storefront-diff-list.md.
4. Your calls, each with a working default: see Open calls.

## Before you deploy
...read-only SQL with the expected result...

## What happens on the first start
...new tables, backfills, projections catching up...

## Open calls
- Gift card covering the whole order (default: the payment page shows 0.00). Say if it should skip the page.
```

## The hand-off list for another repository

For a repository you may not edit: each change with your side of the contract, so its owner can apply it without
reading your code. Check it against that repository's code before the release; mismatches surface there.

```markdown
## C2: what the order intake reads (built 2026-03-03)
### Our contract
- The checkout session carries the order reference in `client_reference_id`; the first value that parses wins.
- The webhook answers 401 for a bad signature and 200 for events it ignores.
### Diff list
1. `Checkout/CreateSession.cs`: set `client_reference_id` to the order's reference.
2. `Program.cs`: the `pages` output cache must not cache a request that carries `?offer=`; it would serve one
   visitor's prefilled page to the next.
```

## Memory facts

What builders verified about libraries and services, one fact per line with the slice it came from. Not history:
"the sandbox's checkout confirm needs `billing_details[name]`" is a fact; "C2 landed" is history, and the master
sequence already holds it.
