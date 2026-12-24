# Parallel builders: slots, the cap, waves and landing

How several builders run at once without breaking each other. SKILL.md has the rules and their reasons; this file
has the layout and the commands. The git commands were run in a scratch repository with git 2.43: their outputs below
are real. Nothing here was measured in a build: both measured runs used one builder at a time, so parallel builders
have no measured saving in wall time or tokens.

## Owns and Depends on, decided when planning

The plan's author has read the code; the orchestrator never does, so it cannot judge at launch whether two slices
collide. Each slice's row in `master-sequence.md` therefore lists:

- **Owns:** the path prefixes the slice may change (`src/GiftCards/`, `tests/GiftCards/`). Prefixes, so that one
  `grep` checks them.
- **Depends on:** the slices that must have landed before it starts.

Two slices may run together when neither depends on the other, directly or through another slice, and no prefix of
one is a prefix of the other's. Files every slice touches go to one slice at a time:

- solution and project files, central package versions;
- dependency injection registration and the app's startup file;
- migrations and their snapshot, where two parallel migrations get the same number or a broken snapshot;
- shared contracts: events, API shapes, interfaces several slices implement.

When several slices need such files, put the changes into a short integration slice that runs alone before them: it
adds the project references, the registrations, the migration and the contract, and the slices after it fill them in.

## A slot per builder

The cap gives the number of slots. The orchestrator assigns a free slot at launch and names it in the brief.

| | Slot 1 | Slot 2 |
|---|---|---|
| Worktree, branch | `../bookshop-C3`, `slice/C3` (per slice) | `../bookshop-D2`, `slice/D2` |
| Ports | 5110-5119 | 5120-5129 |
| Test database | `bookshop_test_1` | `bookshop_test_2` |
| Containers | compose project `bookshop-s1` | `bookshop-s2` |
| Memory scope | `MemoryMax=20G`, `CPUQuota=400%` | the same |

- **The repository's scripts take the slot** (`scripts/test-chunks.sh --slot 2`, the database copy, the check host),
  so no two builders share a database name, a container name or a port. A builder that picks its own names
  collides the first time two of them pick the same.
- **The orchestrator creates the worktree before the launch,** from local main, which can be ahead of the remote:

  ```bash
  git worktree add -q -b slice/D2 ../bookshop-D2 main
  ```

  Claude Code's `isolation: worktree` also gives a worktree, but it branches from the remote's default branch, so the
  builder must rebase on local main first (the git-worktree skill, if installed, has the details). A worktree the
  orchestrator made has a path it can put in the brief.
- **Builders start every shell command with `cd <worktree> &&`.** Whether a sub-agent's shell keeps its directory
  between calls differs by harness; the prefix makes it irrelevant.

## The cap

```
cap = min( (free memory - reserve) / memory per builder,  cores / cores per builder,  3 )
```

Example: 64 GB free, a 12 GB reserve for the user's IDE, browser and the system, 20 GB per builder, so 2; 16 cores at
4 per builder, so 4; the hard cap, 3. The cap is 2.

- **Memory per builder** is what its scope may use: a test chunk, its app host and its headless browser. Take the
  `peak` from the builders' reports plus a margin; before the first report, the limit you would give a single
  builder.
- **Cores per builder:** enough to finish a test chunk in reasonable time. `CPUQuota=400%` gives a scope at most four
  CPUs' worth of time (systemd.resource-control). On a `--user` scope it holds only where the user's service manager
  has the cpu controller delegated; check once that a quota took effect before relying on it.
- **Fixed for the run.** Compute it at setup, write it with its arithmetic into `RESUME.md`, and recompute only when
  the machine changes. Before each launch, `free -g`: when less is free than the formula assumed, launch fewer
  builders, never more than the cap.
- **Reviewers are not counted:** they read files and start nothing.
- **Why 3:** a wave waits for its slowest slice, so each extra builder gains less; conflicts and rebases at landing
  grow with every slice in flight; three builders and three reviewers already hand six reports per wave to an
  orchestrator whose session ends at about 90 calls; and a plan ordered by dependency rarely has more than three
  independent slices ready at once. The number is a judgement, not a measurement.

## Waves

In a headless session the orchestrator launches workers so the call waits for them, and several launches in one
message run side by side and return together. Parallel work therefore runs in waves:

1. Pick the next slices whose dependencies have landed and whose owned paths are free, up to the cap.
2. Launch in one message: their builders, each with its slot and effort, and one reviewer per slice landed in the
   previous wave.
3. When all return: check each slot, verify, land in dependency order, rule on the findings, update the ledger.
4. End the session at a phase boundary or at about 90 calls, as without parallel builders.

A wave lasts as long as its slowest slice. Put slices of similar size into one wave; a long slice beside short ones
leaves slots empty until it ends.

## Landing

The builder rebases its branch on main before it hands back, and the orchestrator runs the full gate script on that
branch, so the gate ran on what lands. It lands each green slice from the main checkout, in dependency order, and between independent slices in the
order they handed back.

```bash
# 1. Ownership: files changed outside the slice's prefixes. Prints a count; anything but 0 goes back to the builder.
git diff --name-only main...slice/D2 | grep -c -v -E '^(src/GiftCards/|src/Checkout/GiftCard|tests/GiftCards/)'
# 2. Land: moves main to the branch or refuses. Prints one line.
git merge --ff-only -q slice/D2 && git log --oneline -1
```

When step 2 prints `fatal: Not possible to fast-forward, aborting.`, another slice landed after this builder's
rebase. Rebase in the builder's worktree, which is idle now; the command prints one word:

```bash
git -C ../bookshop-D2 rebase -q main >/dev/null 2>&1 && echo clean || { git -C ../bookshop-D2 rebase --abort; echo conflict; }
```

- **`clean`:** land with step 2 and mark the row "rebased at landing". Its gate ran before that rebase; the next
  slice's gate and the live smoke run on the combined state.
- **`conflict`:** the rebase is aborted and the branch is as the builder left it. A continuation builder in the same
  slot resolves it and hands back, and the gate runs again. Between slices whose owned paths are disjoint, a conflict also
  means a builder edited outside its paths or the plan declared them wrongly: record which in `decisions.md` and fix
  the `Owns` column.
- **`Your local changes ... would be overwritten`:** the user's work in progress touches the slice's files. Stop and
  put it in `owner-calls.md`; never stash, reset or commit the user's changes.

After landing, remove the worktree and the branch, and check that the slot is empty before reusing it:

```bash
git worktree remove ../bookshop-D2 && git branch -d -q slice/D2      # -d refuses a branch main does not hold
docker ps -q --filter name=bookshop-s2 | wc -l                        # 0, or the builder left containers running
```

## Reviews and fixes beside running builders

- **One reviewer per landed slice,** on the landed range on main, so it reads what landed after any rebase. It runs
  beside the next wave's builders because it only reads.
- **Accepted fixes go first into the next slice that owns their paths.** When a running builder owns them, they go
  to it as a fix batch message; otherwise into the brief of the next slice that owns them. When no planned slice owns
  them, a short fix slice that owns exactly those paths runs in the next wave. A fix sent to a builder that does not
  own its paths would break the ownership that makes parallel runs safe.
- **Escalate only the defect,** as without parallel builders: the escalation run gets its own worktree and slot.

## The ledger with several writers

Only the orchestrator writes the shared files: `master-sequence.md`, `decisions.md`, `RESUME.md`, `STATE`,
`owner-calls.md`, the release checklist and the hand-off lists. Builders write only `reports/<slice>.md` and
`progress/<slice>.md`. Two agents editing one file each read it, change it and write it back, and the later write
loses the earlier one's change. What a builder found for the release checklist or memory goes into its report, and
the orchestrator copies it over.
