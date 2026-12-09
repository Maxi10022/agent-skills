#!/usr/bin/env python3
"""Token use and estimated cost of Claude Code sessions, per agent, from their transcripts.

Usage:
    usage_report.py SESSION.jsonl [SESSION.jsonl ...] [--json] [--prices PRICES.json] [--top N]

Each SESSION is a main-session transcript (~/.claude/projects/<project>/<session id>.jsonl). Its sub-agents are read
from the folder of the same name (<session id>/subagents/agent-*.jsonl, with the agent type and description from the
.meta.json beside each). Several sessions are added up, so a build that spans sessions is one report.

Per agent it counts API calls (one per response, however many transcript lines it spans), the four billed token
buckets (input, cache writes, cache reads, output), the peak and mean context per call, cache rebuilds (calls whose
writes exceed half their context, as after the cache expired), the characters of tool results it read, and the cost
at list prices. Prices are US$ per million tokens; --prices takes a JSON file of the same shape as PRICES to add or
correct models. A model without a price is counted but costs 0 and is named in the report.

--json prints every agent row and the totals for a script or another agent to compare runs; the default is a short
text report. Reads only; it writes nothing.
"""
import argparse
import json
import sys
from collections import Counter, defaultdict
from datetime import datetime
from pathlib import Path

# Anthropic list prices as of 2026-11 (input, 5-minute cache write, 1-hour cache write, cache read, output).
# Haiku 5.5: prompts up to 100K tokens; its cache read assumes the usual 0.1x of input.
PRICES = {
    "claude-fable-5-2": {"input": 8.0, "write_5m": 10.0, "write_1h": 16.0, "read": 0.20, "output": 40.0},
    "claude-opus-5-5": {"input": 4.0, "write_5m": 5.0, "write_1h": 8.0, "read": 0.20, "output": 20.0},
    "claude-sonnet-5-5": {"input": 2.0, "write_5m": 2.5, "write_1h": 4.0, "read": 0.10, "output": 10.0},
    "claude-haiku-5-5": {"input": 0.10, "write_5m": 0.125, "write_1h": 0.20, "read": 0.01, "output": 0.50},
}
BUCKETS = ("input", "write_5m", "write_1h", "read", "output")


def records(path):
    with open(path, encoding="utf-8") as lines:
        for line in lines:
            if line.strip():
                yield json.loads(line)


def usage_of(message):
    usage = message.get("usage") or {}
    split = usage.get("cache_creation") or {}
    written = usage.get("cache_creation_input_tokens", 0)
    write_1h = split.get("ephemeral_1h_input_tokens", 0)
    return {
        "input": usage.get("input_tokens", 0),
        "write_5m": written - write_1h,
        "write_1h": write_1h,
        "read": usage.get("cache_read_input_tokens", 0),
        "output": usage.get("output_tokens", 0),
        "thinking": (usage.get("output_tokens_details") or {}).get("thinking_tokens", 0),
    }


def tool_result_chars(content):
    match content:
        case str():
            return len(content)
        case list():
            return sum(len(part.get("text", "")) for part in content if isinstance(part, dict))
        case _:
            return 0


def agent_row(path, meta, prices):
    calls, names, tool_chars, models = {}, {}, Counter(), Counter()
    stamps = []
    for record in records(path):
        if stamp := record.get("timestamp"):
            stamps.append(stamp)
        message = record.get("message") or {}
        if record.get("type") == "assistant" and message.get("model") != "<synthetic>":
            calls[message.get("id") or record.get("uuid")] = (message.get("model"), usage_of(message))
            for part in message.get("content") or []:
                if isinstance(part, dict) and part.get("type") == "tool_use":
                    names[part["id"]] = part.get("name", "?")
        elif record.get("type") == "user" and isinstance(message.get("content"), list):
            for part in message["content"]:
                if isinstance(part, dict) and part.get("type") == "tool_result":
                    tool_chars[names.get(part.get("tool_use_id"), "?")] += tool_result_chars(part.get("content"))

    totals, costs, contexts, rebuilds, unpriced = Counter(), Counter(), [], 0, set()
    for model, usage in calls.values():
        models[model] += 1
        totals.update(usage)
        context = usage["input"] + usage["write_5m"] + usage["write_1h"] + usage["read"]
        contexts.append(context)
        if context > 20_000 and usage["write_5m"] + usage["write_1h"] > context / 2:
            rebuilds += 1
        if price := prices.get(model):
            costs.update({bucket: usage[bucket] * price[bucket] / 1e6 for bucket in BUCKETS})
        else:
            unpriced.add(model)

    stamps.sort()
    return {
        "file": str(path),
        "agent": meta.get("agentType", "main"),
        "description": meta.get("description", ""),
        "models": dict(models),
        "effort": meta.get("effort"),
        "start": stamps[0] if stamps else None,
        "end": stamps[-1] if stamps else None,
        "calls": len(calls),
        "tokens": {bucket: totals[bucket] for bucket in BUCKETS},
        "thinking_tokens": totals["thinking"],
        "peak_context": max(contexts, default=0),
        "mean_context": round(sum(contexts) / len(contexts)) if contexts else 0,
        "cache_rebuilds": rebuilds,
        "tool_result_chars": dict(tool_chars.most_common()),
        "cost_usd": round(sum(costs.values()), 2),
        "cost_by_bucket": {bucket: round(costs[bucket], 2) for bucket in BUCKETS},
        "unpriced_models": sorted(m for m in unpriced if m),
    }


def session_rows(path, prices):
    path = Path(path).expanduser()
    yield agent_row(path, {}, prices)
    for transcript in sorted((path.with_suffix("") / "subagents").glob("*.jsonl")):
        meta_file = transcript.with_suffix(".meta.json")
        meta = json.loads(meta_file.read_text(encoding="utf-8")) if meta_file.exists() else {"agentType": "?"}
        yield agent_row(transcript, meta, prices)


def summary(rows):
    groups = defaultdict(lambda: {"agents": 0, "calls": 0, "tokens": Counter(), "cost_usd": 0.0})
    for row in rows:
        group = groups[row["agent"]]
        group["agents"] += 1
        group["calls"] += row["calls"]
        group["tokens"].update(row["tokens"])
        group["cost_usd"] += row["cost_usd"]
    tokens = sum((group["tokens"] for group in groups.values()), Counter())
    tools = sum((Counter(row["tool_result_chars"]) for row in rows), Counter())
    costs = sum((Counter(row["cost_by_bucket"]) for row in rows), Counter())
    return {
        "by_agent_type": {
            name: {**group, "tokens": dict(group["tokens"]), "cost_usd": round(group["cost_usd"], 2)}
            for name, group in sorted(groups.items(), key=lambda item: -item[1]["cost_usd"])
        },
        "tokens": {bucket: tokens[bucket] for bucket in BUCKETS},
        "thinking_tokens": sum(row["thinking_tokens"] for row in rows),
        "cost_usd": round(sum(row["cost_usd"] for row in rows), 2),
        "cost_by_bucket": {bucket: round(costs[bucket], 2) for bucket in BUCKETS},
        "tool_result_chars": dict(tools.most_common()),
        "unpriced_models": sorted({model for row in rows for model in row["unpriced_models"]}),
    }


def hours(start, end):
    if not start or not end:
        return 0.0
    parse = lambda stamp: datetime.fromisoformat(stamp.replace("Z", "+00:00"))
    return (parse(end) - parse(start)).total_seconds() / 3600


def millions(count):
    return f"{count / 1e6:,.1f}M"


def text_report(rows, totals, top):
    main = [row for row in rows if row["agent"] == "main"]
    start = min((row["start"] for row in main if row["start"]), default=None)
    end = max((row["end"] for row in main if row["end"]), default=None)
    tokens = totals["tokens"]
    costs = totals["cost_by_bucket"]
    lines = [
        f"{len(main)} session(s), {len(rows) - len(main)} sub-agents, {start} -> {end}",
        f"cost ${totals['cost_usd']:,.2f}: "
        + ", ".join(
            f"{bucket} {millions(tokens[bucket])} ${costs[bucket]:,.2f}" for bucket in BUCKETS if tokens[bucket]
        )
        + f" (thinking {millions(totals['thinking_tokens'])} of the output)",
        "",
        f"{'agent type':<28}{'agents':>7}{'calls':>7}{'read':>9}{'written':>9}{'output':>8}{'cost $':>10}{'share':>7}",
    ]
    for name, group in totals["by_agent_type"].items():
        written = group["tokens"]["write_5m"] + group["tokens"]["write_1h"]
        share = group["cost_usd"] / totals["cost_usd"] if totals["cost_usd"] else 0
        lines.append(
            f"{name[:27]:<28}{group['agents']:>7}{group['calls']:>7}{millions(group['tokens']['read']):>9}"
            f"{millions(written):>9}{millions(group['tokens']['output']):>8}{group['cost_usd']:>10,.2f}{share:>7.0%}"
        )
    lines += ["", "main sessions: peak context, mean context, calls, cache rebuilds, wall hours"]
    for row in main:
        lines.append(
            f"  {Path(row['file']).stem[:8]}  {row['peak_context']:>9,}  {row['mean_context']:>9,}  {row['calls']:>5}"
            f"  {row['cache_rebuilds']:>4}  {hours(row['start'], row['end']):>5.1f}"
        )
    lines += ["", f"top {top} sub-agents by cost: $, calls, peak context, model, description"]
    for row in sorted((row for row in rows if row["agent"] != "main"), key=lambda row: -row["cost_usd"])[:top]:
        model = max(row["models"], key=row["models"].get, default="?")
        lines.append(
            f"  {row['cost_usd']:>8,.2f}  {row['calls']:>5}  {row['peak_context']:>9,}  {model}  "
            f"{row['agent']}: {row['description'][:60]}"
        )
    tools = list(totals["tool_result_chars"].items())[:6]
    lines += ["", "tool results read (characters): " + ", ".join(f"{name} {chars / 1e6:.1f}M" for name, chars in tools)]
    if totals["unpriced_models"]:
        lines.append("no price for: " + ", ".join(totals["unpriced_models"]) + " (counted at $0; see --prices)")
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("sessions", nargs="+", help="main-session transcripts (.jsonl)")
    parser.add_argument("--json", action="store_true", help="print every agent row and the totals as JSON")
    parser.add_argument("--prices", help="JSON file of per-model prices that add to or replace the built-in ones")
    parser.add_argument("--top", type=int, default=10, help="sub-agents listed in the text report (default 10)")
    args = parser.parse_args()

    prices = PRICES | (json.loads(Path(args.prices).read_text(encoding="utf-8")) if args.prices else {})
    rows = [row for session in args.sessions for row in session_rows(session, prices)]
    totals = summary(rows)
    if args.json:
        json.dump({"agents": rows, "totals": totals}, sys.stdout, indent=1)
        print()
    else:
        print(text_report(rows, totals, args.top))


if __name__ == "__main__":
    main()
