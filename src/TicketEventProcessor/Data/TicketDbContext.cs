using Microsoft.EntityFrameworkCore;

namespace TicketEventProcessor.Data;

public enum TicketStatus
{
    Open,
    InProgress,
    Resolved
}

public enum TicketEventType
{
    Created,
    StatusChanged
}

public class Ticket
{
    public required string TicketId { get; set; }
    public required string CustomerId { get; set; }
    public required string Subject { get; set; }
    public TicketStatus Status { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// A processed event. <see cref="EventId"/> is the primary key, so the database itself
/// rejects a second row with the same event ID (idempotency enforced at the DB level).
/// </summary>
public class TicketEvent
{
    public required string EventId { get; set; }
    public required string TicketId { get; set; }
    public TicketEventType Type { get; set; }
    public TicketStatus Status { get; set; }
    public string? CustomerId { get; set; }
    public string? Subject { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
}

public class TicketDbContext(DbContextOptions<TicketDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketEvent> TicketEvents => Set<TicketEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>(ticket =>
        {
            ticket.HasKey(t => t.TicketId);
            ticket.Property(t => t.Status).HasConversion<string>();
        });

        modelBuilder.Entity<TicketEvent>(evt =>
        {
            evt.HasKey(e => e.EventId);
            evt.Property(e => e.Type).HasConversion<string>();
            evt.Property(e => e.Status).HasConversion<string>();
            evt.HasIndex(e => e.TicketId);
        });
    }
}
