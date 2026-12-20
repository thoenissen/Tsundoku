# Tsundoku – Agent Instructions

These are the repository instructions for every agent and every contributor. Agent-specific files such as `CLAUDE.md` import this file and add only what applies to that one agent.

## Project

Tsundoku is a self-hosted PWA for tracking a shared manga and light novel collection per volume, with orders, AniList reading progress, barcode scanning and offline support.

[`docs/concept.md`](docs/concept.md) is the single source of truth for scope, architecture, data model and domain rules. Read the sections an issue references before working on it. When an implementation has to deviate from the concept, update the concept in the same pull request.

## Language

The repository language is English. Everything must be in English: code, identifiers, comments, documentation comments, documentation, commit messages, issues, pull requests and review comments.

The only exception are the localized UI resources for German (`*.de.resx`).

## Build, test and format

```shell
dotnet tool restore
dotnet build -c Release
dotnet test -c Release
dotnet tool run reihitsu-format --force -- <changed-path-1> [<changed-path-2> ...]
dotnet tool run reihitsu-format --check
```

- Run `reihitsu-format` over the changed paths before running tests and before committing. Always pass `--force`; without it the tool waits for confirmation when more than 25 files would change.
- `--check` verifies the formatting without writing changes and exits with code 1 if a file is not formatted. CI runs it over the whole repository.
- The build must be free of warnings. Warnings are treated as errors.
- NuGet audit advisories of low and moderate severity (`NU1901`, `NU1902`) stay warnings so that a newly published advisory does not break every build at once; fix them promptly. High and critical advisories (`NU1903`, `NU1904`) fail the build.
- Integration tests use Testcontainers (Docker) and carry the trait `Category=Integration`. Where Docker is not available, run `dotnet test --filter "Category!=Integration"`; CI runs all tests.

### Database migrations

```shell
dotnet tool run dotnet-ef migrations add <Name> --project src/Tsundoku.Data --startup-project src/Tsundoku.Data
```

- Add a migration for every model change. A unit test fails when the model and the migrations differ.
- Migrations are generated code: the analyzers skip `src/Tsundoku.Data/Migrations`, but `reihitsu-format` must still be run over them.
- Synchronized entities derive from `EntityBase`; never set `Version`, `ChangeSequence`, `UpdatedAt` or `UpdatedBy` manually.
- A migration that creates the table of a synchronized entity must call `migrationBuilder.CreateChangeSequenceTrigger("<table>")` (and `DropChangeSequenceTrigger` in `Down`). An integration test fails when a synchronized table has no trigger.
- Synchronized entities must not use owned types, and deletes never cascade: children are soft-deleted explicitly. Do not use `ExecuteUpdate` or `ExecuteDelete` on synchronized entities; they bypass versioning and soft delete.

## Workflow expectations

- Work on a branch and open a pull request; never push to `main` directly.
- Do not consider a change complete until all relevant tests pass and the formatter reports no changes.
- Add tests for every feature and every bug fix. For bug fixes, reproduce the bug in a test first.
- Fill in the pull request template (`.github/pull_request_template.md`) and delete optional sections that do not apply. Keep pull request descriptions concise, link the issue explicitly (for example `Closes #12`) and do not list locally executed tests; CI reports them.
- Source carries no `TODO` comments. Unfinished work becomes a follow-up issue.
- Source code, comments and identifiers never reference issue or pull request numbers. State the behavior or constraint instead.

## Development process (squad)

Issues are implemented by the squad described in [`squad/README.md`](squad/README.md): `/squad <issue> [<issue> ...]` makes the session agent the lead ([`squad/lead.md`](squad/lead.md)), which delegates to four roles (planner, plan reviewer, implementer and reviewer) and opens the pull request. The role files under `squad/roles/` are agent-neutral; `.claude/` and `.opencode/` hold a thin wrapper per role and the `/squad` command for Claude Code and OpenCode.

## Code style (Reihitsu)

`Reihitsu.Analyzer` enforces the code style and `reihitsu-format` (`Reihitsu.Cli`) applies the layout rules. The full rule list is in the [Reihitsu rules documentation](https://github.com/thoenissen/Reihitsu/tree/main/documentation/rules). Rules that commonly surprise:

- Every type and member, including private ones, has an XML documentation comment (`RH8001`–`RH8036`); summaries span three lines (`RH8305`).
- Razor components must not use `@code` or `@functions` blocks (`RH2109`); put the logic in a code-behind file (`Component.razor.cs`).
- Classes and structs must not use parameterized primary constructors (`RH2102`, `RH2103`).
- Members are grouped in regions (`RH7305`, `RH7309`).
- One top-level type per file (`RH7002`), the file name matches the type name (`RH4001`), file-scoped namespaces (`RH7003`).
- No nested types (`RH2101`–`RH2108`).
- No expression-bodied methods, constructors or operators (`RH3202`, `RH3203`, `RH3205`); get-only properties use an expression body (`RH3209`).
- No logical not operator; compare with `false` instead (`RH3001`).
- No `using` declarations; use `using` statements (`RH7004`).
- `string.Empty` instead of `""` (`RH3003`).
- C# files must not end with a newline (`RH5603`).

## Architecture conventions

- **Projects**: `Tsundoku.Server` (host, APIs, background services), `Tsundoku.Client` (Blazor WebAssembly PWA), `Tsundoku.Shared` (DTOs, commands, enums, validation, localization resources), `Tsundoku.Data` (EF Core entities, `DbContext`, migrations).
- **Feature folders**: organize server and client code by feature (`Features/Series`, `Features/Orders`, `Features/Scan`, ...), not by technical layer.
- **Client data access**: pages read only from the client store and write only through intent-based commands dispatched via the client data layer. Pages never call entity APIs directly. This keeps the app offline-capable.
- **Entities**: synchronized entities derive from the common base entity (UUID v7 `Id`, `Version`, `ChangeSequence`, audit fields, soft delete) as described in the concept.
- **Configuration**: the only required environment variable is `ConnectionStrings__Database`. Every other setting is stored in the database and edited in the app. Do not introduce new required environment variables.
- **Localization**: never hard-code UI text. Every resource key exists in both `en` (default) and `de`.

## Security

- Never commit secrets, credentials, tokens or keys.
- Secrets stored in the database are encrypted with ASP.NET Core Data Protection and never logged or returned to the client.
- The repository is public: do not add environment-specific information (host names, domains, IP addresses, personal infrastructure details). Use `example.com` placeholders in documentation.
