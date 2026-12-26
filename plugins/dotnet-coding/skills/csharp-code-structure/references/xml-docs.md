# XML docs

The rules behind "Comments and docs" in `SKILL.md`, read off docs the maintainer wrote by hand. They hold for `.cs`
files and for the `@code` of components. The project's own rules win.

## Contents

- [The shape](#the-shape)
- [What gets docs](#what-gets-docs)
- [Types that carry data](#types-that-carry-data)
- [Methods](#methods)
- [Words](#words)
- [Sweeping a codebase](#sweeping-a-codebase)

## The shape

**A `<summary>` has its tags on lines of their own**, even when it would fit on one line. The text then starts in the
same column in every doc, and a second sentence or a `<param>` changes only its own line in a diff.

```csharp
// Before
/// <summary>The books a customer has on loan, the latest first.</summary>

/// <summary>The books a customer has on loan, the latest first. Overdue
/// ones are included.</summary>

// After
/// <summary>
/// The books a customer has on loan, the latest first.
/// Overdue ones are included.
/// </summary>
```

- **One sentence is the norm.** A second or third is there only for a fact the caller needs, never for a design reason.
- **Each sentence is one line** and starts a new one. A sentence past the column limit is shortened, not wrapped: one
  that needs two lines says two things.
- **`<param>`, `<typeparam>`, `<returns>` and `<exception>` stay on one line** while tag and text fit
  (`/// <param name="City">The city the shelf stands in.</param>`). Otherwise, and with a second sentence, they take
  the shape of a summary.
- **The order is** summary, `<param>`, `<typeparam>`, `<returns>`, `<exception>`, then the attributes.
- **No `<remarks>`, `<para>` or `<example>`.** What doesn't fit the summary belongs in the project's docs, or in a `//`
  line at the statement it explains.

## What gets docs

| Code | Docs |
|---|---|
| a type that carries data: projection, stored document, command, event, value object, API contract, options | whole: the type and every member, see below |
| a public interface | the interface and each member; an implementation repeats nothing |
| any other public type or member | a summary when its name and signature don't tell the contract; none when it would only repeat the name |
| a component's `[Parameter]` | as any other public member |
| anything `private` or `internal`, test helpers | none; a `//` line where a reason must be kept, since its reader has the code open |

A `//` line above a public member, or between the parameters of a record, that says what it *is* belongs in its XML
docs: callers see those in the IDE and never see the `//`.

## Types that carry data

Such a type is read far from its declaration: in a query, a page, an event stream, a tool schema. **So it is documented
whole**, the self-evident `Id` included, because a gap reads as an oversight and leaves the reader guessing which
members were left out on purpose.

A positional record has one `<param>` per parameter, in the order of the parameters:

```csharp
/// <summary>
/// Represents a customer as the catalog lists it.
/// </summary>
/// <param name="Id">Unique identifier of the customer.</param>
/// <param name="Name">Display name of the customer.</param>
/// <param name="Country"><inheritdoc cref="CountryCode" path="/summary/node()"/></param>
/// <param name="Shelves">
/// The shelves the customer may borrow from.
/// Empty for a customer who may borrow from all of them.
/// </param>
/// <param name="BlockedAt">When the customer was blocked, <c>null</c> while they may borrow.</param>
public record Customer(
    Guid Id,
    string Name,
    CountryCode Country,
    ImmutableArray<Guid> Shelves,
    DateTimeOffset? BlockedAt
);
```

A member declared in the body has a `<summary>` of its own, computed ones too:

```csharp
/// <summary>
/// How many books the customer may have on loan at once.
/// </summary>
public int Limit { get; init; } = 5;
```

- **Say what the type can't:** what `null`, empty or a default means, the unit, the format, whether a bound is
  included, what an id points to.
- **A meaning is written once.** A member whose type is a documented value object takes that type's summary with
  `<inheritdoc cref="..." path="/summary/node()"/>`. The compiler copies the tag into its XML file unresolved: the IDE
  follows it, but check any other tool that reads the file.
- **An enum** has a summary on each member whose name doesn't settle when it applies.
- **A projection class, handler or validator** in the same file is not the data; it follows the rows above.

## Methods

A summary is often enough. Add a tag when it says more than the name and the type do:

```csharp
/// <summary>
/// Fetches and decrypts a stored secret.
/// </summary>
/// <param name="id">The id the secret was stored under.</param>
/// <returns>The decrypted secret, or <c>null</c> when there is none.</returns>
public async Task<string?> GetSecretAsync(Guid id)
```

- **Document all parameters or none.** With a documentation file on, the compiler warns about a method that documents
  only some (CS1573).
- **`<returns>`** says what an empty result means, never "a task that ...".
- **`<exception>`** names what a caller is meant to catch and when it is thrown, not every guard.

## Words

- State the contract as a caller sees it: what it is or does, and the edge they must know. How it works, which
  alternative was rejected and what changed are not the contract.
- A reader who has not seen the file must understand it: "The newest of them." needs the member above it to mean
  anything, "The newest running jobs." doesn't.
- Start a member that is a value with the noun ("The city ..."), a `bool` with "Whether", a method with a verb in the
  third person ("Fetches ..."). Never "Gets or sets".
- XML docs are XML, not Markdown: `<c>null</c>` for a literal, `<see cref="Customer"/>` for a type or member,
  `<paramref name="id"/>` for a parameter. Backticks show up as backticks. Write `<` and `&` as `&lt;` and `&amp;`.
- Every sentence ends with a period.

## Sweeping a codebase

1. Expand collapsed summaries with a script, in a commit that changes nothing else, so nobody has to review it by eye.
2. Then go folder by folder with the code open: delete docs that shouldn't exist, complete the types that carry data,
   shorten what is too long. Read the member before you rewrite its sentence; a doc made up from the name is worse
   than none.
3. Move a design reason you cut to a `//` line at the statement it explains, or to the project's docs. Don't lose it.
4. Add the checks for the shape from [convention-tests.md](convention-tests.md) in the commit that makes them pass.
