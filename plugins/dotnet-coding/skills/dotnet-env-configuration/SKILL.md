---
name: dotnet-env-configuration
description: Set up a .NET app that is configured through environment variables, cleanly and from end to end - short names such as SEARCH_MAX_RESULTS that map to Search:MaxResults by one rule instead of a list of aliases, section and setting names that fit that rule, options classes with defaults and FluentValidation checks that stop the start and name the wrong setting, the precedence of appsettings, .env, environment and command line, .env.example and Docker Compose files, and tests that keep code and .env.example in step. Use this whenever you start or containerize a .NET app that people configure with a .env file or environment variables, add, rename or regroup settings, want to get rid of Section__Setting names, write a .env.example or a compose file for a .NET app, or chase a setting that is ignored, half applied or wrong only in the container, even if the user only says "make this configurable". Not for settings users edit at runtime in the app, feature flags or choosing a secret store.
---

# Environment-based configuration in .NET

The goal: someone who has never seen the code copies `.env.example` to `.env`, fills in two or three lines and starts
the container. A wrong value stops the start with a sentence that names the setting. Nobody maintains a list that
translates names.

```
.env                          the app
SEARCH_MAX_RESULTS=50   ──►   Search:MaxResults   ──►   SearchOptions.MaxResults   ──►   validated at start
```

One rule carries it all: **the section ends at the first underscore, every other underscore is dropped, and a number of
its own is a list index.** .NET ignores case in keys, so `SEARCH:MAXRESULTS` is `Search:MaxResults`. The price is a
constraint on names, and that constraint makes for better names.

Checked with .NET 10 and 11, FluentValidation 12 and Docker Compose 5.8. The project's own rules win.

## Setting it up

1. **Name the sections and settings** by the rules below. Do this first: a rename later breaks every `.env` out there.
2. **Copy [templates/EnvironmentNames.cs](templates/EnvironmentNames.cs)** and call `builder.AddEnvironmentNames()`
   right after the builder is created, before anything reads the configuration.
3. **Copy [templates/Options](templates/Options)** and register each options class with
   `AddOptionsWithFluentValidation<T>(T.Section)`.
4. **Write `.env.example`** and the compose file.
5. **Copy [templates/SettingNameTests.cs](templates/SettingNameTests.cs)**, so that a new setting without its line in
   `.env.example` fails a test.

An existing app takes the same steps; see [Moving an existing app](#moving-an-existing-app).

## Names

- **A section is one word:** `Search`, `Oidc`, `Smtp`. `OpenIdConnect` would need `OPENIDCONNECT_...`, which nobody
  guesses. Take the short name the industry uses.
- **Settings lie directly in their section.** The rule can't reach a third level: `STORAGE_S3_BUCKET` is
  `Storage:S3Bucket`, not `Storage:S3:Bucket`. Make a nested group a section of its own (`S3:Bucket`) or put its name
  into the setting. Only the entries of a list may be objects: `SMTP_ACCOUNTS_0_PASSWORD` is
  `Smtp:Accounts:0:Password`.
- **No section named after the app.** It runs alone in its container, so `YourApp:` in front of every key is noise.
- **Group by what the operator sets up, not by which class reads it.** Two options classes may share a section. What
  belongs to the host goes to `Server`, the database to `Database:ConnectionString` rather than
  `ConnectionStrings:YourApp`.
- **A noun or verb without "-ing":** `Fetch`, not `Fetching`. `Logging` belongs to .NET and stays.
- **The name carries the unit** when the type doesn't: `DelayMs`, `MaxBodyBytes`, `RetentionDays`.
- **Stay clear of names the platform sets.** Docker sets `HOSTNAME` to the container id, which .NET reads as the key
  `Hostname`. Kubernetes adds `SEARCH_PORT=tcp://...` for a service named `search`, which would land in `Search:Port`:
  set `enableServiceLinks: false` on the pod.

## The mapping

`EnvironmentNames` adds a second environment source **below** .NET's own, so both forms work and the explicit one wins:

```
appsettings.json < appsettings.{Environment}.json < user secrets < SEARCH_MAX_RESULTS < Search__MaxResults < command line
```

- **Keep the `__` form working.** Libraries, hosting guides and `Logging__LogLevel__Default` rely on it. Document the
  short form alone and mention the other in one line.
- **Don't write an alias table.** It is one more place to forget, and it hides that a name doesn't fit the rule.
- **Unknown variables are harmless.** `LC_ALL` becomes `LC:ALL`, which nothing binds.
- **.NET 10** has no `VariableNameTransformation`. Fill a memory source instead, in the same place:

  ```csharp
  var shortNames = new MemoryConfigurationSource
  {
      InitialData = ShortNames()
  };

  // http_proxy and HTTP_PROXY are one key, and a second one would throw
  private static IEnumerable<KeyValuePair<string, string?>> ShortNames() =>
      Environment
          .GetEnvironmentVariables()
          .Cast<DictionaryEntry>()
          .Select(variable => KeyValuePair.Create(KeyOf((string)variable.Key), (string?)variable.Value))
          .DistinctBy(variable => variable.Key, StringComparer.OrdinalIgnoreCase);
  ```

## Options classes

```csharp
public class SearchOptions
{
    public const string Section = "Search";

    /// <summary>
    /// The most results one search returns.
    /// </summary>
    public int MaxResults { get; set; } = 25;
}

public class SearchOptionsValidator : AbstractValidator<SearchOptions>
{
    public SearchOptionsValidator()
    {
        RuleFor(options => options.MaxResults)
            .InclusiveBetween(1, 100)
            .WithMessage("Search:MaxResults must be between {From} and {To}.");
    }
}
```

```csharp
builder.AddEnvironmentNames();
builder.Services.AddValidatorsFromAssemblyContaining<Program>(ServiceLifetime.Singleton, includeInternalTypes: true);
builder.Services.AddOptionsWithFluentValidation<SearchOptions>(SearchOptions.Section);
```

- **The default stands in the class**, so an empty `.env` gives a working app. `appsettings.json` holds what an operator
  should see, not a second copy of every default.
- **Require as little as possible.** Each required setting is a step between a user and a running app.
- **The message names the whole key and says what to write.** Whoever reads it has a log and a `.env`, not the code.
  Never put the value of a secret into it.
- **`IOptions<T>` keeps the value from the start; `IOptionsMonitor<T>` follows a reload.** Variables never change while
  the process runs, so `IOptions<T>` is right here. Use the monitor when another source can reload.
- **What is needed before the host is built** (connection string, telemetry endpoint) is read from
  `builder.Configuration`, where no validator runs. Check it by hand in one place and throw with the same kind of
  message.
- **Secrets are plain settings here:** empty by default, never in `appsettings.json`, never logged.

## What the binder does with odd values

| Value | Result | So |
|---|---|---|
| `SEARCH_NAME=` (empty) | sets an empty string over the default; an `int` fails, an `int?` becomes `null` | leave a line commented out instead of empty; treat empty as "not set" in the validator |
| `SERVER_TIMEOUT=30` for a `TimeSpan` | 30 **days** | name the unit and take an `int`, or parse `hh:mm:ss` strictly |
| `SEARCH_ORDER=a,b` for a list | ignored | one variable per entry: `SEARCH_ORDER_0`, `SEARCH_ORDER_1` |
| `SEARCH_ORDER_0=z`, with `[a, b, c]` in `appsettings.json` | `z, b, c` | don't put list defaults into a file |
| `SEARCH_ORDER_0=z`, with a default list in the class | the default **plus** `z` | start with an empty list and apply the default where it is read |
| `SEARCH_MAX_RESULT=7` (a typo) | ignored without a word | see below |

A typo is the most common mistake and the quietest. For a section that one options class owns completely,
`BindConfiguration(section, binder => binder.ErrorOnUnknownConfiguration = true)` turns it into a failed start that
names the key. Leave it off where two classes share a section or something reads a key by hand: it would refuse theirs.

## `.env.example` and Docker Compose

```bash
# Copy to .env. SECTION_SETTING_NAME sets Section:SettingName. A commented line shows the default.

# Required. Any long random text: openssl rand -hex 32
POSTGRES_PASSWORD=

# How many results one search returns, 1 to 100
# SEARCH_MAX_RESULTS=25
```

```yaml
services:
  app:
    env_file: .env
    environment:
      DATABASE_CONNECTION_STRING: "Host=postgres;Database=app;Username=app;Password=${POSTGRES_PASSWORD:?set it in .env}"
```

- **Required lines first and uncommented, the rest commented out with the default.** One or two lines of help each: what
  it does and its range. The long explanation goes into the docs.
- **Commit `.env.example`, ignore `.env`.**
- **`environment` in the compose file wins over `env_file`.** Put only what the compose file itself decides there, such
  as the address of its own database.
- **`${NAME:?message}`** stops `docker compose up` when a required value is missing.
- **Compose changes unquoted values:** `abc$def` loses `$def`, and ` #` starts a comment. Generate secrets with
  `openssl rand -hex 32`, and tell people to write anything else in single quotes.
- **`dotnet run` doesn't read `.env`.** Give developers working values in `appsettings.Development.json` that match the
  compose file with the development services. No package for it.
- **Development values must not work in production.** Keep the two compose files apart, and refuse a development switch
  outside `Development`.

## Moving an existing app

1. List all keys: the options classes, `configuration["..."]`, `GetSection`, `GetConnectionString`, the `appsettings`
   files, compose files, CI and docs.
2. Write a table old key, new key, variable, and settle it with the user before you touch code. Names are the part they
   have to live with.
3. Rename in one commit, everywhere. An old name is not an error for .NET, it is just ignored. So if the app is
   deployed, say so in the release notes and let the start fail with "`OLD_NAME` is now `NEW_NAME`" for one version.
4. Anything stored under a key, such as settings saved in a database, needs a migration.
5. Add the mapping, the test and `.env.example`, then start the container with only the required lines set.

## Before you finish

- The app starts with only the required variables, and with one of them missing it stops and names it.
- A short name reaches its setting in the running container, not only in a unit test of `KeyOf`.
- `SettingNameTests` is green, and red after you delete a line of `.env.example`.
- `git grep` finds none of the old names.
