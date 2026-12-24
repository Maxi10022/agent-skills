# The ledger files

The examples follow one fictional build: a bookshop app gains a checkout through a payment provider, gift cards,
and a redesigned dashboard. Keep the files in one folder per initiative, plus three files shared by all of them.

```
plans/
  master-sequence.md          the ordered slices of every running initiative, with owned paths and effort
  RESUME.md                   what to check first, how a session runs and ends, and the latest state
  STATE                       one word for the outer loop: continue, owner or done
  owner-calls.md              what only the user can do (push, deploy, credentials), ready for their go
  reports/<slice>.md          each worker's full report (the only files a builder writes, with progress/)
  progress/<slice>.md         where an unfinished worker handed back
  release-checklist.md        what the user does to ship the release main now holds
  storefront-diff-list.md     changes the storefront repository needs (one file per repository you may not edit)
  checkout/
    request.md                the user's request, verbatim
    cards.md                  the feature cards the user approved: does, does not, done when
    plan.md                   the plan builders follow, numbered sections
    decisions.md              answers and rulings
  dashboard/
    request.md, cards.md, plan.md, decisions.md
```

## master-sequence.md

One row per slice, in build order, with a status column you update after every hand-back. The status names the
commits, so anyone can find the code, and the review outcome, so nobody wonders whether it was reviewed. The plan
fills the other columns when it cuts the work:

- **Owns:** the path prefixes the slice may change. Two slices with a prefix in common never run at once.
- **Depends on:** the slices that must land first. A slice starts when all of them have landed.
- **Effort:** the builder's and the reviewer's level from the effort table, with the kind that decided it.

```markdown
| # | Slice | Plan | Owns | Depends on | Effort | Status |
|---|---|---|---|---|---|---|
| 1 | C1 orders domain (Order stream, PlaceOrder, OrderPlaced) | checkout §3 | src/Orders/, tests/Orders/ | — | B medium · R medium (feature) | landed a1b2c3d..e4f5a6b (chunks green, 612; reviewed: 4 fixes into C2) |
| 2 | I1 integration: project references, DI registration, migration 0042 | checkout §3.4 | *.sln, Directory.Packages.props, src/App/Program.cs, src/Data/Migrations/ | 1 | B high · R high (migration) | landed 0f1e2d3..4c5b6a7 (reviewed: no findings) |
| 3 | C2 payment webhook + order intake (+ C1 review fixes) | checkout §4 | src/Payments/, src/Orders/, tests/Payments/, tests/Orders/ | 2 | B high · R high (protocol) | landed 1a2b3c4..5d6e7f8 (sandbox round trip OK; reviewed: no high, 2 fixes into C3) |
| 4 | D1 dashboard v1 | dashboard §2 | src/Dashboard/, tests/Dashboard/ | 2 | B medium · R medium (feature) | landed 9f8e7d6..1c2b3a4, rebased at landing (reviewer running) |
| 5 | C3 partial refunds (+ C2 review fixes) | checkout §5 | src/Payments/, src/Orders/, tests/Payments/, tests/Orders/ | 3 | B high · R high (stored data) | (building, slot 1) |
| 6 | D2 gift cards at checkout | checkout §6, dashboard §2.4 | src/GiftCards/, src/Checkout/GiftCard, src/Dashboard/Tiles/GiftCards, tests/GiftCards/ | 2, 4 | B medium · R medium (feature) | (building, slot 2) |
| 7 | Storefront diff list (user) | checkout §7 | — | 3 | — | user |
| 8 | Live smoke (payment sandbox, the new pages) | — | any path; runs alone | all | B medium | |
```

I1 exists because C1, C2 and D1 each needed the solution file, the startup registrations and a migration; one
short slice made those changes once, and the slices after it own disjoint paths. Below the table, one paragraph of
the user calls taken as defaults, so a fresh orchestrator sees them first.

## decisions.md

Answers the user gave, then one section per review. A ruling is precise enough for a builder that never saw the
review, and every rejection carries its reason.

```markdown
## C2 review (ruled 2026-03-04; review of 1a2b3c4..5d6e7f8) — ACCEPTED, into C3 first (it owns those paths)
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
1. `free -g`; list our leftover processes (test hosts, app hosts, headless browsers) and each slot's containers,
   and stop only ours, by PID or by the slot's compose project.
2. `git status --short && git log --oneline -15`: main is local only beyond what the user pushed.
3. `git worktree list`: a slice worktree without a running builder holds unfinished work. Read its progress file or
   last report; inspect uncommitted work before keeping it.

## Parallelism
Cap 2, set 2026-03-01: (64 GB free - 12 GB reserve) / 20 GB per builder = 2; 16 cores / 4 = 4; hard cap 3.
Slot k: ports 5100+10k to 5109+10k, database bookshop_test_k, compose project bookshop-sk, scope MemoryMax=20G.

## Latest state (2026-03-05)
- Landed: C1, I1, C2 with C1's fixes (a1b2c3d..5d6e7f8), D1 dashboard v1 (9f8e7d6..1c2b3a4). 1,204 tests green.
- Running (wave 4): C3 in slot 1, D2 in slot 2, the reviewer of D1 (9f8e7d6..1c2b3a4).
- Next: land C3 and D2, then the storefront diff list check, then the live smoke, alone.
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
