using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TicketEventProcessor.Tests;

public sealed class ValidationTests : IDisposable
{
    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    public static TheoryData<string, string> InvalidEvents => new()
    {
        { """{"ticketId":"T-1","customerId":"C-1","type":"Created","status":"Open","subject":"s"}""", "eventId" },
        { """{"eventId":"e","customerId":"C-1","type":"Created","status":"Open","subject":"s"}""", "ticketId" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","status":"Open","subject":"s"}""", "type" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","type":"Created","subject":"s"}""", "status" },
        { """{"eventId":" ","ticketId":"T-1","customerId":"C-1","type":"Created","status":"Open","subject":"s"}""", "eventId" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","type":"Deleted","status":"Open","subject":"s"}""", "type" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","type":"created","status":"Open","subject":"s"}""", "type" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","type":"Created","status":"Closed","subject":"s"}""", "status" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","type":"Created","status":"Resolved","subject":"s"}""", "status" },
        { """{"eventId":"e","ticketId":"T-1","type":"Created","status":"Open","subject":"s"}""", "customerId" },
        { """{"eventId":"e","ticketId":"T-1","customerId":"C-1","type":"Created","status":"Open"}""", "subject" },
        { """{"eventId":"e","ticketId":"T-1","type":"StatusChanged","status":"Open"}""", "status" },
    };

    [Theory]
    [MemberData(nameof(InvalidEvents))]
    public async Task Invalid_event_returns_400_with_field_error_and_persists_nothing(string json, string field)
    {
        var response = await _api.CreateClient().PostAsync("/api/ticket-events",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"Expected an error for '{field}'.");
        Assert.Equal(0, _api.WithDb(db => db.Tickets.Count()));
        Assert.Equal(0, _api.WithDb(db => db.TicketEvents.Count()));
    }

    [Fact]
    public async Task Status_changed_does_not_require_customer_or_subject()
    {
        await _api.PostEventAsync(ApiFactory.Created("evt-1"));

        var response = await _api.PostEventAsync(ApiFactory.StatusChanged("evt-2", "Resolved"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var ticket = await _api.GetTicketAsync("T-501");
        Assert.Equal("Resolved", ticket!.Status);
        Assert.Equal("C-100", ticket.CustomerId);
        Assert.Equal("Customer cannot log in", ticket.Subject);
    }

    [Fact]
    public async Task Get_unknown_ticket_returns_404()
    {
        var response = await _api.CreateClient().GetAsync("/api/tickets/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
