# Blazor

For interactive server apps; the folders hold for any Blazor project.

## Folders

```
src/YourApp/
  Components/
    App.razor  Routes.razor  _Imports.razor
    Books/  Loans/                pages and components of a slice, flat
    Layout/                       the shell
    Pages/                        documents that belong to no slice: error, not found
    Shared/                       components several slices use
  Loans/                          the slice's C# without UI: Formats, Forms, ValueObjects
  Common/  Security/
```

- **Everything with markup is under `Components/`.** It is where every Blazor developer looks first, so this folder
  stays although the others of its kind go.
- **`Components/` holds no plain `.cs`.** What several components share, or a test drives, goes to the slice at the root
  or to `Common/`. The exception is a component's own `.razor.cs`.
- **A new page** is one `@page` component in `Components/<Slice>/`, plus its entry in the navigation.
- **The shared `_Imports.razor` imports no slice**, or every page can name every slice without a trace.

## A component's C#

Split it by who uses it:

| Where | What |
|---|---|
| `@code`, at the end of the `.razor` | what the markup touches: parameters, injections, loaded data, the methods it calls |
| `.razor.cs` | the steps behind those methods once they are more than a few lines, enums of this component alone, and what a source generator needs (`[GeneratedRegex]`, `[LoggerMessage]`), which doesn't work in `@code` |

The methods the markup calls orchestrate named steps, so `@code` reads as what the page does. A small component is
`@code` alone. Neither extreme works: one block of several hundred lines hides the page, and a `.razor` without any C#
makes the reader open two files for everything.

## Forms

- **The model lies in `<Slice>/Forms/`, its validator under it.** The assembly scan finds it, so a component needs no
  setup for validation.
- **Check on submit, then on every keystroke while a field is wrong, never on leaving a field.** A message that appears
  or goes on blur moves the button under the click.
- **The backend checks again** with the same shared rules, and the form shows its refusal under the field.
- Keep handlers readable: no call with a lambda with a call in one line. Name the inputs in a block body.

## Rules for components as tests

A convention test that reads `.cs` files doesn't see `@code`. Read the `@code` block of `.razor` files too, or the rules
end where most of the UI's code is.
