# Holding the structure

A rule that lives only in a document drifts, fastest where agents write the code. What a pattern can see is held by a
test or an analyzer whose message says what to do instead.

| Rule | Held by |
|---|---|
| Slices depend one way, shared code names no slice, every root folder has a place | [SliceLayerTests.cs](../templates/Conventions/SliceLayerTests.cs) |
| No test project references another, the design system references nothing | [ProjectBoundaryTests.cs](../templates/Conventions/ProjectBoundaryTests.cs) |
| Namespace = folder, a second type's name, the length of `Program.cs` | `convention-tests.md` of the skill `csharp-code-structure` |
| Code and `.env.example` name the same settings | `SettingNameTests.cs` of the skill `dotnet-env-configuration` |
| No direct clock, no random ids | `BannedApiAnalyzers`, below |
| Style | `.editorconfig` with `EnforceCodeStyleInBuild` and warnings as errors |

The templates need xUnit v3 and nothing else. They read source files, so they see code no compiler complains about, but
also only what is written out: a slice named through a shortened namespace (`Loans.Loan` inside `YourApp.Books`) passes
`SliceLayerTests` unseen.

## Banned APIs

In `src/Directory.Build.props`, for every project:

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />
  <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" />
</ItemGroup>
```

`BannedSymbols.txt`, where the text after `;` is what the author of the violation reads:

```
P:System.DateTime.UtcNow;Never read the clock: inject TimeProvider and call GetUtcNow()
P:System.DateTimeOffset.UtcNow;Never read the clock: inject TimeProvider and call GetUtcNow()
M:System.Guid.NewGuid;Never make a random id: call Guid.CreateVersion7(time.GetUtcNow()) with the injected TimeProvider
M:System.Threading.Tasks.Task.Delay(System.TimeSpan);Never wait on the real clock: Task.Delay(span, time, ct)
```

An intended use carries `#pragma warning disable RS0030` with its reason.

## Writing such a test

- **Give each rule cases of its own**, one that breaks it and one that keeps it. The pattern is code.
- **Prove that it looks at something.** After a move, a path-based test finds no files and passes. Fail on an empty list
  and on an unknown folder.
- **An existing codebase** gets the rule with today's violations as exemptions, in a list that may only shrink.
- **Don't test taste.** A rule that needs a reader belongs in the review.
