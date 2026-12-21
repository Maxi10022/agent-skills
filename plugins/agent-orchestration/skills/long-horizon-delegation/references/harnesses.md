# Harnesses: where things go, headless runs and the outer loop

The method is the same everywhere: definitions that pin model, tools and a turn cap; effort set per launch from the
table in [effort.md](effort.md); a headless orchestrator session per phase; a loop that restarts it. Only the file
locations, keys and flags differ. Checked against Claude Code 2.1.340, Codex CLI 0.172.0 and OpenCode 2.4.2 and their
documentation, December 2026; the effort rows, the headless commands and the sub-agent launch were checked again
against Claude Code 2.1.353, Codex CLI 0.179.0 and OpenCode 2.6.6, their documentation and changelogs, on
2026-12-21. Where a row says "none documented", the harness may still have it; check its docs before relying on the
gap.

## Agent definitions

| | Claude Code | Codex | OpenCode |
|---|---|---|---|
| Location | `.claude/agents/<name>.md`, `~/.claude/agents/` | `.codex/agents/<name>.toml`, `~/.codex/agents/` | `.opencode/agents/<name>.md`, `~/.config/opencode/agents/` |
| Instructions | Markdown body | `developer_instructions` | Markdown body |
| Model | `model: sonnet` (alias, full id or `inherit`) | `model = "..."` | `model: provider/model#variant` |
| Effort | leave `effort` out; the launch sets it ([Effort](#effort)) | leave `model_reasoning_effort` out: a value in the file beats the launch's | only as the model's `#variant`: one definition per level |
| Tools | `tools: Read, Grep, Glob, Bash` (allowlist) | no allowlist; switch features off (`features.shell_tool = false`, ...) | `permissions`: ordered `{action, resource, effect}` rules, last match wins |
| Turn cap | `maxTurns: 250` | none documented | `steps: 250` (on the last step it must summarize) |
| Default for undefined | inherits the main session's model | `[agents] default_subagent_model`, `default_subagent_reasoning_effort` in `config.toml` | `mode: subagent` agents run in a child session |

In every harness, an agent without a model falls back to something you did not choose. Name it, in the definition
or in the harness's sub-agent default, so helpers launched deep in a run are pinned too.

## Definitions in Codex and OpenCode

The builder from [briefs.md](briefs.md) in the other two harnesses; the instructions are the same text.

Codex, `.codex/agents/builder.toml`:

```toml
name = "builder"
description = "Builds one planned slice of the bookshop app and reports with evidence. Not for review."
model = "<mid-tier model>"
# no model_reasoning_effort: it would override the effort spawn_agent passes at launch
developer_instructions = """
<how a slice runs, the binding rules, the token rules block, the report>
"""
```

OpenCode, `.opencode/agents/builder-medium.md`, generated with `builder-low.md` and `builder-high.md` from one source
text that has `#{{level}}` where the variant goes ([effort.md](effort.md#one-definition-per-level)):

```markdown
---
description: Builds one planned slice of the bookshop app at medium effort and reports with evidence. Not for review.
mode: subagent
model: <provider>/<mid-tier model>#medium
steps: 250
---

<how a slice runs, the binding rules, the token rules block, the report>
```

These two were written from the harnesses' documentation, not run as real agent files.

## Effort

| | Claude Code 2.1.353 | Codex CLI 0.179.0 | OpenCode 2.6.6 |
|---|---|---|---|
| Levels | `low`, `medium`, `high`, `xhigh`, `max` (`--effort` also takes `ultracode`); which ones depends on the model | the model's: the docs name `low`, `medium`, `high`, `xhigh`, `max` and `ultra`; which ones depends on the model and client | the model's variants; names come from its catalog, and `low`, `high`, `max` are not on every model |
| Per launch | the Agent tool's `effort` parameter (since 2.1.292); it overrides the definition's `effort` and stays when the sub-agent is resumed | `spawn_agent`'s `reasoning_effort` ("Omit to inherit the parent effort"), only when the agent file sets no `model_reasoning_effort`: the file wins | none documented: the docs give the sub-agent tool an agent, a description, a prompt and a session; one definition per level |
| No level at launch | the spawning sub-agent's level or a level set for the turn (a skill's `effort`), then `CLAUDE_CODE_SUBAGENT_EFFORT`, then the session's level on the session's model; on another model, that model's saved or default level | `[agents] default_subagent_reasoning_effort`, then the parent's | the parent's variant (read in the source; not documented) |
| Overrides everything | `CLAUDE_CODE_EFFORT_LEVEL`, over the launch, the definition and `--effort`: keep it unset in the loop | | |

- **Claude Code:** the Agent tool's own description tells the model to set `effort` only when the user or
  instructions such as a skill ask for a level. The effort table is that instruction, and RESUME.md's session rules
  repeat it, so the orchestrator sets the level on every launch. A level the model does not offer falls back to the
  highest one below it.
- **Codex:** the docs speak of an explicit spawn value without naming the parameter; its name and description were
  read from the 0.179.0 source and binary. Keep `model_reasoning_effort` out of the agent files so the launch's
  value applies; where a run must not depend on that, use one file per level.
- **OpenCode:** the 2.6.6 source carries an optional `model` on the sub-agent tool that takes
  `provider/model#variant`, but the docs do not list it and its description says to set it only on the user's
  request. Rely on one definition per level until the docs name it.

## Skills and instructions

| | Claude Code | Codex | OpenCode |
|---|---|---|---|
| Skills | `.claude/skills/`, `~/.claude/skills/`, plugins | `.agents/skills/` up to the repo root, `~/.agents/skills/` | `.opencode/skills/`, `.claude/skills/`, `.agents/skills/` and their `~/` forms |
| Instruction file | `CLAUDE.md` | `AGENTS.md` (capped at 32 KiB in total) | `AGENTS.md`, `CLAUDE.md` where no `AGENTS.md` exists |

A read-only reviewer may have no tool to load a skill. That is why the token rules go into the definitions'
instructions, not into "load the skill" lines in briefs.

## Headless sessions

| | Command | Unattended permissions | Last message |
|---|---|---|---|
| Claude Code | `claude -p --model opus --effort medium "<prompt>"` | `--permission-mode` (`acceptEdits`, `auto`, `dontAsk`, ...) with allow rules in settings | stdout; `--output-format json` |
| Codex | `codex exec -m <model> -c model_reasoning_effort=medium "<prompt>"` (0.179.0's help marks `-c` deprecated in favour of `config.toml` or a profile, `-p <name>`; the docs still give it) | `-s workspace-write` | `-o <file>`; `--json` for events |
| OpenCode | `opencode run -m <provider/model#variant> --agent <name> "<prompt>"` | `--auto` approves what is not explicitly denied | stdout; `--format json` |

- **The session's effort is the orchestrator's row in the effort table:** medium. Its workers' levels come from
  their launches, not from this flag.
- **Choose the narrowest mode that lets a slice finish.** A session that stops on a permission prompt hangs until
  its timeout; a mode that skips every check lets a confused session do anything. Allow the build's commands
  explicitly and keep pushes, deploys and deletes outside the allowed set: they belong to the owner anyway.
- **A headless session ends when the orchestrator ends its turn.** Launch workers so the call waits for their result
  (in Claude Code, without `run_in_background`; several agent calls in one message run side by side and return
  together, which is what makes a wave). Whether a harness keeps background agents alive after the session's last
  turn was not verified; don't depend on it.
- **Dry-run one slice first.** One session that launches a worker, verifies, writes the ledger and exits shows the
  mode is right before the loop runs for hours.

## The outer loop

The orchestrator writes one word to `<ledger>/STATE` before it exits: `continue` (more phases), `owner` (only
owner calls left, listed in `owner-calls.md`) or `done`. The loop runs sessions while it reads `continue`.

```bash
#!/usr/bin/env bash
# Restarts the bookshop orchestrator, one phase per session, until STATE says otherwise.
set -u
ledger="$HOME/plans/bookshop"
prompt="You orchestrate the bookshop build. Read $ledger/RESUME.md, follow its 'On resume, first', run the next
phase, then update the ledger, write STATE and end your session as RESUME.md says."
unset CLAUDE_CODE_EFFORT_LEVEL   # it would override the effort of every launch
cmd=(claude -p --model opus --effort medium --permission-mode auto)   # medium: the orchestrator's row
# Codex:    cmd=(codex exec -m <model> -c model_reasoning_effort=medium -s workspace-write)
# OpenCode: cmd=(opencode run -m <provider/model#variant> --auto)

for n in $(seq 1 30); do
  [ "$(cat "$ledger/STATE")" = continue ] || break
  echo "== session $n $(date -Is)" >> "$ledger/loop.log"
  timeout 8h "${cmd[@]}" "$prompt" >> "$ledger/loop.log" 2>&1
  echo "== exit $? $(date -Is)" >> "$ledger/loop.log"
done
echo "== stopped: $(cat "$ledger/STATE")" >> "$ledger/loop.log"
```

- **Run it under `nohup` or a terminal multiplexer** so it survives the terminal; never from inside an agent
  session, which it would outlive.
- **The cap and the timeout are the safety net.** A session that crashes before writing `STATE` leaves `continue`, so
  the next one retries from the ledger; thirty sessions or eight hours each bound a run that keeps failing.
- **Read `loop.log` for a summary,** not the sessions' transcripts: each session's last message is its hand-over.

## Session records, for measuring

| | Where | Per-call tokens |
|---|---|---|
| Claude Code | `~/.claude/projects/<project>/<session>.jsonl`, sub-agents in `<session>/subagents/` | yes; `scripts/usage_report.py` reads them |
| Codex | `~/.codex/sessions/YYYY/MM/DD/rollout-*.jsonl` (not with `--ephemeral`) | `token_count` events with input, cached input, cache write, output and reasoning tokens |
| OpenCode | SQLite at `~/.local/share/opencode/opencode.db`, `opencode session export` | per-session totals in `session_v2`; per-call figures not checked |

Claude Code deletes transcripts after `cleanupPeriodDays` (30 by default); save a report of a run you may want to
compare before then.
