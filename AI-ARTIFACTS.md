# AI Artifacts

## Interaction history and key prompts

1. **Initial requirements:** The user supplied the Store Order Intake assessment and requested a development plan for `C:\Mahesh Data\HTC\order-intake`, with `HTC.<ProjectName>API`, a matching test project, `HTC.RestAPIs.sln`, the specified folder structure, DI/MediatR, local Swagger, replaceable local-file logging, and an Azure SQL switch. They explicitly requested that AI instructions/context, key prompts, and an AI-use note be kept with the deliverables.
2. **Initial planning request:** The user said, “I got the requirement for service api, let's make a plan to do development.” The assistant inspected the assessment and fixtures, found them in the parent directory and the target project folder empty, and created `DEVELOPMENT-PLAN.md` plus this artifact file.
3. **Plan-mode request:** The user then asked, “I want to create an implementation plan … please give me plan.” The assistant saved the structured plan in the session `plan.md` and asked for clarification on five choices:
   - Project name: user chose `OrderIntake`.
   - Scope: required consumer, read API, and tests only; exclude optional Blazor.
   - Persistence: SQLite locally, with configuration selecting Azure SQL.
   - Out-of-order update: newest order version is authoritative, even when update arrives before create.
   - Invalid/unknown-store input: record a processing error rather than invent a rejection code.
4. **Approval and start:** The plan was presented and approved in plan mode; implementation did not begin at that point. The user later explicitly said, “let execute the plan now,” which initiated implementation.
5. **Follow-up artifact correction:** The user noted, “how we interacted that details you have not added. please update into AI artifacts.” This interaction history was added in response.
6. **Run-URL correction:** The user reported that their run opens `https://localhost:44331/swagger/index.html` and asked for the README steps to be checked. The README had only documented the HTTP port `5046`; it now distinguishes the Visual Studio/IIS Express URL from the terminal Kestrel `https` (`7100`) and `http` (`5046`) profiles.

## AI contribution

- Inspected `Assessment-Instructions.md`, `capacity-config.json`, and `order-messages.json`; identified the actual fixture location and the required deliverables.
- Drafted the initial project plan and clarified the unresolved project/persistence/message policies before implementation.
- Implemented the .NET solution and projects, capacity rules, SQLite/SQL Server persistence selection, intake processing, idempotency/version handling, concurrency coordination, event outbox, capacity endpoint, tests, README, and repository guidance.
- Summarized each fixture's result in the README and verified those outcomes with a deterministic test.

## Incorrect output, corrections, and verification

- NuGet initially selected EF Core 11 for the .NET 10 target. Restore caught the incompatibility; EF providers were pinned to 10.0.1.
- Swashbuckle 11 conflicted with the template's `Microsoft.AspNetCore.OpenApi` dependency. The unused OpenAPI package was removed.
- Explicitly including JSON files as content duplicated the Web SDK's default content items. The project item was changed to `Update`.
- The first live worker run failed because SQLite cannot order a query by `DateTimeOffset`. Pending events are now filtered in SQL and sorted after materializing.
- An early test expected `CARRIER_UNAVAILABLE` without configuring a carrier blackout/unassignment. The test data was corrected.
- A single global processing gate was refined to striped locks by order/capacity key, allowing independent store/date work to proceed concurrently; SQLite retains a database-wide write gate because it only permits one writer.
- The first PowerShell Swagger probe used `Invoke-WebRequest`, which attempted an interactive prompt in the non-interactive session. `curl.exe` was used for the HTTP status check instead.
- The original README gave only `http://localhost:5046/swagger`, which did not match the user's Visual Studio/IIS Express launch. The README now uses their observed HTTPS URL and explains which URL belongs to each launch profile.
- Dependency audit found vulnerable transitive versions of `SQLitePCLRaw.lib.e_sqlite3` and `System.Security.Cryptography.Pkcs`; versions were updated to 2.1.14 and 10.0.15. The final vulnerability query reported no vulnerable packages.
- **Verification performed:** `dotnet format .\HTC.RestAPIs.sln --no-restore --verify-no-changes --verbosity quiet`; `dotnet test .\HTC.RestAPIs.sln --no-restore` (11 passed); `dotnet list .\HTC.RestAPIs.sln package --vulnerable --include-transitive` (no vulnerable packages); live Development smoke test (Swagger HTTP 200, correct capacity/local/UTC values, 13 decision events, and no error log). The implementation/test commit was `f5936ca`; the initial documentation/artifact commit was `29e05ec`.

## Remaining verification boundary

The Azure SQL provider is configurable but was not connected to a live Azure database because no connection details were supplied. Application Insights is not wired yet; the error-log interface is the replacement point. Partial acceptance remains disabled and is documented as an open product-owner question.

## Token usage

Recorded from this session's local usage telemetry (`assistant_usage_events`), scoped by conversation turn:

- **Implementation turn** — the turn beginning with “let execute the plan now”: 77 model API calls, 8,497,216 input tokens and 85,035 output tokens, for **8,582,251 total input-plus-output tokens**.
- The implementation turn's input includes 8,359,524 cached-read tokens and 137,461 cache-write tokens; token details report 231 uncached input tokens. Cache counts are components of input, not additional tokens to add again. The 48,603 reasoning tokens are included in output.
- **Separate post-implementation artifact follow-up** — 8 API calls, 1,455,186 input and 6,397 output tokens (1,461,583 total); not included in the implementation-turn total.
- Planning turns and this token-reporting request are excluded. These figures are session-wide model processing counts, including repeated context, not a count of only the user's typed prompt or a billing estimate.
