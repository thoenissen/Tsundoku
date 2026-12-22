Role: plan-reviewer
Commit: d66f95e
Verdict: approve

All seven previous findings are closed and no blocking finding remains. Three notes are new; none needs another plan revision.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 8 | note | Tests, `ComponentsDoNotInjectServerAccess` | The test does not cover `SyncService`. A page could inject it and call `SendAsync`, which sends commands without the dispatcher, so they never appear in the store | The forbidden types are `HttpClient`, `IHttpClientFactory` and `SyncClient`. `SyncService` has a send method and is registered for injection, because `MainLayout` needs `PullAsync` | Add `SyncService` to the forbidden types, with `MainLayout` as the only exception |
| 9 | note | Server, result table and logging | It is unclear whether a create below a deleted parent is logged. The table row for updates says "logged as a conflict", the row for creates does not, and the bullet below speaks of "changes refused because the entity is deleted" | Result table, rows "Update or status change of a deleted entity" and "Create below an unknown or deleted parent". In both cases a user loses input because another user deleted something | Log every `Rejected` / `Deleted` result and assert it in the test for the deleted parent |
| 10 | note | Concept and documentation | The plan names section 7.1 as a source of the `ReceivedAt` rule, but 7.1 only says that receiving sets it. Clearing it when a volume leaves `Received`, and keeping it when the status stays `Received`, are not in the concept | `docs/concept.md` 7.1. The documentation of `Volume.ReceivedAt` ("`null` if it is not received") supports the clearing, so the rule itself is sound | Add one sentence to 7.1 with the other concept changes |

## Previous findings

- #1: closed. All six enums of the contract travel as names, and `EnumsTravelAsNames` asserts the names.
- #2: closed. The endpoint reads the body itself, and `MalformedRequestIsRejected` lists the cases. Confirmed with a probe, see `Checked`.
- #3: closed. Both inputs are `Invalid` and have validator tests.
- #4: closed. The dispatcher pulls after a failed send, tested by `StoredCommandWithLostResponseStaysVisible`.
- #5: closed. The test searches non-public properties and base types, and the remaining gap is stated.
- #6: closed. `RebuildingViewKeepsReceivedAt` with a fake clock; the package version is managed centrally.
- #7: closed. The alias is limited to namespaces below `Tsundoku.Server.Features`.

## Maintainer questions

_None._

## Checked

- **Coverage:** all six criteria of #18 are mapped to tests or, for language and formatting, to review and CI. Every command in the scope is planned, single and bulk status included.
- **Premise:** read the entities, configurations, `TsundokuDbContext`, interceptor, trigger, `Program.cs` of both projects, `MainLayout`, HTTP handlers, `SetupEndpoints` and the test infrastructure. The types and behavior the plan names exist as described.
- **Request body:** probe with a minimal API on the installed .NET 11 SDK, reading the body as planned. Invalid JSON, an empty or `null` body, a missing or `null` list, a `null` entry, a missing, late or unknown `$type`, a missing `CommandId`, an unknown enum name and an unpaired surrogate all give 400; a wrong content type gives 415. An undefined enum number and a NUL character get through, so the validator rules are needed. The serializer writes `$type` first.
- **`@inject`:** a compiled test component has a private property, so the search for non-public properties is needed.
- **Dependencies:** #10 and #15 are closed. #17 is open, which supports leaving covers out. #18 has no comments.
- **Concurrency (by reading, not run):** the lock is taken before the first read, and each later statement sees what earlier writers committed. The `RepeatableRead` feed closes the gap between its queries, and `FeedReadsOneSnapshot` fails without it.
- **Client flow (by reading):** traced a rejection, a lost response, a failed pull after a successful send, and a second command issued before the first is answered. The planned rules give a consistent view in each case, and each has a test.
- **Concept:** compared with sections 6.1, 6.2, 7.1 and 9. Deviations are listed as concept changes, except finding 10. The rule for deleted entities matches the maintainer's answer in `00-lead.md`.
- **Conventions:** feature folders, no `ExecuteUpdate` or `ExecuteDelete`, explicit tombstones for children, a migration without a trigger for the unsynchronized `CommandLog`, no new setting, no new UI text.
- **Tests (by reading the plan):** I found no named test that would pass without the behavior it covers. Docker is not available here (`docker info` fails), so no integration test was run.
- **Simplicity:** the additions of this revision are small and each answers a finding. Nothing to remove.
- **Open questions:** no maintainer decision is taken silently.
- **Later issues:** read the scope of #17, #19, #20, #24 and #38 to #40; the plan does not block them.
- **Prompt:** it carried no intended solution, suspected cause or hoped-for verdict.

## Follow-up candidates

_None_ beyond the two in `04-planner.md`.
