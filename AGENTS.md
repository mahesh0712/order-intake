# Repository guidance

- Target .NET 10 and keep the API and test project in `HTC.RestAPIs.sln`.
- Keep business decisions in `Services\CapacityDecisionService`; persistence and intake coordination belong behind service interfaces.
- Use MediatR requests/handlers for application operations and preserve the `Models\Core`, `Models\MiddleLayer`, `Services`, `Mappers`, and `Operations` structure.
- Do not change the supplied fixture semantics silently. Add tests for rule changes, message idempotency/version handling, and capacity concurrency.
- Run `dotnet test .\HTC.RestAPIs.sln` before submitting changes. Local SQLite databases and runtime logs are generated artifacts and should not be committed.
- Configure secrets through environment variables or a secret store; never commit connection strings containing credentials.
