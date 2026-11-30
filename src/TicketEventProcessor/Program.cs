using Microsoft.EntityFrameworkCore;
using TicketEventProcessor.Data;
using TicketEventProcessor.Tickets;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<TicketDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Tickets")));
builder.Services.AddScoped<TicketEventService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<TicketDbContext>().Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapPost("/api/ticket-events", async (TicketEventRequest? request, TicketEventService service, CancellationToken ct) =>
{
    if (request is null)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["Request body is required."] });

    var errors = TicketEventValidator.Validate(request, out var evt);
    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    var (result, ticket) = await service.ProcessAsync(evt!, ct);

    return result switch
    {
        ProcessResult.Processed => Results.Ok(TicketResponse.From(ticket!)),
        ProcessResult.DuplicateEvent => Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Event already processed",
            detail: $"Event '{evt!.EventId}' was already processed; no changes were made."),
        ProcessResult.TicketAlreadyExists => Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Ticket already exists",
            detail: $"Ticket '{evt!.TicketId}' already exists."),
        ProcessResult.TicketNotFound => Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Ticket not found",
            detail: $"Ticket '{evt!.TicketId}' does not exist."),
        _ => throw new InvalidOperationException($"Unhandled result {result}.")
    };
})
.WithName("ProcessTicketEvent");

app.MapGet("/api/tickets/{ticketId}", async (string ticketId, TicketDbContext db, CancellationToken ct) =>
{
    var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.TicketId == ticketId, ct);
    return ticket is null
        ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Ticket not found")
        : Results.Ok(TicketResponse.From(ticket));
})
.WithName("GetTicket");

app.Run();

public partial class Program { }
