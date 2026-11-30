using System.Net;
using Microsoft.EntityFrameworkCore;
using TicketEventProcessor.Data;

namespace TicketEventProcessor.Tests;

public sealed class IdempotencyTests : IDisposable
{
    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Same_status_changed_event_sent_twice_changes_ticket_only_once()
    {
        Assert.Equal(HttpStatusCode.OK, (await _api.PostEventAsync(ApiFactory.Created("evt-1"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostEventAsync(ApiFactory.StatusChanged("evt-2", "InProgress"))).StatusCode);
        var afterFirst = await _api.GetTicketAsync("T-501");

        // Same eventId again, even with a different payload, must not change anything.
        var duplicate = await _api.PostEventAsync(ApiFactory.StatusChanged("evt-2", "Resolved"));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var afterDuplicate = await _api.GetTicketAsync("T-501");
        Assert.Equal("InProgress", afterDuplicate!.Status);
        Assert.Equal(afterFirst!.UpdatedAt, afterDuplicate.UpdatedAt);
        Assert.Equal(1, _api.WithDb(db => db.TicketEvents.Count(e => e.EventId == "evt-2")));
    }

    [Fact]
    public async Task Same_created_event_sent_twice_creates_one_ticket()
    {
        Assert.Equal(HttpStatusCode.OK, (await _api.PostEventAsync(ApiFactory.Created("evt-1"))).StatusCode);
        var afterFirst = await _api.GetTicketAsync("T-501");

        var duplicate = await _api.PostEventAsync(ApiFactory.Created("evt-1"));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(afterFirst, await _api.GetTicketAsync("T-501"));
        Assert.Equal(1, _api.WithDb(db => db.Tickets.Count()));
        Assert.Equal(1, _api.WithDb(db => db.TicketEvents.Count()));
    }

    [Fact]
    public async Task Concurrent_duplicates_are_processed_exactly_once()
    {
        await _api.PostEventAsync(ApiFactory.Created("evt-1"));

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => _api.PostEventAsync(ApiFactory.StatusChanged("evt-2", "Resolved"))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, _api.WithDb(db => db.TicketEvents.Count(e => e.EventId == "evt-2")));
    }

    [Fact]
    public void Database_rejects_duplicate_event_id()
    {
        _api.WithDb(db =>
        {
            db.TicketEvents.Add(NewEvent("evt-db"));
            return db.SaveChanges();
        });

        var ex = Assert.Throws<DbUpdateException>(() => _api.WithDb(db =>
        {
            db.TicketEvents.Add(NewEvent("evt-db"));
            return db.SaveChanges();
        }));
        Assert.Contains("UNIQUE constraint failed: TicketEvents.EventId", ex.InnerException!.Message);
    }

    [Fact]
    public async Task Created_for_existing_ticket_with_new_event_id_returns_conflict()
    {
        await _api.PostEventAsync(ApiFactory.Created("evt-1"));

        var response = await _api.PostEventAsync(ApiFactory.Created("evt-other"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, _api.WithDb(db => db.TicketEvents.Count(e => e.EventId == "evt-other")));
    }

    [Fact]
    public async Task Status_change_for_unknown_ticket_is_not_stored_and_can_be_retried()
    {
        var early = await _api.PostEventAsync(ApiFactory.StatusChanged("evt-2", "InProgress"));
        Assert.Equal(HttpStatusCode.NotFound, early.StatusCode);
        Assert.Equal(0, _api.WithDb(db => db.TicketEvents.Count()));

        await _api.PostEventAsync(ApiFactory.Created("evt-1"));
        var retry = await _api.PostEventAsync(ApiFactory.StatusChanged("evt-2", "InProgress"));

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal("InProgress", (await _api.GetTicketAsync("T-501"))!.Status);
    }

    private static TicketEvent NewEvent(string eventId) => new()
    {
        EventId = eventId,
        TicketId = "T-501",
        Type = TicketEventType.StatusChanged,
        Status = TicketStatus.InProgress,
        ProcessedAt = DateTimeOffset.UtcNow
    };
}
