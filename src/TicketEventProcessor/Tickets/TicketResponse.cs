using TicketEventProcessor.Data;

namespace TicketEventProcessor.Tickets;

public record TicketResponse(
    string TicketId,
    string CustomerId,
    string Subject,
    string Status,
    DateTimeOffset UpdatedAt)
{
    public static TicketResponse From(Ticket ticket) =>
        new(ticket.TicketId, ticket.CustomerId, ticket.Subject, ticket.Status.ToString(), ticket.UpdatedAt);
}
