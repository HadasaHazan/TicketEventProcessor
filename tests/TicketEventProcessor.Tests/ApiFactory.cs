using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using TicketEventProcessor.Data;
using TicketEventProcessor.Tickets;

namespace TicketEventProcessor.Tests;

/// <summary>
/// Hosts the real API against its own temporary SQLite file, so primary-key constraints and
/// concurrent connections behave exactly as in production. Each test gets a fresh database.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"tickets-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Tickets", $"Data Source={_dbPath}");
    }

    public async Task<HttpResponseMessage> PostEventAsync(object payload) =>
        await CreateClient().PostAsJsonAsync("/api/ticket-events", payload);

    public async Task<TicketResponse?> GetTicketAsync(string ticketId)
    {
        var response = await CreateClient().GetAsync($"/api/tickets/{ticketId}");
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<TicketResponse>() : null;
    }

    public T WithDb<T>(Func<TicketDbContext, T> query)
    {
        using var scope = Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<TicketDbContext>());
    }

    public static object Created(string eventId, string ticketId = "T-501") => new
    {
        eventId,
        ticketId,
        customerId = "C-100",
        type = "Created",
        status = "Open",
        subject = "Customer cannot log in"
    };

    public static object StatusChanged(string eventId, string status, string ticketId = "T-501") => new
    {
        eventId,
        ticketId,
        type = "StatusChanged",
        status
    };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm", _dbPath + "-journal" })
            File.Delete(file);
    }
}
