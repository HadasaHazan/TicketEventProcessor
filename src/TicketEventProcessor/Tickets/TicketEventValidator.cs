using TicketEventProcessor.Data;

namespace TicketEventProcessor.Tickets;

/// <summary>A request that passed validation, with type and status parsed.</summary>
public record ValidTicketEvent(
    string EventId,
    string TicketId,
    TicketEventType Type,
    TicketStatus Status,
    string? CustomerId,
    string? Subject);

public static class TicketEventValidator
{
    /// <summary>
    /// Returns field errors (empty when valid). When valid, <paramref name="valid"/> holds the parsed event.
    /// Type and status values must match exactly (case-sensitive).
    /// </summary>
    public static Dictionary<string, string[]> Validate(TicketEventRequest request, out ValidTicketEvent? valid)
    {
        valid = null;
        var errors = new Dictionary<string, string[]>();

        Require(request.EventId, "eventId", errors);
        Require(request.TicketId, "ticketId", errors);

        TicketEventType? type = null;
        if (Require(request.Type, "type", errors))
        {
            if (TryParseExact<TicketEventType>(request.Type!, out var parsed))
                type = parsed;
            else
                errors["type"] = [$"type must be one of: {string.Join(", ", Enum.GetNames<TicketEventType>())}."];
        }

        TicketStatus? status = null;
        if (Require(request.Status, "status", errors))
        {
            if (TryParseExact<TicketStatus>(request.Status!, out var parsed))
                status = parsed;
            else
                errors["status"] = [$"status must be one of: {string.Join(", ", Enum.GetNames<TicketStatus>())}."];
        }

        switch (type)
        {
            case TicketEventType.Created:
                Require(request.CustomerId, "customerId", errors);
                Require(request.Subject, "subject", errors);
                if (status is not null && status != TicketStatus.Open)
                    errors["status"] = ["A Created event must have status Open."];
                break;

            case TicketEventType.StatusChanged:
                if (status is not null && status is not (TicketStatus.InProgress or TicketStatus.Resolved))
                    errors["status"] = ["A StatusChanged event must have status InProgress or Resolved."];
                break;
        }

        if (errors.Count == 0)
        {
            valid = new ValidTicketEvent(
                request.EventId!.Trim(),
                request.TicketId!.Trim(),
                type!.Value,
                status!.Value,
                request.CustomerId?.Trim(),
                request.Subject?.Trim());
        }

        return errors;
    }

    private static bool Require(string? value, string field, Dictionary<string, string[]> errors)
    {
        if (!string.IsNullOrWhiteSpace(value))
            return true;

        errors[field] = [$"{field} is required."];
        return false;
    }

    // Enum.TryParse would also accept numeric strings ("1"); only the exact names are valid here.
    private static bool TryParseExact<TEnum>(string value, out TEnum result) where TEnum : struct, Enum
    {
        result = default;
        if (!Enum.GetNames<TEnum>().Contains(value, StringComparer.Ordinal))
            return false;

        result = Enum.Parse<TEnum>(value);
        return true;
    }
}
