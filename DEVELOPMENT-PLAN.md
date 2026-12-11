# Store Order Intake API — Development Plan

## Scope and project layout

- Working folder: `C:\Mahesh Data\HTC\order-intake`.
- Derive the placeholder project name as `OrderIntake`:
  - Solution: `HTC.RestAPIs.sln`
  - API: `HTC.OrderIntakeAPI`
  - Tests: `HTC.OrderIntakeAPI.Tests`
- Build the .NET 10 / C# store order-intake service described in `..\Assessment-Instructions.md`.
- Implement the required intake consumer and capacity read endpoint. Treat the optional Blazor UI as out of scope unless time remains.
- Keep the requested API structure (`Controllers`, `Models\Core`, `Models\MiddleLayer`, `Services`, `Mappers`, `Operations`, `Operations\Base`, `Operations\Base\Factories`); use interface-based services, DI, and MediatR requests/handlers.

## Phases

1. **Scaffold and preserve inputs**
   - Initialize a Git repository in `order-intake`, create the solution and the API/test projects, and add both projects to the solution.
   - Copy the supplied JSON fixtures into an application `data` directory without changing the originals in the parent folder.
   - Add repository instructions and ignore rules; keep configuration and secrets out of source control.

2. **Model the domain and data boundaries**
   - Define typed models for capacity schedules, overrides, shut-offs, carriers, OMS messages, order state, decisions, and decision events.
   - Add interfaces for capacity/configuration lookup, order/decision persistence, and publishing decisions; wire implementations through DI.
   - Default to the supplied JSON configuration and a durable local SQLite store for order state and committed load. Select the persistence provider through configuration so an Azure SQL implementation can be enabled without changing business logic.
   - Validate and report malformed configuration/messages explicitly; do not silently treat invalid input as an order decision.

3. **Implement capacity and decision operations**
   - Resolve capacity using the latest effective base schedule, then date override, with shut-off taking precedence.
   - Enforce store/date order and item limits across carriers; calculate every applicable rejection reason, cutoff, and staging deadline using store-local time and expose local and UTC times.
   - Use `sentAt` for cutoff evaluation; treat only times strictly after cutoff as late, matching the stated rule.
   - Make message processing idempotent by `messageId`, version-aware by `orderId`, and safe for concurrent work: reserve capacity atomically per store/date and prevent duplicate or stale messages from changing load or publishing duplicate decisions.
   - Proposed ambiguity defaults to validate against the fixture and document in README: no partial acceptance; newest order version is authoritative (including an update arriving before create); an update replaces the order’s previous accepted load rather than counting as a second order. For invalid messages, record an explicit processing error/dead-letter outcome rather than inventing a rejection reason code.

4. **Add the consumer, event output, and read API**
   - Implement a hosted consumer that reads the fixture in arrival order for the demonstration, while keeping processing safe under concurrent delivery.
   - Persist each final order decision and committed load before publishing an `OrderAccepted` or `OrderRejected` event to a replaceable output-channel abstraction.
   - Add `GET /stores/{storeId}/capacity/{date}` with resolved capacity/source, committed and remaining load, and each eligible carrier’s local/UTC cutoff and staging deadline.
   - Enable Swagger only in local/development environments and add centralized exception handling with a local file log implementation behind an abstraction that can later be replaced by Application Insights.

5. **Test and verify**
   - Add focused tests for schedule/effective-date resolution, override versus shut-off precedence, both capacity limits, shared carrier capacity, carrier assignment/blackouts, local-time cutoff boundaries, duplicate delivery, out-of-order versions, and concurrent reservations.
   - Build and test the solution; run the service against the supplied messages and verify the capacity endpoint and output events.
   - Record the outcome of every input message in `README.md`, including duplicates, stale versions, and invalid input handling; document persistence choice, assumptions/open questions, trade-offs, and Azure target choices with one rationale and rejected alternative per major component.

6. **Complete submission artifacts**
   - Include run/test instructions and design notes (maximum two pages) in `README.md`.
   - Keep `DEVELOPMENT-PLAN.md`, repository instruction/context files, key prompts, and an AI-use/verification note in the repository. Update the AI note after implementation with concrete examples of assistance, any incorrect suggestions/output, and the checks used to verify the final behavior.
   - Use meaningful commits; do not include credentials or local-only data.

## Deliverable checklist

## Confirmed decisions and implementation notes

- Project name is `OrderIntake`; optional Blazor is excluded.
- SQLite is the local default, with `Persistence:Provider=AzureSql` selecting the EF Core SQL Server provider and `ConnectionStrings:AzureSql` supplied through configuration.
- Highest order version is authoritative, including an unseen update arriving before create. A newer update replaces the accepted load; stale versions are recorded and emit no event.
- No partial acceptance. Invalid messages and unknown stores are persisted as processing errors without inventing a rejection code.
- The fixture is consumed in arrival order. Duplicates are idempotent by message ID; keyed locks and serializable transactions protect capacity reservations. Local SQLite writes are gated because it supports one writer.
- Original input files remain unchanged; working copies are under `HTC.OrderIntakeAPI\data`.

## Deliverable status

- [x] `HTC.RestAPIs.sln` contains both named projects.
- [x] Intake consumer persists decisions; duplicate, version, and concurrent delivery are handled.
- [x] Capacity endpoint, local Swagger, DI/MediatR structure, and replaceable logging/data/event boundaries are present.
- [x] Tests cover high-risk business and delivery rules, including every fixture message.
- [x] README contains run/test instructions, all message outcomes, assumptions/open questions, trade-offs, and Azure target architecture.
- [x] AI artifacts and repository guidance are included; meaningful commits are recorded.
