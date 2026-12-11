# Store Order Intake API

.NET 10 service that makes a final accept/reject decision for OMS order messages, persists the decision and accepted load, publishes decision events, and exposes store capacity.

## Run

From `C:\Mahesh Data\HTC\order-intake`:

```powershell
dotnet restore .\HTC.RestAPIs.sln
dotnet test .\HTC.RestAPIs.sln
```

**Visual Studio:** run the **IIS Express** profile. Its configured HTTPS port is `44331`; open `https://localhost:44331/swagger/index.html`. This is the URL observed when running the project in Visual Studio.

**Command line:** use the HTTPS Kestrel launch profile:

```powershell
dotnet run --launch-profile https --project .\HTC.OrderIntakeAPI
```

That profile uses `https://localhost:7100`; Swagger is at `https://localhost:7100/swagger/index.html`. The separate `http` profile uses `http://localhost:5046/swagger/index.html`. These ports are defined in `HTC.OrderIntakeAPI\Properties\launchSettings.json`; use the port for the profile you launched. If the local HTTPS development certificate is untrusted, run `dotnet dev-certs https --trust`.

The fixture consumer processes `HTC.OrderIntakeAPI\data\order-messages.json` once at startup, in arrival order. The SQLite database persists across runs, so rerunning the fixture is safe: processed message IDs are idempotent and prior decisions are not counted again.

Capacity read endpoint:

```text
GET /stores/{storeId}/capacity/{date}
GET https://localhost:44331/stores/101/capacity/2026-11-23
```

The sample URL uses the Visual Studio/IIS Express profile; with the CLI `https` profile, replace the host with `https://localhost:7100`. The response contains the resolved capacity/source, committed and remaining load, and assigned carriers' cutoff and staging deadlines in local time and UTC.

SQLite is the default local store. To select Azure SQL, configure `Persistence:Provider=AzureSql` and provide `ConnectionStrings:AzureSql` through a secure environment/secret store (for example `Persistence__Provider` and `ConnectionStrings__AzureSql`). `Persistence:SqlitePath` selects the local database file. The capacity schedule and OMS fixture are JSON-backed for this assessment. The demo creates its schema with EF Core `EnsureCreated`; production deployment should use reviewed migrations.

The file event channel is `HTC.OrderIntakeAPI\logs\decision-events.jsonl`; unhandled API errors are written to `HTC.OrderIntakeAPI\logs\errors.jsonl`. The publisher, configuration/persistence services, and error-log writer are interfaces so the file/JSON/SQLite adapters can be replaced. `Intake:Enabled=false` disables fixture ingestion.

## Fixture outcomes

| Message | Order | Outcome |
|---|---|---|
| `m-001` | `O-1001` | Accepted |
| `m-001` (redelivery) | `O-1001` | Duplicate; no second capacity reservation or event |
| `m-003` | `O-1003` | Accepted at version 2; unseen update establishes current state |
| `m-004` | `O-1003` | Stale version 1; ignored, no event |
| `m-005` | `O-1004` | Accepted |
| `m-006` | `O-1005` | Rejected: `NO_ORDER_CAPACITY` |
| `m-007` | `O-1006` | Rejected: `PAST_CUTOFF` |
| `m-008` | `O-2001` | Rejected: `STORE_SHUT_OFF`, `NO_ORDER_CAPACITY`, `NO_ITEM_CAPACITY` |
| `m-009` | `O-2002` | Accepted |
| `m-010` | `O-1007` | Rejected: `CARRIER_UNAVAILABLE` |
| `m-011` | `O-0901` | Rejected: `PAST_CUTOFF` |
| `m-012` | `O-0902` | Accepted |
| `m-013` | `O-2003` | Rejected: `NO_ITEM_CAPACITY` |
| `m-014` | `O-1008` | Accepted |
| `m-015` | `O-9999` | Processing error: unknown store and non-positive quantity; no decision event |
| `m-016` | `O-1009` | Rejected: `NO_ORDER_CAPACITY`, `NO_ITEM_CAPACITY` |

The duplicate, stale message, and invalid input do not publish decision events; the remaining 13 messages produce `OrderAccepted`/`OrderRejected` events.

## Design notes and assumptions

- **Capacity:** resolve the latest base schedule effective on the ship date, replace it with an exact-date override, then apply shut-off precedence. Capacity is shared by store/date across carriers. Reject the whole order when any dimension fails and return every applicable rejection code.
- **Cutoff:** compare message `sentAt` with the local-store cutoff converted to UTC; only a time strictly after the cutoff is late. Deadlines are returned with the store's local offset and UTC.
- **Delivery and updates:** persist message IDs and order versions; duplicate IDs do nothing. Highest order version wins, including an update received before create. A newer update replaces the prior order's accepted load and is evaluated again; stale versions emit no decision. Malformed/unknown-store messages are persisted as processing errors instead of using an unprovided rejection code.
- **Concurrency and publishing:** striped locks serialize messages sharing an order ID or store/date capacity key while unrelated capacity keys can be processed concurrently; each decision is evaluated in a serializable database transaction. SQLite writes use a database-wide gate because SQLite permits only one writer; SQL Server can process independent capacity keys in parallel. SQL unique keys protect message/order identity. Decisions and an outbox record commit together, then a dispatcher writes JSONL events. File output is at-least-once if a process crashes after append but before marking the outbox row published; event IDs let consumers deduplicate.
- **Open product questions:** Should partial acceptance ever be allowed? Should an update for an unseen order establish state or wait for create? Should validation failures/unknown stores be represented by new rejection codes or a dead-letter channel? What is the intended policy for updates that move an order between stores or ship dates?

## Azure target architecture

| Concern | Choice and fit | Rejected alternative |
|---|---|---|
| Input messaging | Azure Service Bus queue with duplicate detection and sessions keyed by store/date to preserve capacity ordering while processing independent groups concurrently. | Event Hubs is a better fit for high-volume event streams than per-order transactional decisions. |
| Data store | Azure SQL stores order state, processed-message IDs, committed load, and the outbox in transactions, matching the consistency requirement. | Cosmos DB was not chosen because cross-order capacity reservation and relational uniqueness are more complex. |
| Compute | Separate Azure Container Apps deployments for the ASP.NET read API and queue-consuming worker allow independent scaling while retaining the current hosted-worker model. | A single Azure Function app would couple HTTP and intake scaling/deployment concerns. |
| Decision publishing | Publish committed outbox records to an Azure Service Bus topic so OMS and other subscribers can consume decisions without coupling to the worker. | Direct publish inside the decision transaction risks a database/broker dual-write inconsistency. |

## Tests

`dotnet test .\HTC.RestAPIs.sln` covers schedule resolution, shut-off/override precedence, all-reason rejection, local-time cutoff equality, duplicate delivery, out-of-order versions, update load replacement, invalid inputs, concurrent capacity reservations, and every supplied fixture outcome.

## AI artifacts

See `AI-ARTIFACTS.md` for the key prompts, AI contribution, corrections, and verification notes. Repository conventions are in `AGENTS.md`.
