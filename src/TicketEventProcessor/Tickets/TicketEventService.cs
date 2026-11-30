using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TicketEventProcessor.Data;

namespace TicketEventProcessor.Tickets;

public enum ProcessResult
{
    Processed,
    DuplicateEvent,
    TicketNotFound,
    TicketAlreadyExists
}

public class TicketEventService(TicketDbContext db, TimeProvider clock)
{
    private const int SqliteConstraintErrorCode = 19;

    /// <summary>
    /// Applies the event to its ticket and records the event ID in one transaction.
    /// The <see cref="TicketEvent.EventId"/> primary key guarantees an event changes data at most once,
    /// including when duplicate requests arrive concurrently.
    /// </summary>
    public async Task<(ProcessResult Result, Ticket? Ticket)> ProcessAsync(ValidTicketEvent evt, CancellationToken ct)
    {
        // Fast path for sequential retries. The primary key below is the real guarantee.
        if (await db.TicketEvents.AnyAsync(e => e.EventId == evt.EventId, ct))
            return (ProcessResult.DuplicateEvent, null);

        var now = clock.GetUtcNow();
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.TicketId == evt.TicketId, ct);

        if (evt.Type == TicketEventType.Created)
        {
            if (ticket is not null)
                return (ProcessResult.TicketAlreadyExists, null);

            ticket = new Ticket
            {
                TicketId = evt.TicketId,
                CustomerId = evt.CustomerId!,
                Subject = evt.Subject!,
                Status = TicketStatus.Open,
                UpdatedAt = now
            };
            db.Tickets.Add(ticket);
        }
        else
        {
            if (ticket is null)
                return (ProcessResult.TicketNotFound, null);

            ticket.Status = evt.Status;
            ticket.UpdatedAt = now;
        }

        db.TicketEvents.Add(new TicketEvent
        {
            EventId = evt.EventId,
            TicketId = evt.TicketId,
            Type = evt.Type,
            Status = evt.Status,
            CustomerId = evt.CustomerId,
            Subject = evt.Subject,
            ProcessedAt = now
        });

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (ProcessResult.Processed, ticket);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintErrorCode } sqlite)
        {
            // A concurrent request committed first. Roll back so neither the ticket change nor the event is kept.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();

            if (sqlite.Message.Contains("TicketEvents.EventId", StringComparison.Ordinal))
                return (ProcessResult.DuplicateEvent, null);
            if (sqlite.Message.Contains("Tickets.TicketId", StringComparison.Ordinal))
                return (ProcessResult.TicketAlreadyExists, null);

            throw;
        }
    }
}
