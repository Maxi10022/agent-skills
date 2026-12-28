# Convention tests for production code

A rule that lives only in a document drifts. The structure rules in `SKILL.md` that a pattern can see are held by
tests that read the production sources and fail on a violation, with an exemption list so they can land in a codebase
that doesn't comply yet. This is the ratchet of `csharp-test-formatting`'s `convention-tests.md`, applied to
`src/` instead of the tests.

## Which rules, and how they are found

Line based and regex based, no Roslyn; each rule is one entry in the violation list of a file. Names are the test
names a failure shows.

| Rule | Check |
|---|---|
| A line over 120 columns | any line longer than the limit; in a Razor file only its directives and its `@code` block count |
| `#region` | `^\s*#(end)?region\b` |
| A comment block | two consecutive `//` lines (not `///`) |
| A `<summary>` with text beside its tags | `^\s*///.*(<summary>\s*\S\|\S\s*</summary>)`: the opening and the closing tag stand alone |
| Markdown in XML docs | a backtick in a `///` line; code is `<c>` or `<see cref>` |
| XML docs on a `private` or `internal` member | a `///` block whose next line that is no attribute starts with that modifier |
| A type in a file not named after it | a type declaration in the first column whose name is not the file name up to its first dot; beside that type, others whose names start with it are fine (`IssueKeyValidator` in `IssueKey.cs`); a nested type is indented and doesn't count |
| Namespace differs from the folder | the file-scoped `namespace` against `<RootNamespace>` plus the file's folders |
| `Program.cs` over 20 lines | the host's composition root stays a list of calls |
| A static method taking a service (`IDocumentSession`, `HttpClient`, `TimeProvider`, `ILogger`) | a `static` signature with such a parameter, outside the project's allowed kinds (extension blocks, handlers) |
| A method of more than four parameters | counted without a `CancellationToken`; a record or options type takes the rest |

Types that are one file's own satellites stay out of the first rule by the project's list of exceptions (a command and
its handler, a value object and its `extension` block): put the exception into the regex, never into the exemptions.

## The ratchet

```csharp
public partial class FormattingTests
{
    // Today's violators: an entry goes when its file is swept, nothing new is ever added
    private static readonly HashSet<string> Exempt =
    [
        "src/YourApp/Webhooks/WebhookDispatcher.cs: line over 120",
        "src/YourApp/Webhooks/Webhook.cs: WebhookStatus"
    ];

    [Fact]
    public void Source_Keeps_The_Layout()
    {
        // Act
        var violations = AllViolations().Except(Exempt).ToList();

        // Assert
        Assert.True(violations is [], Listing(violations));
    }

    [Fact]
    public void Every_Exemption_Still_Applies()
    {
        // Act
        var stale = Exempt.Except(AllViolations()).ToList();

        // Assert
        Assert.True(stale is [], Listing(stale));
    }
}
```

- **A violation is one string**, `path: rule` (`path: TypeName` for a misplaced type), so an exemption matches it
  exactly and a failure lists entries that can be pasted straight into the set.
- **`Every_Exemption_Still_Applies` is the ratchet.** Fixing a file makes its entry stale, and the stale entry fails,
  so the list only shrinks. A convention you break is fixed, not exempted; the only entries are the ones written the
  day the rule arrives.
- **A rule has a theory of its own cases**: one `[InlineData(path, text, violation)]` per way to break it, and one
  `Layout_Kept_Is_No_Violation` theory per exception it must leave alone (a record beside a `file` type, a nested
  class, `///` lines, two comments split by a blank line). The regex is code; test it like code.
- **Sources are found once**: every `*.cs` (and the `@code` of `*.razor`) under `src/`, relative paths, sorted, with a
  `Sources_Exist_To_Check` test so an empty glob can't pass the suite silently.

## Adopting

1. Write the rules you want with their theory cases first; run them over the real sources.
2. Paste every reported violation into `Exempt` and commit that alone, with the rules.
3. Sweep one feature at a time, deleting its entries in the commit that fixes it, moves and renames before behavior.
4. Once the list is empty, delete the exemption mechanism and keep the two tests.
