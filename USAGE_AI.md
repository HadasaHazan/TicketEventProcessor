1. פרומפט שהשתמשתי בו
בהתחלה הבאתי לו את המשימה מקובץ ההנחיות מתורגמת לאנגלית ועבדתי על מצב תכנון  וקלאוד שאל שאלות ועניתי עד שהכל היה ברור.
ואז הבאתי לו פרומפט הנחיות למימוש התכנון

````markdown
# Plan: Ticket Event API – Idempotency, SQLite & Integration Tests

The plan is approved. Execute it using a structured, milestone-based workflow with incremental Git commits so I can review and debug each layer.

## 1. Existing project and requirements

The existing project is an ASP.NET Core Web API template targeting .NET 10.0.

Before making changes:
- Inspect the existing project structure and installed packages.
- Read `ANSWERS.md` for assignment context.
- Keep `ANSWERS.md` unchanged.
- Preserve all existing work.
- Do not recreate the Git repository or change its remote.

.NET 10.0 satisfies the assignment requirement of .NET 8 or higher.

## 2. Confirmed business requirements

The API receives ticket events from a CRM system.

The request payload contains:

- `eventId`
- `ticketId`
- `customerId`
- `type`
- `status`
- `subject`

Supported event types:
- `Created`
- `StatusChanged`

Supported statuses:
- `Open`
- `InProgress`
- `Resolved`

Business rules:

### Created
- Creates a new ticket.
- `customerId` and `subject` are required.
- The initial status must be `Open`.
- `UpdatedAt` is set to the current server UTC time.

### StatusChanged
- Updates the status of an existing ticket.
- Allowed statuses: `InProgress` or `Resolved`.
- `customerId` and `subject` are optional and ignored.
- Updates `UpdatedAt` to the current server UTC time.

Assume that a creation event arrives before any status update for that ticket.

Process unique events in arrival order. The payload does not contain an event timestamp, so do not implement timestamp-based ordering.

### Idempotency
- The same `eventId` must never be processed twice.
- A duplicate event returns `409 Conflict`.
- A duplicate event must not modify the ticket or its `UpdatedAt`.
- Duplicate prevention must be enforced at the database level using a primary key or unique constraint.

## 3. Project structure

Use a simple, understandable structure without unnecessary abstractions.

```text
TicketEventProcessor.slnx
ANSWERS.md

src/
  TicketEventProcessor/
    Program.cs
    appsettings.json
    Data/
      TicketDbContext.cs
    Tickets/
      TicketEventRequest.cs
      TicketResponse.cs
      TicketEventValidator.cs
      TicketEventService.cs

tests/
  TicketEventProcessor.Tests/
    ApiFactory.cs
    IdempotencyTests.cs
    ValidationTests.cs

README.md
```

Move the existing Web API project into `src/TicketEventProcessor`.

Create the solution file and update project references accordingly.

The test project must be outside the API project directory to prevent its source files from being included in the API build.

Use Minimal API and remove the default WeatherForecast example.

## 4. Database implementation

Use SQLite with Entity Framework Core.

Implement two entities:

### Ticket
- `TicketId` – primary key, string.
- `CustomerId` – string.
- `Subject` – string.
- `Status` – enum stored as string.
- `UpdatedAt` – UTC timestamp.

### TicketEvent
- `EventId` – primary key, ensuring uniqueness.
- `TicketId` – string.
- `Type` – event type.
- `Status` – event status.
- `CustomerId` – nullable.
- `Subject` – nullable.
- `ProcessedAt` – UTC timestamp.

Database requirements:
- Configure SQLite through `appsettings.json`.
- Add an index on `TicketId` in the events table.
- Store enum values as strings.
- Use UTC consistently.
- Create the schema at application startup using `EnsureCreated()`.
- Migrations are not required for this assignment.
- Do not store secrets or credentials in source control.

## 5. TicketEventService

Implement the business logic in a separate `TicketEventService`.

The service should return a clear result such as:

- `Processed`
- `DuplicateEvent`
- `TicketNotFound`
- `TicketAlreadyExists`

Processing flow:

1. Check whether the `EventId` has already been processed.
2. If it exists, return `DuplicateEvent`.
3. For a `Created` event:
   - Check whether the ticket already exists.
   - If it exists, return `TicketAlreadyExists`.
   - Otherwise create the ticket with status `Open`.
4. For a `StatusChanged` event:
   - Find the existing ticket.
   - If it does not exist, return `TicketNotFound`.
   - Otherwise update its status and `UpdatedAt`.
5. Add the processed event record.
6. Save the ticket change and event record atomically.

Use a database transaction so the ticket update and event insertion either both succeed or neither is committed.

### Concurrency and idempotency

The application-level duplicate check is a fast path only.

The database unique constraint is the final protection against concurrent duplicate requests.

When a database constraint violation occurs:
- Identify which constraint caused the failure.
- If the `EventId` already exists, return `DuplicateEvent`.
-
````

2.שיניתי את הטיפול באירועים כפולים כך שבמקום להחזיר SUCCESS, ה־API מחזיר 409 Conflict כאשר מתקבלת בקשה עם eventId שכבר עובד. זאת כדי למנוע עיבוד חוזר של אותו אירוע ולהחזיר ללקוח תשובה ברורה שהאירוע כבר טופל.
כדי שהתשובה תספק הסבר ברור יותר למשתמש ונכון יותר ולא דיווח של הצלחה במקרה שהבקשה לא טופלה.


3.עברתי על הקוד ובדקתי את המימוש מול דרישות המטלה ומקרי הקצה. בנוסף, השתמשתי בפרומפט ממוקד לביצוע Code Review בעזרת AI, והרצתי בדיקות בעצמי דרך Swagger כדי לוודא שה־API מתנהג כמצופה.

לפני העלאה ל־Production הייתי מוסיפה Authentication והרשאות, Logging מסודר לטיפול בתקלות, מנגנון Retry לכשלים זמניים תוך שמירה על מניעת כפילויות, וניהול מאובטח של הגדרות וסודות. בנוסף, הייתי בודקת את התנהגות המערכת תחת עומס ומגדירה גיבוי למסד הנתונים.