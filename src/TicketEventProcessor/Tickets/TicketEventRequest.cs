namespace TicketEventProcessor.Tickets;

/// <summary>
/// Incoming CRM event. Fields are plain strings so missing or invalid <c>type</c>/<c>status</c>
/// values reach <see cref="TicketEventValidator"/> and produce a 400 with field errors.
/// </summary>
public record TicketEventRequest(
    string? EventId,
    string? TicketId,
    string? CustomerId,
    string? Type,
    string? Status,
    string? Subject);
