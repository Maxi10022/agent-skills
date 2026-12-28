---
name: concise-docs
description: Write and clean up the text of a repository so that people and agents want to read it - READMEs, docs pages, CLAUDE.md and AGENTS.md files, notes beside the code, comments in compose, .env and config files. Covers what deserves to be written at all, one home per fact, one entry point per reader, the point first in plain sentences without filler, history or a label on everything, when a table or list helps, and how to cut bloated docs down without losing facts. Use this whenever you write, extend, shorten or review a README, a docs page, an agent instructions file or a config comment, when a task is about to leave plans, reports or screenshots in the repository, or when the user says docs are too long, sound like AI, or that agents lose their way in them. Not for code comments and XML docs in C# (csharp-code-structure), commit messages (git-commit) or marketing copy.
---

# Concise docs

Every line in a repository is read again and again, by people with little time and by agents that take it for the truth.
A useless line costs both, and an outdated one misleads them. So most of the work is deciding what not to write.

[references/before-after.md](references/before-after.md) shows texts an agent wrote and what they became. Read it before
you write a README or rewrite existing text.

The project's own writing rules win.

## Before you write a line

- **Does something already say it?** The code, a test, a setting's own help text, another page. Then link, or write
  nothing.
- **Who needs it, and what do they do next?** Name that reader. If you can't, the line has none.
- **Will it still be true in three months?** Plans, progress, reports, review notes and screenshots of a finished task
  won't. They go into a folder Git ignores, such as `.context/`, or into the reply.

## One home per fact

A fact stands in one place, and the others link there. Two copies drift, and nobody can tell which one is right. When
you change a fact, search for its second copy and replace that with a link.

| Reader | Starts at | Finds there |
|---|---|---|
| someone new | `README.md` | what it is, why they would want it, how to start it, links |
| a user or operator | a docs page per task | the steps, then the reference |
| an agent | one `CLAUDE.md` or `AGENTS.md` | which task needs which document, how to build and test, where things go |
| whoever edits a folder | a short note in that folder | what bites there, and what to do instead |

- **The agents' file is a map, not a second handbook.** It is loaded in every session, so each line has to earn that.
- **A trap note leaves with its trap.** So does a line in the backlog once it is settled.
- **A decision is one table row:** what was decided, and why.

## How it reads

- **The point first.** The reader should be able to stop after the first sentence and still have the answer.
- **Write from the reader's side.** Someone choosing a tool wants to know what it does for them. Which framework it is
  built on matters only to those who work on it.
- **Plain words in whole sentences.** One idea each, mostly under 25 words.
- **Short, but not compressed.** "An import is a message" is short and says nothing until you decode it. Spell out the
  step between two facts. A sentence the reader has to read twice is too short, however correct it is.
- **Present tense, no history.** What the thing does today. "Since", "no longer" and "now" belong to Git.
- **The reason once.** A rule without one gets broken; a reason given three times gets skipped.
- **Concrete.** The command, the value, the name: "at least 4 GB", not "sufficient memory".

Leave out:

- filler: "note that", "simply", "basically", "it's worth mentioning", "seamless", "robust", "comprehensive";
- a sentence that announces the next one, and a summary that repeats the page;
- a contrast with something nobody claimed ("not just a tool, but a platform");
- a third item added only because lists of three sound complete;
- praise of the project by itself.

## How it looks

- **Form follows content.** Prose for a thought, a list for things of the same kind, numbers for steps in order, a table
  for what is compared by the same columns, a diagram for a flow.
- **Don't label everything.** A bold lead-in helps someone find one item among many. On every sentence it is noise, and
  on a list of two it is more label than text.
- **A heading earns its place** when a reader would jump to it. Three lines need none.
- **Break up a long paragraph** at its second idea. If it still is a wall of text, it says too much.
- **Vary it.** When every row starts with "You ..." or every section has the same shape, the reader stops reading words.
- **Config comments are one line** and say what the names can't: `# Development only`. The rest goes to the docs page.

## Cutting bloated docs

1. **Measure**, so that you and the user see the same problem: `git ls-files '*.md' | xargs wc -w | sort -n | tail -20`.
2. **Sort each file:** true and needed, true but told elsewhere, or a record of finished work. The last kind is usually
   the bulk.
3. **Show the user** what goes and what stays before you delete. Work in a worktree of your own if others use the
   checkout.
4. **Move what still holds** out of the records first: a reason to the decisions, an open point to the backlog, a trap
   beside its code.
5. **Rewrite what stays**, don't trim it. Shaving words off a bad structure leaves a shorter bad structure.
6. **Delete in one commit** and name in its body the last commit that has the originals.
7. **Have a fresh reader compare old and new** for lost facts. There are always a few; put them back.
8. **Write down the rule that stops it growing back** in the agents' file, or the next long task refills the folder.

## Before you finish

- Read it once as the person it is for. Wherever you skip, cut.
- No fact stands twice, and every link works.
- Every command was run and every claim checked against the code.
- The text got shorter or answers a question it didn't before.
