Role: plan-reviewer
Commit: c0139d4
Verdict: revise

One blocking finding: the plan's statement about how enums travel in JSON is wrong. The approach itself holds.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Notes, "Enum values travel as numbers, as in the existing API responses" | Wrong premise. Every enum in an existing API response travels as a string. Without a decision, one contract would mix both: `Type` and `PublicationStatus` as names, `Language`, `Status` and the new result enums as numbers | `SeriesType`, `PublicationStatus`, `AniListMediaFormat` and `SetupError` carry `[JsonConverter(typeof(JsonStringEnumConverter<T>))]`; `EditionLanguage` and `VolumeStatus` carry none. Serializing all four collection enums with the web defaults gives `{"t":"LightNovel","p":"Finished","l":1,"v":3}`. `AniListEndpointsTests` asserts `"LightNovel"` | Follow the existing pattern for `EditionLanguage`, `VolumeStatus`, `SyncCommandStatus` and `SyncCommandError`, and assert the names in `SyncCommandSerializationTests`. A round trip alone passes either way |
| 2 | note | Server, `POST /api/sync/commands` | The promised 400 does not cover every malformed body. A command without `$type`, or with `$type` not in first place, gives 500. `{"commands":null}` reaches the endpoint like a `null` entry does | Probe with a minimal API on SDK 11.0.101, in Development and Production: missing or late `$type` throws `NotSupportedException` (500); unknown `$type` and a missing `[JsonRequired]` property give 400; a `null` list and a `null` entry bind successfully | State the result for these cases and list them in `MalformedRequestIsRejected` |
| 3 | note | Shared, `SyncCommandValidator` | Two inputs pass the listed rules but cannot be stored as sent. A `ListPrice` with more than two decimals is rounded silently. A text with a NUL character makes PostgreSQL fail, which is the endlessly repeated 500 that `Rejected` is meant to prevent | PostgreSQL 16: `9.999::numeric(10,2)` gives `10.00`; a NUL byte gives `invalid byte sequence for encoding "UTF8": 0x00` | Reject both as `Invalid` and add them to `SyncCommandValidatorTests` |
| 4 | note | Client, Dispatch step 5 | After a failed send the client removes the commands and does not pull. If the server had already committed all or some of them (lost response, timeout, failure in mid-request), the store shows them as undone until the next dispatch, because M1 has no other pull after the first load | Step 4 pulls only after a result; "First load" leaves all other triggers to #40; the executor keeps finished commands when a request fails | Attempt a pull after a failed send too, with a dispatcher test for "stored, but the response was lost" |
| 5 | note | Tests, `ComponentsDoNotInjectServerAccess` | `@inject` in a `.razor` file can generate a non-public property, which a search for public properties misses. The test also cannot see a page that uses a new HTTP service of its own | `_Imports.razor` already uses `@inject`; the plan does not say which properties are searched | Include non-public properties. The rest stays with review and the new section in `docs/architecture.md` |
| 6 | note | Tests, client | The rule that `ReceivedAt` does not move when the view is rebuilt has no test | Projection, third bullet, compared with `CommandProjectionTests` and `CommandDispatcherTests`. `Microsoft.Extensions.TimeProvider.Testing` is referenced only by `Tsundoku.Server.Tests`, but its version is already managed centrally | Add the test; reference the package in `Tsundoku.Client.Tests` if a fake clock is used |
| 7 | note | Server, "Name clash" | The clash is narrower than stated. It affects `Tsundoku.Server.Features.*`, not every `Tsundoku.Server.*` namespace | C# looks up simple names in the enclosing namespaces; `Series` would be a member of `Tsundoku.Server.Features` only | Use the alias only there |

## Previous findings

_N/A._

## Maintainer questions

_None._

## Checked

- **Coverage:** all six criteria of #18 are mapped. Idempotency and the second client's pull have named integration tests that fail without the change. The single and bulk status commands and all create, update and delete commands of the scope are planned.
- **Premise:** read the entities, configurations, interceptor, trigger, `Program.cs` of both projects, `MainLayout`, HTTP handlers and test infrastructure. The named types and files exist, `ListPrice` is `numeric(10,2)`, no retrying execution strategy blocks manual transactions, and the client is reachable from the server tests through the server project. Finding 1 is the exception, finding 7 an overstatement.
- **Dependencies:** #10 and #15 are closed; #18 has no comments.
- **Concurrency (by reading, not run):** the lock before the first read serializes duplicate check, version comparison and uniqueness checks. The `RepeatableRead` feed closes the described gap, and `FeedReadsOneSnapshot` fails without it as long as series are queried first, as planned.
- **Concept:** compared with sections 6.1, 6.2, 7.1 and 9. The deviations are listed as concept changes, and the rule for deleted entities matches the maintainer's answer in `00-lead.md`.
- **Conventions:** feature folders, no `ExecuteUpdate` or `ExecuteDelete`, explicit tombstones for children, a migration without a trigger for the unsynchronized `CommandLog`, no new setting, no new UI text.
- **Tests:** compared every rule of the approach with the test list; findings 1, 2, 5 and 6 are the gaps. Docker is not available here (`docker info` fails), so no integration test was run.
- **Simplicity:** one status command for single and bulk is the smaller design. The client projection repeats server rules, which an optimistic store needs. Nothing to remove.
- **Open questions:** the fourth result `Rejected` is a contract detail the lead decided. No maintainer decision is taken silently.
- **Later issues:** read the scope of #17, #19 to #24 and #38 to #40; nothing in the plan blocks them.
- **Prompt:** it carried no intended solution, suspected cause or hoped-for verdict.

## Follow-up candidates

_None_ beyond the two in `02-planner.md`.
