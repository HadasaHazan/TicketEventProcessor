# Ticket Event Processor

A small ASP.NET Core (.NET 10, Minimal API) service. It receives ticket events from a CRM, validates them, stores them in SQLite, and updates the ticket's status. Each `eventId` is processed at most once, and the database enforces this.

## Run the API

Requires the .NET 10 SDK.

```bash
dotnet run --project src/TicketEventProcessor
```

The API listens on `http://localhost:5135`. The SQLite database (`tickets.db`) is created on first start in the working directory. Change its location with `ConnectionStrings:Tickets` in [appsettings.json](src/TicketEventProcessor/appsettings.json). Sample requests are in [TicketEventProcessor.http](src/TicketEventProcessor/TicketEventProcessor.http).

To try the API in the browser, open **http://localhost:5135/swagger** (or just `http://localhost:5135/`, which redirects there). Swagger UI is only available in the Development environment, and its assets load from a CDN. The raw OpenAPI document is at `/openapi/v1.json`.

## Run the tests

```bash
dotnet test
```

The integration tests host the real API through `WebApplicationFactory`. Each test uses its own temporary SQLite file, so the real database constraints apply.

## Endpoints

### `POST /api/ticket-events`

```json
{
  "eventId": "evt-1001",
  "ticketId": "T-501",
  "customerId": "C-100",
  "type": "Created",
  "status": "Open",
  "subject": "Customer cannot log in"
}
```

| Result | Status |
|---|---|
| Event processed | `200 OK` with the updated ticket |
| Validation error | `400 Bad Request` (problem details, with errors per field) |
| `eventId` already processed | `409 Conflict`, nothing changed |
| `Created` for a ticket that already exists | `409 Conflict` |
| `StatusChanged` for an unknown ticket | `404 Not Found` |

### `GET /api/tickets/{ticketId}`

Returns `ticketId`, `customerId`, `subject`, `status`, `updatedAt`, or `404`.

## Business rules

- `type`: `Created` or `StatusChanged`. `status`: `Open`, `InProgress` or `Resolved`. Values must match exactly (case-sensitive).
- `eventId`, `ticketId`, `type` and `status` are always required.
- **Created** creates the ticket. `customerId` and `subject` are required, and `status` must be `Open`.
- **StatusChanged** changes an existing ticket's status to `InProgress` or `Resolved`. `customerId` and `subject` are optional and ignored.
- `updatedAt` is the server's UTC time when the event was processed. The payload has no event timestamp, so events are applied in the order they arrive.

## Idempotency design

- Every processed event is stored in `TicketEvents`, with `EventId` as the **primary key**. The database therefore rejects a second row for the same event.
- The ticket change and the event row are saved in **one transaction**, so either both are committed or neither is.
- Before writing, the service checks whether the `eventId` already exists. This catches sequential retries quickly. Concurrent duplicates can pass that check at the same moment. In that case the primary-key violation is caught, the transaction is rolled back, and the request returns `409`.
- A rejected event (validation error, `404`, ticket already exists) is **not** stored, so the same `eventId` can be retried later. For example, a status change that arrives before its `Created` event can be resent.

## Assumptions

- A `Created` event arrives before any status update for that ticket. If it doesn't, the update gets `404` and can be retried.
- Any change between `InProgress` and `Resolved` is allowed. There is no state machine beyond the rules above.
- The schema is created at startup with `EnsureCreated()`. Migrations are out of scope for this assignment.
- No queue or worker, as the assignment specifies for this part.

## Project layout

```text
src/TicketEventProcessor/        API: Program.cs (endpoints), Data/ (EF Core), Tickets/ (DTOs, validation, service)
tests/TicketEventProcessor.Tests/ xUnit integration tests (idempotency, concurrency, validation)
ANSWERS.md                        Part A answers
USAGE_AI.md                       How AI tools were used, including the prompts
```

## AI usage

This project was built with the help of an AI coding assistant. [USAGE_AI.md](USAGE_AI.md) describes how it was used and includes the prompts.
