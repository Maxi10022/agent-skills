---
name: dotnet-app-structure
description: Where things go in a .NET application and what may depend on what - vertical slices at the project root, what belongs in a slice's root and in its subfolders, the one shared folder, folder and slice names, one-way dependencies between slices, a short Program.cs with one Add<Slice>() per slice, options and FluentValidation as the standard, independent test projects, and the convention tests that hold it all. Covers Blazor hosts and Marten/Wolverine backends in references. Use this whenever you start a .NET app, add a slice, project or folder, wonder where a file or shared type belongs, restructure or rename folders and namespaces, split a project, or review a layout, even if the user only says "clean up the folders" or "where should this go". Not for how a member or file reads (csharp-code-structure), environment variables (dotnet-env-configuration) or test style.
---

# Structure of a .NET app

A reader who opens the project folder should see what the app does, and an agent should find the place for a new file
without asking. So the root lists the slices of the product, one folder holds what they share, and tests keep both true.

The rules come from restructuring a real application three times. The project's own rules win; name a conflict in your
reply.

- [references/blazor.md](references/blazor.md): components, code-behind, forms. Read it for a project with `.razor`
  files.
- [references/critter-stack.md](references/critter-stack.md): events or documents, messages or services, and what a
  rename breaks. Read it for a project on Marten or Wolverine.
- [references/enforcement.md](references/enforcement.md): the tests and analyzers that hold these rules. Read it when
  you set up a project or add a rule.

## The layout

```
src/YourApp/
  Program.cs                      a list of calls, 20 lines at most
  Books/  Customers/  Loans/      the slices, directly at the root
  Search/  Import/
  Common/<Folder>/                what serves the whole app: Options, Urls, Http, Telemetry
src/YourApp.Tests/                mirrors the folders of its project
```

- **Slices sit at the root, without a `Features/` box.** The box says what kind of code is inside, not what it does, and
  costs a level in every path and namespace.
- **One shared folder.** `Common/` in an app; `Infrastructure/` in a pure backend, where the shared part is mostly
  server setup. Then every other root folder is a slice. Don't use both, and don't split "setup" from "shared types":
  slices use either. In an app with a sign-in, `Security/` may stand beside `Common/` under the same rules.
- **What is a slice?** It has product behavior of its own. "Every service would need it" is the wrong test: API keys are
  needed everywhere and are still a slice, because issuing and revoking them is something the product does. A sign-in
  that only checks policies is shared code; accounts with a page and a password are a slice.
- **Namespace = folder**, always.

## Inside a slice

```
Loans/
  LoansConfiguration.cs           AddLoans(): everything the slice registers
  ILoanReader.cs                  a contract other slices call
  Endpoints/  Events/  Options/  Projections/  Requests/  ValueObjects/      by kind
  Reminders/  Fines/              by topic, once the slice is large
```

- **The root holds the configuration class and what others call.** It is the slice's front door, so a file in it has to
  earn its place. Everything else goes into a folder from the start; loose files at the root are how one slice ends up
  with fifty.
- **By kind first, by topic when the slice grows.** A type that belongs to a topic goes there, not to its kind: a
  `FineRules` lies in `Fines/`. A folder for a single file is fine for a usual kind, not for a topic.
- **A very small slice stays flat.** Four files need no folders.
- **A type two slices use stays with its owner**, in the root as a contract. It moves to the shared folder only when no
  slice owns it. Otherwise the shared folder fills up with other slices' business.
- **Copies are fine when the two may drift apart.** Ask whether both places have to change together. If not, duplicate.

## Names

- **An operation is singular, a collection plural:** `Search`, `Import`; `Loans`, `Customers`.
- **No "-ing", no abbreviations:** `Formats`, not `Formatting`; `Security`, not `Auth`. The noun names what is inside:
  `Checks`, `Imports`, `Relevance`.
- **A folder never has the name of a type inside it**, nor of one you use everywhere. A slice named `Activity` hides
  `System.Diagnostics.Activity` in the whole project.
- **The name of the outside thing beats a cryptic general one:** a facade for one vendor's API is named after the
  vendor, not `Compat`.

## Dependencies

- **Slices depend in one direction**, from a list of layers. When a lower slice needs a higher one, it owns an interface
  and the higher one implements it. That keeps a slice readable without the ones above it.
- **Shared code names no slice**, for the same reason and with the same way out.
- **Slices use each other's contracts, events and messages, never their internals.**
- **Don't sell this as readiness for microservices.** Slices build on each other, and assembly scanning finds the
  endpoints of a slice whose `Add<Slice>()` you left out. If the app has to scale one day, split by workload, such as
  API and workers, rather than by slice.

In a small app the layer test is optional. Add it once a slice depends on another that depends on a third.

## Setup

- **Each slice registers itself** in `<Slice>Configuration.cs` with an `Add<Slice>()`: its services, options, documents
  and message rules. No central file lists the parts of all slices.
- **Setup is plain `this` methods** on `IServiceCollection`, `WebApplicationBuilder` or `StoreOptions`. An `extension`
  block only nests every registration one level deeper. Blocks are for behavior on a type, such as `loan.IsOverdue`.
- **`Program.cs` stays a plain entry point.** It lists the calls itself: no `AddEverything()` around them, no start-up
  class, no switch for the sake of a log format.

## Settings and validation

- **Settings are the standard options pattern:** a plain class with a `Section` constant, its validator, and
  `AddOptionsWithFluentValidation<T>(T.Section)`, which checks at start. No attributes, no settings framework of your
  own.
- **`IOptions<T>` for what needs a restart, `IOptionsMonitor<T>` for what can change while the app runs.** Leave
  `IOptionsSnapshot<T>` alone: singletons can't take it, and in Blazor Server its scope lives as long as the tab. Work
  that needs steady values reads `CurrentValue` once at its beginning.
- **Settings users edit in the app are one more configuration source**, backed by the database, that reloads. Everything
  else keeps reading options. Check a section **before** it is published: an invalid value in the configuration throws
  at every read. Keep a switch outside the database that ignores the stored values, or a wrong sign-in locks everybody
  out.
- **FluentValidation checks everything:** requests, forms, options. One assembly scan registers the validators. A rule
  that several share is an extension method on `IRuleBuilder<T, ...>` (`RuleFor(x => x.Name).BookTitle()`). A small
  validator stands under its model in the same file. Real parsers stay functions that a rule calls.

Names for the environment and `.env` files: the skill `dotnet-env-configuration`.

## Projects

- **How many projects an app has is the product's decision**, not a rule of this skill. Start with one and its tests,
  and ask before you split. Untangle the dependencies first, then move, in separate commits.
- **A design system is a project of its own** once it exists, and knows nothing about the app. What a component needs of
  the app is an interface that the app implements.
- **Each project has its own tests, and no test project references another.** No shared `*.Testing` library either: a
  few hundred lines of helpers twice are cheaper than suites that can't change alone.
- **Few files in the repository root.** Build props go to `src/`, containers to `deploy/`, scripts to `scripts/`. The
  README should be on the first screen.

## Moving and renaming

A move is a change of behavior wherever a name is stored or read as text. Before you start, search for:

- type names that storage or queues keep (see [critter-stack.md](references/critter-stack.md));
- paths in strings: scripts beside components, embedded resources, convention tests, Dockerfile, CI, docs;
- what derives from a namespace: log categories in `appsettings`, OpenAPI tags, telemetry sources;
- purposes and keys of data protection, which must stay as they are or nothing decrypts.

Then:

1. **Show the target tree** and wait for a yes. Folders are taste, and the user lives with them.
2. **Move only.** No behavior change in the same commit; `git mv` keeps the history. One slice per commit, from the
   bottom layer up.
3. **Checks that work on paths move in the same commit** and have to stay as strict. A test that finds no files passes.
4. **A file whose place is unclear** isn't guessed: list it and ask.

## Ideas that were tried and dropped

They sound reasonable, so they come back. Each one was built, or planned in detail, and reverted.

| Idea | What was wrong | Instead |
|---|---|---|
| `Features/` and `Infrastructure/` as two boxes in an app | says what kind of code, not what it does; three boxes with `Components/` | slices at the root, one shared folder |
| Everything flat, shared folders beside slices | nobody could tell setup from product | one shared folder |
| Runtime settings driven by attributes | 2,700 lines, and it couldn't change the sign-in | a configuration source that reloads |
| A start-up class around `Program.cs` | an unusual entry point to fix a log format | the plain entry point |
| A shared library for test helpers | ties suites together that grow apart | a copy per project |
| Strictly one type per file | tore small validators from their model | a second type may stay if its name starts with the file's name |
| Plans, reports and screenshots in `docs/` | agents read them as the truth, long after | one entry file, and traps beside the code |

## What agents need to find

- **One entry file** (`CLAUDE.md` or `AGENTS.md`): which task needs which document, how to build and test, where things
  go. Not a second architecture document.
- **A short trap note beside the code** for what bites there and what to do instead. Remove it when the code no longer
  bites.
- **Decisions as a table**, decision and reason, one row each. A settled question loses its row.

## Before you finish

- Every new file has a place these rules name, and its namespace matches.
- No slice names a higher one, and shared code names none.
- `Program.cs` gained at most one line per new slice.
- The convention tests pass, and a new root folder is known to them.
