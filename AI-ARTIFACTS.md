# AI Artifacts

## Key prompts

- **Planning:** The user asked for a plan to build the Store Order Intake API in `C:\Mahesh Data\HTC\order-intake`, based on `Assessment-Instructions.md` and the supplied capacity/order JSON files, with the requested solution/project names, layered folders, DI, MediatR, local Swagger, replaceable file logging, Azure SQL switch, and AI deliverables.
- **Implementation:** The user confirmed the plan and asked, “let execute the plan now”. Confirmed choices: `OrderIntake`; required consumer/read API/tests only; SQLite locally with configuration-selected Azure SQL support; highest version wins even if an update arrives before create; invalid/unknown-store input is a processing error without an invented rejection code.

## AI contribution and verification

- **Helped with:** inspecting the assessment and fixtures; scaffolding the .NET solution; implementing capacity resolution, transactional intake, persistence, the read API, event outbox, tests, README, and repository guidance.
- **Incorrect output and corrections:** NuGet initially selected EF Core 11 for the .NET 10 target; restore caught the mismatch, and the providers were pinned to 10.0.1. Swashbuckle 11 conflicted with the template's `Microsoft.AspNetCore.OpenApi` package; the unused package was removed. The first live worker run exposed SQLite's inability to order a query by `DateTimeOffset`; event ordering was moved to in-memory after filtering pending rows. An early rejection test expected carrier-unavailable without configuring a blackout/unassigned carrier; its fixture was corrected.
- **How verified:** `dotnet restore` and `dotnet test .\HTC.RestAPIs.sln` pass (11 tests), including deterministic outcomes for every supplied fixture message. `dotnet list package --vulnerable --include-transitive` reports no vulnerable packages. A live Development run processed the fixture; Swagger returned HTTP 200; the capacity endpoint reported store 101 on 2026-11-23 at 3 committed orders/10 items and correct local/UTC carrier times; store 245's shut-off resolved to zero; 13 decision events were written.
