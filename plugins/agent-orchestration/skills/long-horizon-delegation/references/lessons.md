# Lessons, and the rule each produced

Each entry happened in a real multi-day build with sub-agents (the specifics are anonymised). Read them when you
set up the rules for a new project: most rules in the briefs exist because of one of these.

## Resources

- **Two test runs at once crashed the user's IDE.** The builders ran inside the IDE's memory group. Rule: every
  build or test run in its own memory-capped scope, outside the IDE's group; each builder runs one at a time; and
  the scopes together stay below free memory minus the user's share, which is what the parallelism cap computes.
  (Both measured runs then kept to one builder at a time; parallel builders came later.)
- **A single full-suite run passed 38 GB.** Rule: no full-suite runs; the suite runs as chunks one after another,
  and a check lists any test class that falls outside every chunk (new test classes otherwise go unrun).
- **A timeout outside the capped scope does not bound what runs inside it,** and a hung test host keeps its memory.
  Rule: the timeout runs inside the capped scope, with a kill after a grace period.
- **The session scratch folder was wiped between sessions,** taking every builder's harness with it. Rule: the
  chunk runner, the database copy and the check host live in the repository.

## Builders

- **Builders chained lint and commit,** so a warning never stopped a commit. Rule: lint is its own step and any
  warning counts as a failure; the report names a slip plainly.
- **Comments crept into test bodies** against the project's test rules. Rule: a convention test rejects them; the
  builder definition repeats the project rule.
- **A commit went out with a subject that described other work,** from a message file picked by "newest in the temp
  folder". Rule: each builder writes its message to a fixed path in its own folder.
- **A builder said "cleaned up" with a host still running.** Rule: the orchestrator checks processes and
  containers after every hand-back.
- **A copy of the dev database started working on its own:** records waiting for a background worker were claimed,
  and queued messages ran against fake models. Rule: neutralise the copy before the first start (mark records
  done, empty the queue, drop the old node registrations, which also stop a 1–2 minute wait for stale nodes).

## Reviews

- **Reviews never ended.** Reviewers ranked from high to low, so there was always a low one; nearly all were accepted,
  and each fix batch got a review of its own. One chain ran four rounds, and the last three found nothing high. Rule: a
  bar for findings, one review and one fix round ([finishing.md](finishing.md)).
- **Builders perfected features nobody had bounded.** The plan said what to build and never what to leave out. Rule:
  feature cards with "Does not" and "Done when", approved by the user before building.

First reviews of a slice are worth their price: each found at least one real defect, including those where the builder's
report looked clean:

- A handler that had been the only writer of a stream gained a second writer; a save racing the new one would have
  failed and discarded the user's edits. Rule for reviewers: look for new writers on existing streams or tables.
- Matching an incoming order by email closed a sale automatically, and a sale cannot be undone; a shared mobile
  number could have closed the wrong company's sale. Rule: only the strongest signal acts automatically; weaker
  ones become suggestions a person confirms.
- A button silently did nothing for rows outside the current list filter. Rule: test actions on items the page
  does not currently list.
- An event added for a dashboard would have flooded every user's inbox on a projection rebuild. Rule: side effects
  tied to applying events must not fire again on a rebuild.
- **Checking the hand-off list against the other repository** found that its page cache would have served one
  visitor's prefilled offer to the next visitor. Rule: check every hand-off list against the code it targets.
- A reviewer's claim ("neither handler retries") was verified with one grep before the ruling. Rule: verify the
  claim a ruling rests on; a fix for a non-problem costs a slice.

## Orchestration

- **Context summaries dropped details** (exact commit ranges, which fixes were accepted). Rule: the ledger is the
  truth; update it before launching the next agents, and re-read it after a summary.
- **An agent notified "waiting on its own background work"** several times before its report. Rule: that is not a
  result; wait, never poll its transcript, never report what it has not sent.
- **After a deliberate stop, a bare "resume" restarted a paused plan** the user had not meant. Rule: resume what was
  running; ask which work when it is unclear.
- **The user's IDE rename reverted an agent's fresh edits.** Rule: after the user touches files, re-read before
  editing.
- **The user went long stretches without hearing anything** while agents ran. Rule: a short status line now and
  then: what runs, what comes next.
- **A question to the user stalls a build that runs while they are away.** Rule: take the safe default, record it
  with its alternative, and list all open calls for the user at the end.
- **Restarts waited for the user to paste a prompt;** a quarter of one run's wall time went idle that way. Rule: the
  orchestrator ends its own session and writes `STATE`; an outer loop starts the next.

- **A stop left about a hundred worktrees open,** each with work that had to be read before it could be kept. Rule: at
  most three open slices, and nothing new while a finished one waits to land.

## Tokens

- **One orchestrator session for a whole build** reached 666k context; every call re-read it. Rule: one phase per
  session, at most about 150k.
- **Builders on the strongest model, runs of 200 calls and more, whole files printed through the shell:** 37M tokens
  per landed slice. Rule: mid-tier builders by default, about 100 calls a run, find then read a range.
- **The token rules reached workers only through briefs** ("load the skill"), and most never loaded them; read-only
  reviewers could not. Rule: the rules go into every agent definition.
- **Helper definitions without a model inherited the strongest one** and took a fifth of the bill. Rule: every
  definition names its model, helpers included. The run fixed it by pinning model and effort in every definition;
  effort now comes from the effort table at every launch, and a helper's level from its worker's definition, so it
  is never left to a default either.
- **One high-severity finding sent a 30-item fix batch to the strongest model,** a quarter of all builder tokens.
  Rule: escalate only the defect.
- **Agents waited for full test runs inside their own context.** Past the cache lifetime every wait wrote the whole
  context again: about 40% of the usage of a build with many lanes. Rule: a script runs the full gate, and only a red
  result goes to an agent, a fresh one.
- **The orchestrator kept usage figures during the build:** 9% of its tokens, and the figures drifted. Rule: measure
  once, after the build.

## External services

- **The staging API answered without fields the client library marks required,** so one read failed while every
  other call worked. Only the live smoke showed which features were affected. Rule: the live smoke runs every
  external call the release uses, against the real sandbox, before the handover.
- **Test hosts read the user's secrets,** so copying a sandbox key there would have let every test call the
  sandbox. The guard landed before the key was copied. Rule: the host and the test fixtures guard every external
  address and key prefix, and stop on a mismatch.
