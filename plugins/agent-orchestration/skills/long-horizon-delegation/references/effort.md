# Effort per launch

Effort is looked up, never chosen. For every launch the orchestrator finds the role and the slice's kind in the table
below, writes the level into the brief (`Effort: medium (feature slice)`) and into the slice's row in
`master-sequence.md`, and sets it on the launch. A level picked by judgement moves from session to session: nobody
can review it, and two runs cannot be compared. A table can be read, argued with and changed in one place.

Until this table, the skill pinned effort in the agent definitions, and the token-measured run ran with those pins:
medium for builders and reviewers, low for sweepers, medium for the orchestrator's session. The table keeps them as
its middle. Every step up or down from them is a judgement, not a measurement.

## Kinds

The plan gives every slice one kind when it cuts the work, in `master-sequence.md`:

- **mechanical:** an exact recipe applied (a rename, a move, a package bump, a generated file), checked by the build
  and the tests.
- **feature:** new behaviour on the project's existing patterns.
- **risky:** touches security, concurrency, stored data shapes, protocols or migrations. One such part makes the
  whole slice risky. The same list raises the builder's model tier (SKILL.md, Roles and models), so one call decides
  both.

## The table

| Role | Kind or task | Level | Why |
|---|---|---|---|
| Builder | mechanical | low | the recipe decides and the build and tests catch slips; thinking is paid on each of about 100 calls |
| Builder | feature | medium | the measured level; the review catches what it misses |
| Builder | risky | high | a missed case reaches stored data or another system, and fixing it later costs a migration or a contract change |
| Builder | escalated defect | one step above the run that made it, at most xhigh | one item and its test, cheap to think hard about; a defect that survives xhigh is a ruling to redo, not a level to raise |
| Builder | continuation, fix batch | the level of the slice it continues or rides in | the same work; a high-severity defect goes to its own escalation run instead |
| Builder | live smoke | medium | drives the flow and makes small fixes; a risky defect it finds goes to an escalation run |
| Reviewer | mechanical, feature | medium | the measured level: a mid-tier review at medium cost 30% of a strong one and missed nothing a later strong review found |
| Reviewer | risky | high | the last reader before production, on the defects a test suite rarely shows |
| UX reviewer | any | low | compares screens against a list at the check widths: looking, not reasoning |
| Researcher | locations, usages | low | a lookup whose answer is `path:line` |
| Researcher | library source behaviour | medium | the answer becomes a verified fact in memory, and a wrong one misleads every later run |
| Sweeper | any | low | an exact recipe; it decides nothing |
| Helper a worker launches | any | low | translators and test-data helpers follow recipes; the worker's definition names the level, because workers do not read this table |
| Orchestrator session | any | medium | the measured level; its context, not its thinking, drives its cost, and more effort adds thinking to every call |

Where a harness lacks a level, its own rule applies: Claude Code falls back to the highest supported level below the
one asked for. The levels each harness offers and how a launch sets them: [harnesses.md](harnesses.md#effort).

A launch without a level gets whatever the harness falls back to: in Claude Code, for a sub-agent on another model
than the session's, that model's saved or default level; in Codex, the parent's. Nobody chose either. Set it on every
launch.

## One definition per level

Where a launch cannot set effort (OpenCode by its documentation, Codex when an agent file must name a level, Claude
Code before 2.1.292), keep one source text per role and generate one definition per level from it: `builder-low`,
`builder-medium`, `builder-high`. The orchestrator then picks the definition by name from the table. Editing the
generated files by hand lets the levels drift apart; edit the source and generate again.

```bash
# agents-src/builder.md is the definition with {{level}} wherever the level goes
for level in low medium high; do
  sed "s/{{level}}/$level/g" agents-src/builder.md > .opencode/agents/builder-$level.md
done
```

The placeholder per harness:

- OpenCode: `model: <provider>/<mid-tier model>#{{level}}` in the front matter; the file name is the agent's name.
- Codex: `name = "builder-{{level}}"` and `model_reasoning_effort = "{{level}}"`, written to
  `.codex/agents/builder-$level.toml`.
- Claude Code before 2.1.292: `name: builder-{{level}}` and `effort: {{level}}`.

Generate only the levels the table uses: builders low, medium and high (xhigh for escalations, if you allow them),
reviewers medium and high, sweepers and helpers low. The loop above was run in a scratch folder; the generated files
were not loaded by the harnesses.

## Recording

The `Effort` column of `master-sequence.md` holds the builder's and the reviewer's level with the kind, such as
`B medium · R medium (feature)`. Continuations and escalations add theirs to the status column (`escalation high`).
The per-slice table in [measuring.md](measuring.md#the-per-slice-table) reads both, so a later comparison can tell a
saving from the effort table apart from one from the model tier.
